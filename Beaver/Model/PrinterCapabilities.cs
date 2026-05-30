using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Seastar
{
    /// <summary>
    /// Parsed view of a Marlin / Repetier firmware's self-report.
    /// Built from the M115 reply (firmware name + capabilities) and
    /// optionally the M503 reply (EEPROM dump: steps, feedrates, accel).
    /// </summary>
    public sealed class PrinterCapabilities : IMachineConfigSource
    {
        public string FirmwareName { get; private set; } = "";
        public string MachineType { get; private set; } = "";
        public int ExtruderCount { get; private set; } = 1;
        public string Uuid { get; private set; } = "";

        /// <summary>"Cap:XYZ:1" rows from M115 EXTENDED_CAPABILITIES_REPORT.</summary>
        public IReadOnlyDictionary<string, bool> Capabilities => _capabilities;
        private readonly Dictionary<string, bool> _capabilities = new Dictionary<string, bool>();

        /// <summary>Build volume per axis if BED_SIZE: capability was reported, else (NaN, NaN, NaN).</summary>
        public (double X, double Y, double Z) BedSize { get; private set; } = (double.NaN, double.NaN, double.NaN);

        /// <summary>Steps/mm from M92 line if present.</summary>
        public (double X, double Y, double Z, double E)? StepsPerMm { get; private set; }

        /// <summary>Max feedrate (units/s) from M203.</summary>
        public (double X, double Y, double Z, double E)? MaxFeedrate { get; private set; }

        /// <summary>Max acceleration from M201.</summary>
        public (double X, double Y, double Z, double E)? MaxAccel { get; private set; }

        public IReadOnlyDictionary<string, string> RawSettings => _raw;
        private readonly Dictionary<string, string> _raw = new Dictionary<string, string>();

        /// <summary>
        /// Parse an M115 reply. Accepts the single FIRMWARE_NAME: line and any
        /// following Cap: rows in one blob.
        /// </summary>
        public void IngestM115(string reply)
        {
            if (string.IsNullOrWhiteSpace(reply)) return;

            // FIRMWARE_NAME:... SOURCE_CODE_URL:... MACHINE_TYPE:... EXTRUDER_COUNT:N UUID:...
            FirmwareName = MatchTokenValue(reply, "FIRMWARE_NAME") ?? FirmwareName;
            MachineType = MatchTokenValue(reply, "MACHINE_TYPE") ?? MachineType;
            Uuid = MatchTokenValue(reply, "UUID") ?? Uuid;
            var ext = MatchTokenValue(reply, "EXTRUDER_COUNT");
            if (ext != null && int.TryParse(ext, out int e)) ExtruderCount = e;

            // Cap:NAME:0 or Cap:NAME:1 -- one per line typically
            foreach (Match m in CapRow.Matches(reply))
            {
                string name = m.Groups[1].Value;
                bool value = m.Groups[2].Value == "1";
                _capabilities[name] = value;
                _raw[$"cap.{name}"] = value ? "1" : "0";
            }

            // Some firmwares emit BED_SIZE:X300:Y300:Z400 either as a Cap or
            // as a top-level token; handle both.
            var bx = MatchXyzTokens(reply, "BED_SIZE");
            if (bx.HasValue) BedSize = bx.Value;
        }

        /// <summary>
        /// Parse an M503 EEPROM dump (multi-line). Pulls M92, M203, M201.
        /// </summary>
        public void IngestM503(string reply)
        {
            if (string.IsNullOrWhiteSpace(reply)) return;

            StepsPerMm = MatchM92(reply) ?? StepsPerMm;
            MaxFeedrate = MatchAxesLine(reply, "M203") ?? MaxFeedrate;
            MaxAccel = MatchAxesLine(reply, "M201") ?? MaxAccel;
        }

        /// <summary>
        /// Build a <see cref="Machine"/> from the captured data. If BedSize
        /// was not reported, the volume is left null and the caller must
        /// supply dimensions another way.
        /// </summary>
        public Machine LoadMachine()
        {
            var m = new Machine();
            m.name = string.IsNullOrEmpty(MachineType) ? FirmwareName : MachineType;
            m.AxisCount = 3;
            m.Tools = new List<Tool>();
            for (int i = 0; i < ExtruderCount; i++)
            {
                m.Tools.Add(new Tool($"T{i}", ToolType.extruder, 0.4, 0, 0, 0));
            }
            // BedSize -> Machine.SizeX/Y/Z. If unknown, leave intervals at default.
            if (!double.IsNaN(BedSize.X) && !double.IsNaN(BedSize.Y) && !double.IsNaN(BedSize.Z))
            {
                m.SizeX = new Rhino.Geometry.Interval(0, BedSize.X);
                m.SizeY = new Rhino.Geometry.Interval(0, BedSize.Y);
                m.SizeZ = new Rhino.Geometry.Interval(0, BedSize.Z);
                m.Volume = new Rhino.Geometry.Box(
                    Rhino.Geometry.Plane.WorldXY, m.SizeX, m.SizeY, m.SizeZ).ToBrep();
            }
            return m;
        }

        // --- parser helpers ---

        private static readonly Regex CapRow = new Regex(@"Cap:([A-Z0-9_]+):([01])",
            RegexOptions.Compiled);

        private static string MatchTokenValue(string text, string token)
        {
            // tokens look like NAME:value where value runs until the next NAME: or end of line
            var m = Regex.Match(text, $@"\b{Regex.Escape(token)}:(.+?)(?=\s+[A-Z_]+:|$)",
                RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }

        private static (double X, double Y, double Z)? MatchXyzTokens(string text, string token)
        {
            var m = Regex.Match(text,
                $@"\b{Regex.Escape(token)}:X(?<x>-?\d+(?:\.\d+)?):Y(?<y>-?\d+(?:\.\d+)?):Z(?<z>-?\d+(?:\.\d+)?)",
                RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            return (
                double.Parse(m.Groups["x"].Value, System.Globalization.CultureInfo.InvariantCulture),
                double.Parse(m.Groups["y"].Value, System.Globalization.CultureInfo.InvariantCulture),
                double.Parse(m.Groups["z"].Value, System.Globalization.CultureInfo.InvariantCulture));
        }

        private static (double X, double Y, double Z, double E)? MatchM92(string text) =>
            MatchAxesLine(text, "M92");

        private static (double X, double Y, double Z, double E)? MatchAxesLine(string text, string mcode)
        {
            var m = Regex.Match(text,
                $@"\b{Regex.Escape(mcode)}\s+X(?<x>-?\d+(?:\.\d+)?)\s+Y(?<y>-?\d+(?:\.\d+)?)\s+Z(?<z>-?\d+(?:\.\d+)?)(?:\s+E(?<e>-?\d+(?:\.\d+)?))?",
                RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return (
                double.Parse(m.Groups["x"].Value, inv),
                double.Parse(m.Groups["y"].Value, inv),
                double.Parse(m.Groups["z"].Value, inv),
                m.Groups["e"].Success ? double.Parse(m.Groups["e"].Value, inv) : 0);
        }
    }
}
