using System.Collections.Generic;
using Rhino.Geometry;
using Seastar;
using Xunit;

namespace Seastar.Tests
{
    public class BlockTests
    {
        [Fact]
        public void Constructor_rapidMove_setsG0()
        {
            var blk = new Block(new Point3d(10, 20, 30), Plane.WorldXY, 1500, 0);
            Assert.Equal(0, blk.G);
            Assert.Equal(new Point3d(10, 20, 30), blk.coordinate.Value);
            Assert.Equal(1500, blk.F);
            Assert.Equal(0, blk.T);
        }

        [Fact]
        public void Constructor_extruderMove_setsG1AndER()
        {
            var blk = new Block(new Point3d(0, 0, 0), 1500, 0.5, 0);
            Assert.Equal(1, blk.G);
            Assert.Equal(0.5, blk.ER);
        }

        [Fact]
        public void Constructor_mCommandList_preservesParallelArrays()
        {
            var m = new List<int?> { 104, 140, 220 };
            var p = new List<int?> { null, null, null };
            var s = new List<int?> { 200, 60, 100 };
            var blk = new Block(m, p, s);

            Assert.Equal(3, blk.M.Count);
            Assert.Equal(3, blk.P.Count);
            Assert.Equal(3, blk.S.Count);
            Assert.Equal(104, blk.M[0]);
            Assert.Equal(200, blk.S[0]);
        }

        [Fact]
        public void ToGCode_negativeM_emitsAsG()
        {
            // Convention: M-28 encodes G28 so a single M list can carry mixed G/M
            var blk = new Block(-28, null, null);
            string gc = blk.ToGCode(3);
            Assert.Contains("G28", gc);
            Assert.DoesNotContain("M-28", gc);
            Assert.DoesNotContain("M28", gc);
        }

        [Fact]
        public void ToGCode_positiveM_emitsAsM()
        {
            var blk = new Block(104, null, 200);
            string gc = blk.ToGCode(3);
            Assert.Contains("M104", gc);
            Assert.Contains("S200", gc);
        }

        [Fact]
        public void AddM_appendsToAllParallelLists()
        {
            var blk = new Block();
            blk.AddM(104, 200, null);
            blk.AddM(140, 60, null);
            Assert.Equal(2, blk.M.Count);
            Assert.Equal(2, blk.P.Count);
            Assert.Equal(2, blk.S.Count);
        }
    }
}
