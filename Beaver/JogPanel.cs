using System;
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;
using SerialComponentLibrary;

namespace Seastar
{
    /// <summary>
    /// Cross-platform jog panel. Modeless, singleton-per-process.
    /// Emits G91 / G1 / G90 triplets through Add2Queue.AddToQueue so the
    /// existing Connect / ReadWrite pump streams them to the printer.
    /// Replaces the older WinForms SimForm chrome which was never wired up.
    /// </summary>
    public class JogPanel : Form
    {
        private static JogPanel _instance;
        private static readonly object _lock = new object();

        /// <summary>Open the singleton panel; bring to front if it already exists.</summary>
        public static void ShowSingleton()
        {
            lock (_lock)
            {
                if (_instance == null || _instance.IsDisposed)
                {
                    _instance = new JogPanel();
                    _instance.Closed += (s, e) =>
                    {
                        lock (_lock) { _instance = null; }
                    };
                    _instance.Show();
                }
                else
                {
                    _instance.BringToFront();
                }
            }
        }

        private readonly NumericStepper _stepBox;
        private readonly NumericStepper _feedBox;
        private readonly TextBox _freeformBox;
        private readonly Label _statusLabel;

        public JogPanel()
        {
            Title = "Seastar Jog";
            Size = new Size(360, 360);
            Resizable = false;

            _stepBox = new NumericStepper { Value = 1.0, MinValue = 0.01, MaxValue = 100, DecimalPlaces = 2, Width = 80 };
            _feedBox = new NumericStepper { Value = 1500, MinValue = 60, MaxValue = 12000, DecimalPlaces = 0, Width = 80 };
            _freeformBox = new TextBox { PlaceholderText = "raw G/M code...  enter to send", Width = 260 };
            _freeformBox.KeyDown += FreeformKeyDown;

            _statusLabel = new Label { Text = "" };

            var grid = new TableLayout { Spacing = new Size(8, 8), Padding = new Padding(10) };

            // Step + feed row
            grid.Rows.Add(new TableRow(
                new Label { Text = "Step (mm/deg):" }, _stepBox,
                new Label { Text = "Feed (mm/min):" }, _feedBox));

            // X / Y jog pad
            grid.Rows.Add(new TableRow(new TableLayout
            {
                Spacing = new Size(4, 4),
                Rows =
                {
                    new TableRow(null, JogButton("+Y", () => Jog("Y", +1)), null),
                    new TableRow(JogButton("-X", () => Jog("X", -1)),
                                 JogButton("Home", SendHome),
                                 JogButton("+X", () => Jog("X", +1))),
                    new TableRow(null, JogButton("-Y", () => Jog("Y", -1)), null),
                }
            }));

            // Z jog row
            grid.Rows.Add(new TableRow(
                JogButton("+Z", () => Jog("Z", +1)),
                JogButton("-Z", () => Jog("Z", -1)),
                JogButton("M84 disable steppers", () => SendRaw("M84")),
                null));

            // Free-form entry
            grid.Rows.Add(new TableRow(new Label { Text = "Raw:" }, _freeformBox));

            grid.Rows.Add(new TableRow(_statusLabel));

            Content = grid;
        }

        private Button JogButton(string label, Action onClick)
        {
            var b = new Button { Text = label, MinimumSize = new Size(60, 36) };
            b.Click += (s, e) => onClick();
            return b;
        }

        private void FreeformKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Keys.Enter)
            {
                string raw = _freeformBox.Text?.Trim();
                if (!string.IsNullOrEmpty(raw))
                {
                    SendRaw(raw);
                    _freeformBox.Text = "";
                }
                e.Handled = true;
            }
        }

        private void Jog(string axis, double sign)
        {
            if (!CheckReady()) return;

            double step = _stepBox.Value * sign;
            double feed = _feedBox.Value;
            // G91 puts the machine in relative mode for the move, G90 restores
            // absolute mode so it doesn't surprise a subsequent emitted path.
            string payload = $"G91\nG1 {axis}{step:F3} F{feed:F0}\nG90";
            var msgs = new List<string>();
            Add2Queue.AddToQueue(payload, ref msgs);
            _statusLabel.Text = $"Jog {axis}{step:+0.###;-0.###;0} @ F{feed:F0}";
        }

        private void SendHome()
        {
            if (!CheckReady()) return;
            SendRaw("G28");
            _statusLabel.Text = "Home (G28) queued";
        }

        private void SendRaw(string code)
        {
            if (!CheckReady()) return;
            var msgs = new List<string>();
            Add2Queue.AddToQueue(code, ref msgs);
            _statusLabel.Text = $"queued: {code}";
        }

        private bool CheckReady()
        {
            if (!Connect.thisPort.IsOpen)
            {
                _statusLabel.Text = "Not connected — open Connect first.";
                return false;
            }
            if (!Connect.printerReady)
            {
                _statusLabel.Text = "Printer not ready.";
                return false;
            }
            if (Connect.busy)
            {
                _statusLabel.Text = "Printer is busy — wait.";
                return false;
            }
            return true;
        }
    }
}
