using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.Ports;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Seastar;
using Grasshopper.Kernel;
using Rhino.Geometry;
using Eto.Forms;
using Grasshopper.GUI;
using System.Drawing;

namespace SerialComponentLibrary
{
    
    public class Connect : GH_Component
    {
        #region control constant variables..............................................
        /// <summary> The current active port seastar is using. </summary>
        public static readonly SerialPort thisPort = new SerialPort();
        /// <summary> The current line count. Add one after wrote to queue. </summary>
        public static int N = 0; 
        public static int lastNsent = 0; //keep track of lastN sent, check with read ok
        public static string lastLine = "";
        public static int ok = 0; //last ok signal
        public static int? resend = null;
        public static bool busy = false;
        //public static List<string> logQueue = new List<string>();
        public static Queue<string> logQueue = new Queue<string>();
        public static List<string> printerInfo = new List<string>();
        public static Queue<string> queue = new Queue<string>();

        // Ring buffer of recently-sent lines keyed by line number, for the
        // resend protocol. Marlin's "Resend: <N>" asks the host to re-emit
        // every line starting at N; we walk recentSent and look them up.
        public static int RecentSentCapacity = 64;
        public static readonly Queue<KeyValuePair<int, string>> recentSent =
            new Queue<KeyValuePair<int, string>>();

        public static bool printerReady = false;
        public static int queueSize = 5;  //desire queue size in printer memory. Ready to send more when ok [N] = lastNsent - queueSize
        public string initCode =
            "M105 ; get extruder temp\n" +
            "M114 ; get position\n" +
            "T0\n" +
            "M20 ; SD card\n" +
            "M80 ; AXT power on\n" +
            "M220 S100 ; speed factor override\n" +
            "M221 S100 ; extrude factor override\n" +
            "M111 S6 ; Debug level 6\n" +
            "M155 S1 ; auto send temp\n" +
            "G28;Home\n";
        public static string firmwareInfo = "";

        // Regex parsers for inbound messages. Compiled once at class init for cheap reuse.
        // OkRegex matches "ok" optionally followed by a line number (N<digits>).
        // ResendRegex matches "Resend: <digits>" (case-insensitive).
        private static readonly Regex OkRegex = new Regex(
            @"\bok(?:\s+N?(\d+))?\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex ResendRegex = new Regex(
            @"\bresend\b[^\d]*(\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        #endregion............................................................

        public Connect() : base("Connect to printer", "Connect",
            "Connect to printer through Serial Port.",
            "Seastar", "05 | Connect")
        {
            EnsureCleanupHook();
        }

        // Belt-and-suspenders: RemovedFromDocument closes the port when the
        // user explicitly deletes the component, but a hard exit of Rhino with
        // the component still on the canvas would otherwise leak the COM port.
        // ProcessExit is fired once during normal shutdown.
        private static bool _cleanupHooked;
        private static readonly object _cleanupLock = new object();
        private static void EnsureCleanupHook()
        {
            if (_cleanupHooked) return;
            lock (_cleanupLock)
            {
                if (_cleanupHooked) return;
                AppDomain.CurrentDomain.ProcessExit += (s, e) =>
                {
                    try { if (thisPort.IsOpen) thisPort.Close(); } catch { /* shutdown — swallow */ }
                };
                _cleanupHooked = true;
            }
        }

        protected override void RegisterInputParams(GH_Component.GH_InputParamManager pManager)
        {
            pManager.AddTextParameter("Port", "P", "Port Name", GH_ParamAccess.item, "COM6");
            pManager.AddIntegerParameter("Baud", "B", "Baud Rate", GH_ParamAccess.item, 250000);
            pManager.AddBooleanParameter("Open", "O", "Open Port", GH_ParamAccess.item, false);
        }

        protected override void RegisterOutputParams(GH_Component.GH_OutputParamManager pManager)
        {
            pManager.AddTextParameter("Message", "M", "Message", GH_ParamAccess.item);
            //pManager.AddTextParameter("debug", "debug", "debug", GH_ParamAccess.list);
        }

        public bool includeInitCode = true;
        protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu)
        {
            base.AppendAdditionalComponentMenuItems(menu);
            var dd1 = Menu_AppendItem(menu, "include start code", (sender, e) => includeInitCode = !includeInitCode, true, includeInitCode);
            dd1.ToolTipText = "If true, initiation code will be sent when machine is first connected.";

            Menu_AppendSeparator(menu);
            var dd2 = Menu_AppendItem(menu, "Open Jog Panel...", (sender, e) => Seastar.JogPanel.ShowSingleton());
            dd2.ToolTipText = "Opens the manual jog panel. Modeless; only one instance can exist.";
        }

        public override void AddedToDocument(GH_Document document)
        {
            base.AddedToDocument(document);
            int count = this.OnPingDocument().ActiveObjects().FindAll(X => X.Name == this.Name).Count;

            if (count > 1) //An registry component already on canvas, do not allow duplicate...
            {
                Eto.Forms.MessageBox.Show("Connect Component already exists on canvas. Only one component allowed per canvas.", null, Eto.Forms.MessageBoxButtons.OK, Eto.Forms.MessageBoxType.Error);
                document.RemoveObject(this, false);
                return;
            }
        }

        public override void RemovedFromDocument(GH_Document document)
        {
            ClosePort();
            base.RemovedFromDocument(document);
        }

        protected override void SolveInstance(IGH_DataAccess DA)
        {
            string port = null;
            int baud = 0;
            bool open = false;
            string message = "";
            List<string> msgs = new List<string>();

            DA.GetData(0, ref port);
            DA.GetData(1, ref baud);
            DA.GetData(2, ref open);

            //before open and getting ready...........................................
            if (open == false && !thisPort.IsOpen) 
            {
                message = "Ready to connect\nConnect toggle switch to input O\nAvailable port: " + GetPortNameMessage();
            }

            //port already open.......................................................
            else if (open == true && thisPort.IsOpen) 
            {
                message = "Machine connected";
            }

            //open port now...........................................................
            else if (open == true && !thisPort.IsOpen) 
            {
                try //Port could be occupied. Let's try
                {
                    thisPort.PortName = port;
                    thisPort.BaudRate = baud;
                    thisPort.Parity = Parity.None;
                    thisPort.StopBits = StopBits.One;
                    thisPort.DataBits = 8;
                    thisPort.RtsEnable = true;
                    thisPort.DtrEnable = true;
                    thisPort.ReadTimeout = 1000;
                    thisPort.Handshake = System.IO.Ports.Handshake.XOnXOff;
                    thisPort.ReadBufferSize = 32768;

                    logQueue.Clear();
                    thisPort.Open();
                    thisPort.DataReceived += new SerialDataReceivedEventHandler(DataReceivedHandler);
                    
                    //initialised printer.................
                    thisPort.WriteLine(Gcode.LineSyntax("M110", ref N)); //set line number
                    thisPort.WriteLine(Gcode.LineSyntax("M115", ref N)); //get firmware info
                    thisPort.WriteLine(Gcode.LineSyntax("M105", ref N)); //report temp
                    thisPort.WriteLine(Gcode.LineSyntax("M114", ref N)); //get current pos
                    thisPort.WriteLine(Gcode.LineSyntax("M111 S7", ref N)); //debug level
                    lastNsent = N-1;

                    if(firmwareInfo.Length == 0)
                        this.OnPingDocument().ScheduleSolution(500, CallBack); //wait for firmware info report back...

                    if (includeInitCode)
                        SerialComponentLibrary.Add2Queue.AddToQueue(initCode, ref msgs); //send init code...

                    message = "Machine connected.";
                    Connect.printerReady = true;
                }
                catch
                {
                    message = "Error while opening Serial Port";
                    this.AddRuntimeMessage(GH_RuntimeMessageLevel.Error, message);
                    DA.SetData(0, message);
                    return;
                }
            }

            //close port..............................................................
            else if (open == false && thisPort.IsOpen)  
            {
                ClosePort();
                message = "Printer disconnected. Ready to connect again.\nAvailable port: " + GetPortNameMessage();
                Seastar.Extension.expireOthers("WriteQueue", this);
                Debug.WriteLine("Port closed");
            }

            if (firmwareInfo.Length > 0)
            {
                message += "\n";
                message += firmwareInfo;
            }

            DA.SetData(0, message);
            //DA.SetDataList(1, logQueue);
        }

        protected override System.Drawing.Bitmap Icon => Seastar.Properties.Resources.cntConnect;

        public override Guid ComponentGuid
        {
            get { return new Guid("2B62BEA7-CF4B-41ef-BC7F-72C47AD37431"); }
        }

        private void CallBack(GH_Document gh)
        {
            this.ExpireSolution(true);
        }

        private string GetPortNameMessage()
        {
            string[] pNames = SerialPort.GetPortNames();
            string portNames = "";
            for (int i = 0; i < pNames.Length; i++)
            {
                portNames += pNames[i];
                if (i < pNames.Length - 1)
                    portNames += ",";
            }
            return portNames;
        }

        private static void DataReceivedHandler(object sender, SerialDataReceivedEventArgs e)
        {
            SerialPort sp = (SerialPort)sender;

            if (sp.IsOpen && sp.BytesToRead > 0)
            {
                string inData = sp.ReadLine();
                Debug.WriteLine($"Data Received: {inData}");

                inData = $"{DateTime.Now.ToString()}: {inData}";
                //logQueue.Add(inData); //add to overall log
                logQueue.Enqueue(inData);
                if(logQueue.Count > 1E6) //Keep log size
                    logQueue.Dequeue();

                #region find status from message received

                //find firmware info
                if (inData.IndexOf("FIRMWARE", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    firmwareInfo = inData;
                }

                // Parse "ok <N>" or just "ok". The previous implementation did
                // inData.Remove(0, 3) which broke when "ok" appeared mid-line
                // (e.g. "ok T:200 /200" or a timestamp prefix). Use a regex
                // that anchors on the literal token instead.
                var okMatch = OkRegex.Match(inData);
                if (okMatch.Success)
                {
                    if (okMatch.Groups[1].Success && int.TryParse(okMatch.Groups[1].Value, out int okN))
                    {
                        ok = okN;
                    }
                    else
                    {
                        ok++;
                    }
                    Debug.WriteLine("Connect::OK Number:" + ok);
                }

                //find resend
                var resendMatch = ResendRegex.Match(inData);
                if (resendMatch.Success && int.TryParse(resendMatch.Groups[1].Value, out int resendN))
                {
                    Debug.WriteLine("Connect::Resend Number:" + resendN);
                    resend = resendN;
                }

                //find busy
                bool busyNow = inData.IndexOf("busy", StringComparison.OrdinalIgnoreCase) >= 0;
                Connect.busy = busyNow;

                #endregion
            }
        }

        private static void ClosePort()
        {
            if (!thisPort.IsOpen)
                return;

            thisPort.DiscardInBuffer();
            thisPort.DiscardOutBuffer();
            thisPort.Close();

            logQueue.Clear();
            queue.Clear();
            recentSent.Clear();
            N = 0;
            lastNsent = 0;
            ok = 0;
            resend = null;
            busy = false;
            printerReady = false;
            lastLine = "";
            firmwareInfo = "";
        }


        //private bool WaitForResult(ref string Result, int Timeout)
        //{
        //    bool read = false;
        //    double WaitTimeout = Timeout + DateTime.Now.TimeOfDay.TotalMilliseconds;
        //    while (!(DateTime.Now.TimeOfDay.TotalMilliseconds >= WaitTimeout))
        //    {
        //        int BytesToRead = thisPort.BytesToRead;
        //        if (BytesToRead > 0)
        //        {
        //            byte[] Bytes = new byte[BytesToRead];
        //            Result = thisPort.ReadLine();
        //            if (ResultComplete(Result) == true)
        //            {
        //                read = true;
        //            }
        //            else
        //            {
        //                //System.Windows.Forms.Application.DoEvents();
        //            }
        //        }
        //    }
        //    return read;
        //}

        //private bool ResultComplete(string TestData)
        //{
        //    bool ok = false;
        //    if (TestData.Contains("ok") || TestData.Contains("start"))
        //    {
        //        ok = true;
        //    }
        //    return ok;
        //}


    }

    public class ReadWrite : GH_Component
    {
        public ReadWrite() : base("ReadWrite", "RW", "Manage data flow between Grasshopper and printer\n" +
            "Reads printer log and sends command from queue to printer\n" +
            "This component updates and loops automatically", "Seastar", "05 | Connect")
        {
        }

        protected override void RegisterInputParams(GH_Component.GH_InputParamManager pManager)
        {
        }

        protected override void RegisterOutputParams(GH_Component.GH_OutputParamManager pManager)
        {
            pManager.AddTextParameter("Printer Logs", "L", "Printer logs and events", GH_ParamAccess.list);
            pManager.AddTextParameter("Queue", "Q", "Queue of commands waiting to be sent\n" +
                "Command can only be sent when the printer is ready to receive it\n" +
                "If queue get too long, reduce subdivision or increase interval between commands", GH_ParamAccess.list);
            pManager.AddTextParameter("Message", "msg", "Message", GH_ParamAccess.item);
        }

        /// <summary>
        /// Opt-in flag: when true, the component subscribes to Rhino's idle
        /// event and re-expires itself only when there's actual work to do
        /// (queue non-empty or new log lines). Default false preserves the
        /// existing ExpireSolution(true) busy-loop so users with working
        /// flows aren't disrupted.
        /// </summary>
        public bool useIdleDrivenPump = false;

        protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu)
        {
            base.AppendAdditionalComponentMenuItems(menu);
            var item = Menu_AppendItem(menu,
                "Idle-driven pump (experimental)",
                (s, e) =>
                {
                    useIdleDrivenPump = !useIdleDrivenPump;
                    if (useIdleDrivenPump) SubscribeIdle();
                    else UnsubscribeIdle();
                },
                true,
                useIdleDrivenPump);
            item.ToolTipText =
                "When enabled, this component is driven by Rhino.RhinoApp.Idle " +
                "instead of repeatedly self-expiring. Reduces solver pressure " +
                "for live streaming but is opt-in until well-validated against demos.";
        }

        public override void AddedToDocument(GH_Document document)
        {
            base.AddedToDocument(document);
            int count = this.OnPingDocument().ActiveObjects().FindAll(X => X.Name == this.Name).Count;

            if (count > 1) //singleton enforcement
            {
                Eto.Forms.MessageBox.Show("Connect Component already exists on canvas. Only one component allowed per canvas.", null, Eto.Forms.MessageBoxButtons.OK, Eto.Forms.MessageBoxType.Error);
                document.RemoveObject(this, false);
                return;
            }
            if (useIdleDrivenPump) SubscribeIdle();
        }

        public override void RemovedFromDocument(GH_Document document)
        {
            UnsubscribeIdle();
            base.RemovedFromDocument(document);
        }

        // Idle wiring. We only fire ExpireSolution when there's data to push
        // or pull. RhinoApp.Idle fires many times per second on an idle UI;
        // checking lightweight static flags before scheduling a solve keeps
        // overhead negligible.
        private bool _idleHooked;
        private int _lastSeenLogCount;
        private void SubscribeIdle()
        {
            if (_idleHooked) return;
            Rhino.RhinoApp.Idle += OnRhinoIdle;
            _idleHooked = true;
        }
        private void UnsubscribeIdle()
        {
            if (!_idleHooked) return;
            Rhino.RhinoApp.Idle -= OnRhinoIdle;
            _idleHooked = false;
        }

        private void OnRhinoIdle(object sender, EventArgs e)
        {
            if (!useIdleDrivenPump) return;
            if (!Connect.thisPort.IsOpen) return;

            bool hasOutbound = Connect.queue.Count > 0 && !Connect.busy && !Connect.resend.HasValue;
            bool hasInbound = Connect.logQueue.Count != _lastSeenLogCount;
            if (!hasOutbound && !hasInbound) return;

            _lastSeenLogCount = Connect.logQueue.Count;
            // ScheduleSolution coalesces multiple Idle fires into a single solve.
            try { OnPingDocument()?.ScheduleSolution(20, _ => ExpireSolution(false)); } catch { /* re-entrancy */ }
        }

        protected override void SolveInstance(IGH_DataAccess DA)
        {
            int queueSize = 3;

            // Resend handling: Marlin/Repetier emit "Resend: <N>" when a line's
            // checksum fails. We re-write every line from N forward from our
            // recentSent ring buffer. If the requested N isn't in the buffer,
            // we're stuck — surface the error rather than silently drop.
            if (Connect.resend.HasValue && !Connect.busy)
            {
                int nResend = Connect.resend.Value;
                Debug.WriteLine("ReadWrite::Resending from N=" + nResend);

                var toResend = Connect.recentSent
                    .Where(kv => kv.Key >= nResend)
                    .Select(kv => kv.Value)
                    .ToList();

                if (toResend.Count == 0)
                {
                    this.AddRuntimeMessage(GH_RuntimeMessageLevel.Error,
                        $"Resend requested for N={nResend} but it's no longer in the buffer (capacity {Connect.RecentSentCapacity}). Reconnect to recover.");
                    Connect.resend = null;
                }
                else
                {
                    try
                    {
                        foreach (var line in toResend)
                        {
                            SerialComponentLibrary.Connect.thisPort.WriteLine(line);
                            Connect.logQueue.Enqueue("[resend] " + line);
                        }
                        Connect.resend = null;
                    }
                    catch
                    {
                        this.AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Fail to resend");
                    }
                }
            }

            //write from queue
            if (Connect.busy)
                this.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Machine is Busy.");
            if (!Connect.busy && !Connect.resend.HasValue && Connect.queue.Count > 0)
            {
                DA.SetDataList(1, Connect.queue);

                //queue not empty && printer's internal queue has room
                if (Connect.ok > Connect.lastNsent - queueSize)
                {
                    string package = "";
                    int pSize = Connect.ok + queueSize - Connect.lastNsent;

                    for (int i = 0; i < Connect.queue.Count && i < pSize; i++)
                    {
                        string thisLine = Connect.queue.Dequeue();
                        if (!thisLine.Contains("*"))
                        {
                            thisLine = Gcode.AddCheckSum(thisLine);
                        }
                        package += thisLine;
                        package += "\n";

                        // Track this line in the resend buffer keyed by its N.
                        if (TryExtractLineNumber(thisLine, out int lineN))
                        {
                            Connect.recentSent.Enqueue(new KeyValuePair<int, string>(lineN, thisLine));
                            while (Connect.recentSent.Count > Connect.RecentSentCapacity)
                                Connect.recentSent.Dequeue();
                        }
                        Connect.lastNsent++;
                    }

                    try
                    {
                        SerialComponentLibrary.Connect.thisPort.WriteLine(package);
                        Connect.logQueue.Enqueue(package);
                    }
                    catch
                    {
                        this.AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Fail to write to serial");
                    }
                }
            }

            //display log and queue........................................
            if (Connect.thisPort.IsOpen)
            {
                try
                {
                    DA.SetDataList(0, Connect.logQueue);  //show log
                }
                catch
                {
                    DA.SetData(0, "standby");
                    Debug.WriteLine("ReadWrite::Connect,log thread overlap");
                }
            }
            else
            {
                DA.SetData(0, "No printer connected");
            }

            // Legacy pump: re-expire so we run again immediately. When the
            // idle-driven pump is active we leave scheduling to RhinoApp.Idle.
            if (!useIdleDrivenPump)
            {
                this.ExpireSolution(true);
            }
        }

        private void UpdateSetData(GH_Document gh)
        {
            ExpireSolution(false);
        }

        protected override System.Drawing.Bitmap Icon => Seastar.Properties.Resources.cntLog;
        public override Guid ComponentGuid
        {
            get { return new Guid("52D22D10-A34C-4865-A9D4-EDF86EACA8DA"); }
        }

        private static readonly Regex LineNumberRegex = new Regex(@"^N(\d+)\s", RegexOptions.Compiled);
        private static bool TryExtractLineNumber(string line, out int n)
        {
            var m = LineNumberRegex.Match(line);
            if (m.Success && int.TryParse(m.Groups[1].Value, out n)) return true;
            n = -1;
            return false;
        }
    }

    

    public class Add2Queue : GH_Component
    {
        //SerialComponentLibrary.SerialTest01 thisPort = new SerialComponentLibrary.SerialTest01();

        public Add2Queue()
            : base("WriteToQueue", "WQ", "This compoent ONLY write command to queue\n" +
                  "Use ReadWrite component to actually send command to printer", "Seastar", "05 | Connect")
        {
        }

        protected override void RegisterInputParams(GH_Component.GH_InputParamManager pManager)
        {
            pManager.AddTextParameter("string", "T", "Text to Send", GH_ParamAccess.list);
            pManager.AddBooleanParameter("Send", "S", "Set true to send command(s) to queue\n" +
                "Commands in queue will be sent to machine asap. See queue in Connect component.", GH_ParamAccess.item, false);
        }

        protected override void RegisterOutputParams(GH_Component.GH_OutputParamManager pManager)
        {
            pManager.AddTextParameter("Message", "M", "Message", GH_ParamAccess.list);
            
        }

       // public bool g90 = false;

       

        protected override void SolveInstance(IGH_DataAccess DA)
        {
            bool send = false;
            DA.GetData<bool>(1, ref send);

            if (!SerialComponentLibrary.Connect.thisPort.IsOpen)
            {
                DA.SetData(0, "No printer connected");
                return; //Do not send
            }
            else if(!Connect.printerReady)
            {
                DA.SetData(0, "Printer not ready");
                return;  //Do not send
            }
            else if (!send)
            {
                DA.SetData(0, "Set Send input to true to start sending.");
                return;  //Do not send
            }

            //string message = null; 
            List<string> textin = new List<string>();
            List<string> text = new List<string>();
            List<string> msg = new List<string>();

            if (!DA.GetDataList(0, textin))
                return;

            if (Connect.printerReady)
                AddToQueue(textin, ref msg);


            DA.SetDataList(0, msg);
        }


        protected override System.Drawing.Bitmap Icon => Seastar.Properties.Resources.cntQueue;
        public override Guid ComponentGuid
        {
            get { return new Guid("87AC7B84-3103-44fb-91CA-488C5447DD0E"); }
        }


        /// <summary>
        /// Add strings to queue. Can be list<string> or string with \n
        /// </summary>
        /// <param name="_Data">Strings to add</param>
        /// <param name="msg">Message about this operation</param>
        public static void AddToQueue(List<string> _Data, ref List<string> msg)
        {
            
            List<string> text = new List<string>();

            //split \n to individual lines.................................................
            for (int i = 0; i < _Data.Count; i++)
            {
                if (_Data[i].Contains("\n"))
                {
                    string[] tt = _Data[i].Split('\n');
                    text.AddRange(tt.ToList());
                }
                else
                {
                    text.Add(_Data[i]);
                }
            }

            if (SerialComponentLibrary.Connect.thisPort.IsOpen)
            {
                //Add to queue......................................................
                for (int i = 0; i < text.Count; i++)
                {

                    if (text[i].Contains(";")) //remove comment...
                    {
                        text[i] = text[i].Split(';')[0];
                    }
                    if (text[i].Length > 0)
                    {
                        //text[i] = "N" + Connect.N.ToString() + " " + text[i];
                        //text[i] = AddCheckSum(text[i]);

                        text[i] = Gcode.LineSyntax(text[i], ref Connect.N);

                        if(Connect.lastLine.Contains("G28") && text[i].Contains("G28")) { continue; } //no repeating g28...
                        Connect.queue.Enqueue(text[i]);
                        Connect.lastLine = text[i];

                        msg.Add(text[i] + " sent to queue");
                        //Connect.N++;
                    }
                }
            }

            //return msg;
        }


        /// <summary>
        /// Add strings to queue. Can be list<string> or string with \n
        /// </summary>
        /// <param name="_Data">String to add</param>
        /// <param name="msg">Message about this operation</param>
        public static void AddToQueue(string _Data, ref List<string> msg)
        {
            
            List<string> text = new List<string>();

            if (_Data.Contains("\n"))
            {
                string[] tt = _Data.Split('\n');
                text.AddRange(tt.ToList());
            }
            else
            {
                text.Add(_Data);
            }


            if (SerialComponentLibrary.Connect.thisPort.IsOpen)
            {
                //Add to queue......................................................
                for (int i = 0; i < text.Count; i++)
                {

                    if (text[i].Contains(";")) //remove comment
                    {
                        text[i] = text[i].Split(';')[0];
                    }
                    if (text[i].Length > 0)
                    {
                        text[i] = "N" + Connect.N.ToString() + " " + text[i];
                        //text[i] = AddCheckSum(text[i]);
                        Connect.queue.Enqueue(text[i]);

                        msg.Add(text[i] + " sent to queue");
                        Connect.N++;
                    }
                }
            }

            //return msg;
        }

        public static string AddCheckSum(string _line)
        {
            int cs = 0;
            for (int i = 0; i< _line.Length; i++)
                cs ^= _line[i];
            cs &= 0xff;

            return _line + "*" + cs.ToString();
        }
    }

}
