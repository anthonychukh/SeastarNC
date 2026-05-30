using Seastar;
using Xunit;

namespace Seastar.Tests
{
    public class GcodeTests
    {
        [Fact]
        public void AddCheckSum_emptyLine_returnsAsteriskZero()
        {
            // XOR of nothing is 0
            Assert.Equal("*0", Gcode.AddCheckSum(""));
        }

        [Fact]
        public void AddCheckSum_singleChar_returnsAsciiValue()
        {
            // 'A' = 65
            Assert.Equal("A*65", Gcode.AddCheckSum("A"));
        }

        [Fact]
        public void AddCheckSum_knownLine_matchesReprap()
        {
            // Marlin/Repetier reference: "N1 G28*18" — checksum of "N1 G28" is 0x12 = 18
            Assert.Equal("N1 G28*18", Gcode.AddCheckSum("N1 G28"));
        }

        [Fact]
        public void LineSyntax_incrementsLineNumber()
        {
            int n = 5;
            string result = Gcode.LineSyntax("G28", ref n);
            Assert.StartsWith("N5 G28*", result);
            Assert.Equal(6, n);
        }

        [Fact]
        public void LineSyntax_consecutiveCalls_walkN()
        {
            int n = 0;
            Gcode.LineSyntax("M105", ref n);
            Gcode.LineSyntax("M114", ref n);
            string third = Gcode.LineSyntax("G28", ref n);
            Assert.StartsWith("N2 G28*", third);
            Assert.Equal(3, n);
        }
    }
}
