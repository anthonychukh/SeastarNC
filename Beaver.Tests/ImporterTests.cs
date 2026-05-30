using Seastar;
using Xunit;

namespace Seastar.Tests
{
    public class KlipperConfigSourceTests
    {
        private const string SamplePrinterCfg = @"
[printer]
kinematics: cartesian
max_velocity: 300
max_accel: 3000
max_z_velocity: 5

[stepper_x]
step_pin: PE3
position_endstop: 0
position_max: 235
homing_speed: 50

[stepper_y]
step_pin: PE0
position_endstop: 0
position_max: 235
homing_speed: 50

[stepper_z]
step_pin: PB6
position_endstop: 0.0
position_max: 250

[extruder]
step_pin: PB4
microsteps: 16
rotation_distance: 33.500
nozzle_diameter: 0.400
";

        [Fact]
        public void Parse_extractsKinematics()
        {
            var s = KlipperConfigSource.FromText(SamplePrinterCfg);
            Assert.Equal("cartesian", s.Kinematics);
        }

        [Fact]
        public void Parse_extractsMaxVelocityAndAccel()
        {
            var s = KlipperConfigSource.FromText(SamplePrinterCfg);
            Assert.Equal(300, s.MaxVelocity, 3);
            Assert.Equal(3000, s.MaxAccel, 3);
        }

        [Fact]
        public void Parse_extractsBedSizeFromStepperPositionMax()
        {
            var s = KlipperConfigSource.FromText(SamplePrinterCfg);
            Assert.NotNull(s.BedSize);
            Assert.Equal(235, s.BedSize.Value.X, 3);
            Assert.Equal(235, s.BedSize.Value.Y, 3);
            Assert.Equal(250, s.BedSize.Value.Z, 3);
        }

        [Fact]
        public void Parse_keepsRawSettingsKeyed()
        {
            var s = KlipperConfigSource.FromText(SamplePrinterCfg);
            Assert.Equal("33.500", s.RawSettings["extruder.rotation_distance"]);
            Assert.Equal("0.400", s.RawSettings["extruder.nozzle_diameter"]);
        }

        [Fact]
        public void Parse_inlineCommentStripped()
        {
            var s = KlipperConfigSource.FromText(@"
[printer]
max_accel: 5000 # bumped for testing
");
            Assert.Equal(5000, s.MaxAccel, 3);
        }
    }

    public class OrcaConfigSourceTests
    {
        private const string SampleOrcaJson = @"
{
  ""type"": ""machine"",
  ""name"": ""Bambu Lab A1"",
  ""printable_area"": [""0x0"", ""256x0"", ""256x256"", ""0x256""],
  ""printable_height"": 256,
  ""nozzle_diameter"": [""0.4""],
  ""machine_max_acceleration_x"": [""20000""]
}
";

        [Fact]
        public void Parse_extractsName()
        {
            var s = OrcaConfigSource.FromText(SampleOrcaJson);
            Assert.Equal("Bambu Lab A1", s.Name);
        }

        [Fact]
        public void Parse_extractsPrintableHeight()
        {
            var s = OrcaConfigSource.FromText(SampleOrcaJson);
            Assert.Equal(256, s.PrintableHeight, 3);
        }

        [Fact]
        public void Parse_extractsPrintableArea()
        {
            var s = OrcaConfigSource.FromText(SampleOrcaJson);
            Assert.NotNull(s.PrintableArea);
            Assert.Equal(256, s.PrintableArea.Value.W, 3);
            Assert.Equal(256, s.PrintableArea.Value.D, 3);
        }

        [Fact]
        public void Parse_extractsNozzleDiameter()
        {
            var s = OrcaConfigSource.FromText(SampleOrcaJson);
            Assert.Single(s.NozzleDiameters);
            Assert.Equal(0.4, s.NozzleDiameters[0], 3);
        }

        [Fact]
        public void Parse_emptyArea_leavesNull()
        {
            var s = OrcaConfigSource.FromText(@"{ ""name"": ""x"" }");
            Assert.Null(s.PrintableArea);
        }
    }
}
