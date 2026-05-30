using System;
using System.IO;
using Grasshopper.Kernel;
using Seastar;

namespace SeastarGrasshopper
{
    /// <summary>
    /// Build a Machine from an OrcaSlicer / Bambu Studio machine JSON profile.
    /// Compatible with the OrcaSlicer/resources/profiles ecosystem.
    /// </summary>
    public class ConfigOrcaJson : GH_Component
    {
        public ConfigOrcaJson()
          : base("OrcaSlicer Machine JSON", "ConfigOrca",
              "Build a Machine from an OrcaSlicer/Bambu Studio machine JSON profile.\n" +
              "Reads printable_area, printable_height, nozzle_diameter.",
              "Seastar", "01 | Config")
        {
        }

        protected override void RegisterInputParams(GH_Component.GH_InputParamManager pManager)
        {
            pManager.AddTextParameter("JSON path", "F", "Path to machine .json", GH_ParamAccess.item);
        }

        protected override void RegisterOutputParams(GH_Component.GH_OutputParamManager pManager)
        {
            pManager.AddGenericParameter("Machine", "M", "Parsed Machine object", GH_ParamAccess.item);
            pManager.AddTextParameter("Name", "N", "Machine name", GH_ParamAccess.item);
            pManager.AddTextParameter("Message", "msg", "Status / errors", GH_ParamAccess.item);
        }

        protected override void SolveInstance(IGH_DataAccess DA)
        {
            string path = null;
            DA.GetData(0, ref path);

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Machine JSON not found");
                DA.SetData(2, "Machine JSON not found");
                return;
            }

            try
            {
                var src = OrcaConfigSource.FromFile(path);
                var machine = src.LoadMachine();
                DA.SetData(0, machine);
                DA.SetData(1, src.Name);
                DA.SetData(2, src.PrintableArea.HasValue
                    ? $"Loaded '{src.Name}' bed {src.PrintableArea.Value.W}x{src.PrintableArea.Value.D}x{src.PrintableHeight}"
                    : $"Loaded '{src.Name}' but printable_area missing.");
            }
            catch (System.Text.Json.JsonException ex)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, $"JSON parse error: {ex.Message}");
                DA.SetData(2, $"JSON parse error: {ex.Message}");
            }
        }

        protected override System.Drawing.Bitmap Icon => Seastar.Properties.Resources.cfgGet;

        public override Guid ComponentGuid =>
            new Guid("3f04a8a2-1c1f-4b6c-8c1a-7f5e9d2a0a03");
    }
}
