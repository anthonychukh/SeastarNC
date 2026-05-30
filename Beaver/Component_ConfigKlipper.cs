using System;
using System.IO;
using Grasshopper.Kernel;
using Seastar;

namespace SeastarGrasshopper
{
    /// <summary>
    /// Build a Machine from a Klipper printer.cfg file. Useful with the
    /// official Klipper config repository (Klipper3d/klipper/config).
    /// </summary>
    public class ConfigKlipperCfg : GH_Component
    {
        public ConfigKlipperCfg()
          : base("Klipper printer.cfg", "ConfigKlipper",
              "Build a Machine from a Klipper printer.cfg file.\n" +
              "Reads [printer] kinematics + max_velocity/max_accel and " +
              "[stepper_x/y/z] position_max for the build volume.",
              "Seastar", "01 | Config")
        {
        }

        protected override void RegisterInputParams(GH_Component.GH_InputParamManager pManager)
        {
            pManager.AddTextParameter("printer.cfg path", "F", "Path to printer.cfg", GH_ParamAccess.item);
        }

        protected override void RegisterOutputParams(GH_Component.GH_OutputParamManager pManager)
        {
            pManager.AddGenericParameter("Machine", "M", "Parsed Machine object", GH_ParamAccess.item);
            pManager.AddTextParameter("Kinematics", "K", "Kinematic type from [printer]", GH_ParamAccess.item);
            pManager.AddTextParameter("Message", "msg", "Status / errors", GH_ParamAccess.item);
        }

        protected override void SolveInstance(IGH_DataAccess DA)
        {
            string path = null;
            DA.GetData(0, ref path);

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "printer.cfg not found");
                DA.SetData(2, "printer.cfg not found");
                return;
            }

            var src = KlipperConfigSource.FromFile(path);
            var machine = src.LoadMachine();
            DA.SetData(0, machine);
            DA.SetData(1, src.Kinematics);
            DA.SetData(2, src.BedSize.HasValue
                ? $"Loaded {src.Kinematics}, bed {src.BedSize.Value.X}x{src.BedSize.Value.Y}x{src.BedSize.Value.Z}"
                : "Loaded but no stepper position_max found; build volume left blank.");
        }

        protected override System.Drawing.Bitmap Icon => Seastar.Properties.Resources.cfgGet;

        public override Guid ComponentGuid =>
            new Guid("3f04a8a2-1c1f-4b6c-8c1a-7f5e9d2a0a02");
    }
}
