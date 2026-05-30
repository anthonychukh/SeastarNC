using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Seastar
{
    /// <summary>
    /// Parses an OrcaSlicer / Bambu Studio machine JSON profile. The
    /// schema we care about: printable_area (4 points), nozzle_diameter
    /// (list), printable_height, machine_max_acceleration_x/y/z.
    /// See https://github.com/OrcaSlicer/OrcaSlicer/wiki/How-to-create-profiles
    /// for the full schema.
    /// </summary>
    public sealed class OrcaConfigSource : IMachineConfigSource
    {
        public string Name { get; private set; } = "";
        public double PrintableHeight { get; private set; } = double.NaN;
        public (double W, double D)? PrintableArea { get; private set; }
        public List<double> NozzleDiameters { get; } = new List<double>();

        private readonly Dictionary<string, string> _raw = new Dictionary<string, string>();
        public IReadOnlyDictionary<string, string> RawSettings => _raw;

        public static OrcaConfigSource FromFile(string path) =>
            FromText(File.ReadAllText(path));

        public static OrcaConfigSource FromText(string text)
        {
            var src = new OrcaConfigSource();
            using (var doc = JsonDocument.Parse(text))
            {
                var root = doc.RootElement;
                src.Parse(root);
            }
            return src;
        }

        private void Parse(JsonElement root)
        {
            if (root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String)
                Name = nameEl.GetString();

            // printable_height: number (mm) — sometimes string in older profiles
            if (root.TryGetProperty("printable_height", out var ph))
                PrintableHeight = ReadNumber(ph);

            // printable_area: array of "0x0", "0x250", "250x250", "250x0" strings
            if (root.TryGetProperty("printable_area", out var paEl) &&
                paEl.ValueKind == JsonValueKind.Array)
            {
                PrintableArea = ReadPrintableArea(paEl);
            }

            // nozzle_diameter: array of "0.4", "0.6" strings
            if (root.TryGetProperty("nozzle_diameter", out var ndEl) &&
                ndEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var n in ndEl.EnumerateArray())
                {
                    double d = ReadNumber(n);
                    if (!double.IsNaN(d)) NozzleDiameters.Add(d);
                }
            }

            // Stash everything else as raw key -> string.
            foreach (var p in root.EnumerateObject())
            {
                _raw[p.Name] = p.Value.ToString();
            }
        }

        private static double ReadNumber(JsonElement el)
        {
            if (el.ValueKind == JsonValueKind.Number) return el.GetDouble();
            if (el.ValueKind == JsonValueKind.String)
            {
                string s = el.GetString();
                if (double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double v))
                    return v;
            }
            return double.NaN;
        }

        private static (double W, double D)? ReadPrintableArea(JsonElement arr)
        {
            // Orca encodes the four bed corners as "X x Y" strings. The bed is
            // taken as axis-aligned, so the dimensions are max(X) and max(Y).
            double maxX = 0, maxY = 0;
            bool any = false;
            foreach (var el in arr.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.String) continue;
                string s = el.GetString() ?? "";
                int splitAt = s.IndexOf('x');
                if (splitAt < 0) continue;
                if (!double.TryParse(s.Substring(0, splitAt),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double x)) continue;
                if (!double.TryParse(s.Substring(splitAt + 1),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double y)) continue;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
                any = true;
            }
            if (!any) return null;
            return (maxX, maxY);
        }

        public Machine LoadMachine()
        {
            var m = new Machine();
            m.name = Name;
            m.AxisCount = 3;
            m.Tools = new List<Tool>();
            for (int i = 0; i < NozzleDiameters.Count; i++)
            {
                m.Tools.Add(new Tool($"T{i}", ToolType.extruder, NozzleDiameters[i], 0, 0, 0));
            }
            if (m.Tools.Count == 0)
                m.Tools.Add(new Tool("T0", ToolType.extruder, 0.4, 0, 0, 0));

            if (PrintableArea.HasValue && !double.IsNaN(PrintableHeight))
            {
                m.SizeX = new Rhino.Geometry.Interval(0, PrintableArea.Value.W);
                m.SizeY = new Rhino.Geometry.Interval(0, PrintableArea.Value.D);
                m.SizeZ = new Rhino.Geometry.Interval(0, PrintableHeight);
                m.Volume = new Rhino.Geometry.Box(
                    Rhino.Geometry.Plane.WorldXY, m.SizeX, m.SizeY, m.SizeZ).ToBrep();
            }

            return m;
        }
    }
}
