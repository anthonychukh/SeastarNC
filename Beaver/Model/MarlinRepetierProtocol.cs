using System.Text.RegularExpressions;

namespace Seastar
{
    /// <summary>
    /// Default <see cref="IFirmwareProtocol"/> implementation for Marlin and
    /// Repetier firmware. The conventions encoded here (XOR-checksum line
    /// numbers, "ok N" acks, "Resend: N" requests) are also what
    /// SerialComponentLibrary.Connect / ReadWrite implement directly; this
    /// class packages them as a portable interface so future Klipper or
    /// RepRapFirmware variants don't require forking Connect.
    /// </summary>
    public sealed class MarlinRepetierProtocol : IFirmwareProtocol
    {
        public string InitSequence { get; } =
            "M105 ; get extruder temp\n" +
            "M114 ; get position\n" +
            "T0\n" +
            "M20 ; SD card\n" +
            "M80 ; ATX power on\n" +
            "M220 S100 ; speed factor override\n" +
            "M221 S100 ; extrude factor override\n" +
            "M111 S6 ; Debug level 6\n" +
            "M155 S1 ; auto send temp\n" +
            "G28 ; Home\n";

        public string FormatLine(int n, string payload) =>
            Gcode.LineSyntax(payload, ref n);

        private static readonly Regex OkRegex = new Regex(
            @"\bok(?:\s+N?(\d+))?\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ResendRegex = new Regex(
            @"\bresend\b[^\d]*(\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public bool TryParseAck(string line, out int n)
        {
            var m = OkRegex.Match(line);
            if (m.Success && m.Groups[1].Success && int.TryParse(m.Groups[1].Value, out n)) return true;
            n = -1;
            return m.Success; // matched "ok" without a number
        }

        public bool TryParseResend(string line, out int n)
        {
            var m = ResendRegex.Match(line);
            if (m.Success && int.TryParse(m.Groups[1].Value, out n)) return true;
            n = -1;
            return false;
        }

        public bool IsBusy(string line) =>
            line.IndexOf("busy", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
