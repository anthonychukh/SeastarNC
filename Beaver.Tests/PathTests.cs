using System.Collections.Generic;
using Rhino.Geometry;
using Seastar;
using Xunit;

namespace Seastar.Tests
{
    public class PathTests
    {
        private static Block WayPoint(double x, double y, double z) =>
            new Block(new Point3d(x, y, z), 1500, 0.5, 0);

        [Fact]
        public void Constructor_singleBlock_setsStartEndToZero()
        {
            var p = new Path(WayPoint(0, 0, 0));
            Assert.Equal(0, p.startCoori);
            Assert.Equal(0, p.endCoori);
            Assert.Equal(1, p.Length);
        }

        [Fact]
        public void Constructor_commandOnlyBlock_leavesStartEndNull()
        {
            var p = new Path(new Block(104, null, 200));
            Assert.Null(p.startCoori);
            Assert.Null(p.endCoori);
        }

        [Fact]
        public void Add_appendsWaypoint_updatesEndCoori()
        {
            var p = new Path(WayPoint(0, 0, 0));
            p.Add(WayPoint(10, 0, 0));
            Assert.Equal(0, p.startCoori);
            Assert.Equal(1, p.endCoori);
            Assert.Equal(2, p.Length);
        }

        [Fact]
        public void Flip_reversesBlocksAndSwapsCoori()
        {
            var p = new Path(new List<Block>
            {
                WayPoint(0, 0, 0),
                WayPoint(5, 0, 0),
                WayPoint(10, 0, 0)
            });
            Assert.Equal(0, p.startCoori);
            Assert.Equal(2, p.endCoori);

            p.Flip();
            Assert.Equal(new Point3d(10, 0, 0), p.StartCoor);
            Assert.Equal(new Point3d(0, 0, 0), p.EndCoor);
        }

        [Fact]
        public void Join_endTouchesStart_returnsTrue()
        {
            var a = new Path(new List<Block> { WayPoint(0, 0, 0), WayPoint(10, 0, 0) });
            var b = new Path(new List<Block> { WayPoint(10, 0, 0), WayPoint(20, 0, 0) });

            Assert.True(a.Join(b, _tolerance: 0.001, _preserveDirection: true));
        }

        [Fact]
        public void Join_disjointPaths_returnsFalse()
        {
            var a = new Path(new List<Block> { WayPoint(0, 0, 0), WayPoint(10, 0, 0) });
            var b = new Path(new List<Block> { WayPoint(100, 0, 0), WayPoint(110, 0, 0) });

            Assert.False(a.Join(b, _tolerance: 0.001, _preserveDirection: true));
        }

        [Fact]
        public void ToPolyline_extractsOnlyWaypoints()
        {
            var p = new Path(new List<Block>
            {
                WayPoint(0, 0, 0),
                new Block(104, null, 200), // command-only, no coordinate
                WayPoint(10, 0, 0)
            });

            var pl = p.ToPolyline();
            Assert.Equal(2, pl.Count);
        }

        [Fact]
        public void FeedRange_returnsMinMaxOfFeeds()
        {
            var p = new Path(new List<Block>
            {
                new Block(new Point3d(0, 0, 0), 100, 0.5, 0),
                new Block(new Point3d(10, 0, 0), 500, 0.5, 0),
                new Block(new Point3d(20, 0, 0), 200, 0.5, 0)
            });
            var range = p.FeedRange();
            Assert.Equal(100, range.Min);
            Assert.Equal(500, range.Max);
        }
    }
}
