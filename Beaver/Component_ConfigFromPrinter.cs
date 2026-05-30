using System;
using System.Collections.Generic;
using System.Linq;
using Grasshopper.Kernel;
using Seastar;
using SerialComponentLibrary;

namespace SeastarGrasshopper
{
    /// <summary>
    /// Read machine configuration directly from a connected printer's M115
    /// firmware probe (already captured by the Connect component) and an
    /// on-demand M503 EEPROM dump. Avoids the need for a Slic3r INI when
    /// what you want is the actual machine state.
    /// </summary>
    public class ConfigFromPrinter : GH_Component
    {
        public ConfigFromPrinter()
          : base("Config from Printer", "ConfigFromPrinter",
              "Build a Machine from the connected printer's M115 + M503 reply.\n" +
              "Connect must be open and printer-ready.",
              "Seastar", "01 | Config")
        {
        }

        protected override void RegisterInputParams(GH_Component.GH_InputParamManager pManager)
        {
            pManager.AddBooleanParameter("Query", "Q",
                "Set true to send M503 and refresh the parsed config.\n" +
                "M115 is already captured on Connect handshake.",
                GH_ParamAccess.item, false);
        }

        protected override void RegisterOutputParams(GH_Component.GH_OutputParamManager pManager)
        {
            pManager.AddGenericParameter("Machine", "M", "Parsed Machine object", GH_ParamAccess.item);
            pManager.AddTextParameter("Firmware", "F", "Firmware name", GH_ParamAccess.item);
            pManager.AddTextParameter("Capabilities", "C", "EXTENDED_CAPABILITIES_REPORT entries (one per line)", GH_ParamAccess.item);
            pManager.AddTextParameter("Message", "msg", "Status / errors", GH_ParamAccess.item);
        }

        // M503 reply is multi-line and arrives asynchronously over the serial
        // log queue. We snapshot logQueue and look for the most recent block
        // of M503 output relative to when we sent it.
        protected override void SolveInstance(IGH_DataAccess DA)
        {
            bool query = false;
            DA.GetData(0, ref query);

            var caps = new PrinterCapabilities();
            string msg = "";

            // M115 has already been captured by Connect into firmwareInfo.
            if (!string.IsNullOrEmpty(Connect.firmwareInfo))
            {
                caps.IngestM115(Connect.firmwareInfo);
            }
            else
            {
                msg += "No firmware info captured yet. Open the Connect component first.\n";
            }

            // M503: ask the user to trigger it via Query input. Send and wait
            // for the next ReadWrite tick to surface the response in logQueue.
            if (query)
            {
                if (!Connect.thisPort.IsOpen || !Connect.printerReady)
                {
                    msg += "Connect must be open and printer-ready before querying M503.\n";
                }
                else
                {
                    var ignore = new List<string>();
                    Add2Queue.AddToQueue("M503", ref ignore);
                    msg += "M503 sent. Re-evaluate this component after a couple of seconds " +
                           "to pick up the EEPROM dump from the log.\n";
                }
            }

            // Pull the most recent M503-shaped lines out of the log queue.
            // logQueue holds inbound text prefixed with a timestamp.
            var logSnapshot = Connect.logQueue.ToArray();
            var m503Block = string.Join("\n",
                logSnapshot.Where(line => LooksLikeM503Line(line)));
            if (!string.IsNullOrEmpty(m503Block))
            {
                caps.IngestM503(m503Block);
            }

            var machine = caps.LoadMachine();
            DA.SetData(0, machine);
            DA.SetData(1, caps.FirmwareName);
            DA.SetData(2, string.Join("\n",
                caps.Capabilities.Select(kv => $"{kv.Key}={(kv.Value ? "on" : "off")}")));
            DA.SetData(3, msg);
        }

        private static bool LooksLikeM503Line(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return false;
            // Marlin echos M503 settings prefixed with "echo:" or the raw M-code.
            return line.IndexOf("echo:", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("M92", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("M203", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("M201", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        protected override System.Drawing.Bitmap Icon => Seastar.Properties.Resources.cfgGet;

        public override Guid ComponentGuid =>
            new Guid("3f04a8a2-1c1f-4b6c-8c1a-7f5e9d2a0a01");
    }
}
