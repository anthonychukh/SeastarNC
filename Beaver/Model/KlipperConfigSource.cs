using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Seastar
{
    /// <summary>
    /// Parses a Klipper printer.cfg (INI-like). Sections are [name] headers;
    /// keys are indented `key: value` lines. We extract just the fields the
    /// Machine model cares about: kinematic type, build volume, max accel.
    /// </summary>
    public sealed class KlipperConfigSource : IMachineConfigSource
    {
        public string Kinematics { get; private set; } = "";       // "cartesian", "delta", "corexy", etc.
        public double MaxVelocity { get; private set; } = double.NaN;
        public double MaxAccel { get; private set; } = double.NaN;
        public (double X, double Y, double Z)? BedSize { get; private set; }

        private readonly Dictionary<string, string> _raw = new Dictionary<string, string>();
        public IReadOnlyDictionary<string, string> RawSettings => _raw;

        public static KlipperConfigSource FromFile(string path)
        {
            var src = new KlipperConfigSource();
            src.Parse(File.ReadAllText(path));
            return src;
        }

        public static KlipperConfigSource FromText(string text)
        {
            var src = new KlipperConfigSource();
            src.Parse(text);
            return src;
        }

        private static readonly Regex SectionRx = new Regex(@"^\s*\[(?<n>[^\]]+)\]\s*$",
            RegexOptions.Compiled | RegexOptions.Multiline);
        private static readonly Regex EntryRx = new Regex(
            @"^\s*(?<k>[A-Za-z_][A-Za-z0-9_]*)\s*[:=]\s*(?<v>.*?)\s*(?:#.*)?$",
            RegexOptions.Compiled | RegexOptions.Multiline);

        private void Parse(string text)
        {
            // Walk sections; for each, gather indented entries that follow it
            // up to the next section header.
            var sections = SectionRx.Matches(text);
            for (int i = 0; i < sections.Count; i++)
            {
                var m = sections[i];
                string section = m.Groups["n"].Value.Trim();
                int sliceStart = m.Index + m.Length;
                int sliceEnd = i + 1 < sections.Count ? sections[i + 1].Index : text.Length;
                string body = text.Substring(sliceStart, sliceEnd - sliceStart);

                foreach (Match e in EntryRx.Matches(body))
                {
                    string key = $"{section}.{e.Groups["k"].Value}".ToLowerInvariant();
                    _raw[key] = e.Groups["v"].Value.Trim();
                }
            }

            if (_raw.TryGetValue("printer.kinematics", out string kin)) Kinematics = kin;
            if (_raw.TryGetValue("printer.max_velocity", out string mv) &&
                double.TryParse(mv, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double mvVal))
                MaxVelocity = mvVal;
            if (_raw.TryGetValue("printer.max_accel", out string ma) &&
                double.TryParse(ma, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double maVal))
                MaxAccel = maVal;

            BedSize = ParseBedSize();
        }

        private (double X, double Y, double Z)? ParseBedSize()
        {
            // Build volume comes from stepper_x.position_max, stepper_y.position_max,
            // stepper_z.position_max. Klipper exposes a separate [printer] entry only
            // for delta (delta_radius), so we default to per-axis position_max.
            if (TryGet("stepper_x.position_max", out double x) &&
                TryGet("stepper_y.position_max", out double y) &&
                TryGet("stepper_z.position_max", out double z))
            {
                return (x, y, z);
            }
            return null;
        }

        private bool TryGet(string key, out double value)
        {
            value = double.NaN;
            if (!_raw.TryGetValue(key, out string s)) return false;
            return double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out value);
        }

        public Machine LoadMachine()
        {
            var m = new Machine();
            m.name = "Klipper machine";
            m.AxisCount = 3;
            m.Tools = new List<Tool>();
            m.Tools.Add(new Tool("T0", ToolType.extruder, 0.4, 0, 0, 0));

            if (BedSize.HasValue)
            {
                m.SizeX = new Rhino.Geometry.Interval(0, BedSize.Value.X);
                m.SizeY = new Rhino.Geometry.Interval(0, BedSize.Value.Y);
                m.SizeZ = new Rhino.Geometry.Interval(0, BedSize.Value.Z);
                m.Volume = new Rhino.Geometry.Box(
                    Rhino.Geometry.Plane.WorldXY, m.SizeX, m.SizeY, m.SizeZ).ToBrep();
            }
            return m;
        }
    }
}
