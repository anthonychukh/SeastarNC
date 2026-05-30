using Seastar;
using Xunit;

namespace Seastar.Tests
{
    public class PrinterCapabilitiesTests
    {
        private const string SampleM115 =
            "FIRMWARE_NAME:Marlin 2.1.2 SOURCE_CODE_URL:github.com/MarlinFirmware/Marlin PROTOCOL_VERSION:1.0 MACHINE_TYPE:Prusa MK3S EXTRUDER_COUNT:1 UUID:abc-123\n" +
            "Cap:SERIAL_XON_XOFF:0\n" +
            "Cap:BINARY_FILE_TRANSFER:0\n" +
            "Cap:EEPROM:1\n" +
            "Cap:VOLUMETRIC:0\n" +
            "Cap:AUTOREPORT_TEMP:1\n" +
            "Cap:BED_SIZE:X250:Y210:Z210\n";

        private const string SampleM503 =
            "echo:; Linear Units:\n" +
            "echo:  G21    ; Units in mm\n" +
            "echo:; Steps per unit:\n" +
            "echo:  M92 X100.00 Y100.00 Z400.00 E140.00\n" +
            "echo:; Maximum feedrates (units/s):\n" +
            "echo:  M203 X300.00 Y300.00 Z5.00 E25.00\n" +
            "echo:; Maximum Acceleration (units/s2):\n" +
            "echo:  M201 X1000 Y1000 Z100 E10000\n";

        [Fact]
        public void IngestM115_extractsFirmwareAndMachineName()
        {
            var c = new PrinterCapabilities();
            c.IngestM115(SampleM115);
            Assert.StartsWith("Marlin 2.1.2", c.FirmwareName);
            Assert.Equal("Prusa MK3S", c.MachineType);
            Assert.Equal(1, c.ExtruderCount);
        }

        [Fact]
        public void IngestM115_parsesCapabilityRows()
        {
            var c = new PrinterCapabilities();
            c.IngestM115(SampleM115);
            Assert.True(c.Capabilities["EEPROM"]);
            Assert.False(c.Capabilities["VOLUMETRIC"]);
            Assert.True(c.Capabilities["AUTOREPORT_TEMP"]);
        }

        [Fact]
        public void IngestM115_parsesBedSize()
        {
            var c = new PrinterCapabilities();
            c.IngestM115(SampleM115);
            Assert.Equal(250, c.BedSize.X, 3);
            Assert.Equal(210, c.BedSize.Y, 3);
            Assert.Equal(210, c.BedSize.Z, 3);
        }

        [Fact]
        public void IngestM503_parsesM92StepsPerMm()
        {
            var c = new PrinterCapabilities();
            c.IngestM503(SampleM503);
            Assert.NotNull(c.StepsPerMm);
            Assert.Equal(100, c.StepsPerMm.Value.X, 3);
            Assert.Equal(400, c.StepsPerMm.Value.Z, 3);
            Assert.Equal(140, c.StepsPerMm.Value.E, 3);
        }

        [Fact]
        public void IngestM503_parsesM203MaxFeedrate()
        {
            var c = new PrinterCapabilities();
            c.IngestM503(SampleM503);
            Assert.NotNull(c.MaxFeedrate);
            Assert.Equal(300, c.MaxFeedrate.Value.X, 3);
            Assert.Equal(5, c.MaxFeedrate.Value.Z, 3);
        }

        [Fact]
        public void IngestM503_parsesM201MaxAccel()
        {
            var c = new PrinterCapabilities();
            c.IngestM503(SampleM503);
            Assert.NotNull(c.MaxAccel);
            Assert.Equal(1000, c.MaxAccel.Value.X, 3);
            Assert.Equal(10000, c.MaxAccel.Value.E, 3);
        }

        [Fact(Skip = "requires Rhino runtime (Machine.Volume uses Brep)")]
        public void LoadMachine_withBedSize_populatesIntervals()
        {
            var c = new PrinterCapabilities();
            c.IngestM115(SampleM115);
            var m = c.LoadMachine();
            Assert.Equal(0, m.SizeX.Min);
            Assert.Equal(250, m.SizeX.Max);
            Assert.Equal(210, m.SizeY.Max);
        }
    }
}
