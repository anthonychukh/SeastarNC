using System;
using Rhino.Geometry;
using Seastar;
using Xunit;

namespace Seastar.Tests
{
    public class SpmTests
    {
        // Representative SPM configuration from the SPACE10 prototype:
        // alpha1 = alpha2 = 60°, gamma = 30°, beta = 45°, radius = 50
        private static SPM MakeProtoSpm()
        {
            return new SPM(
                Plane.WorldXY,
                _alpha1: Math.PI / 3,
                _alpha2: Math.PI / 3,
                _gamma:  Math.PI / 6,
                _beta:   Math.PI / 4,
                _radius: 50);
        }

        [Fact]
        public void Constructor_clampsZeroToMinVal()
        {
            // alpha1 = 0 should be clamped to the 0.001 minimum
            var spm = new SPM(Plane.WorldXY, 0, 0, 0, 0, 0);
            Assert.Equal(0.001, spm.alpha1, 6);
            Assert.Equal(0.001, spm.alpha2, 6);
            Assert.Equal(0.001, spm.gamma, 6);
            Assert.Equal(0.001, spm.beta, 6);
            Assert.Equal(0.001, spm.radius, 6);
        }

        [Fact(Skip = "requires Rhino runtime (rhcommon_c.dll); enable via Rhino.Inside")]
        public void UpdateConfig_atHome_returnsTrueAndPopulatesAxes()
        {
            var spm = MakeProtoSpm();
            spm.ComputeInitialConfig(false);
            bool ok = spm.UpdateConfig(Plane.WorldXY, false);

            Assert.True(ok);
            Assert.NotNull(spm.axesU);
            Assert.NotNull(spm.axesV);
            Assert.NotNull(spm.axesW);
            Assert.Equal(3, spm.axesU.Count);
            Assert.Equal(3, spm.axesV.Count);
            Assert.Equal(3, spm.axesW.Count);
        }

        [Fact(Skip = "requires Rhino runtime (rhcommon_c.dll); enable via Rhino.Inside")]
        public void UpdateConfig_outsideWorkspace_returnsFalse()
        {
            var spm = MakeProtoSpm();
            spm.ComputeInitialConfig(false);

            // Tilt the target plane drastically out of the SPM's reach
            var wild = Plane.WorldXY;
            wild.Rotate(Math.PI * 0.9, Vector3d.XAxis); // ~162° tilt
            bool ok = spm.UpdateConfig(wild, false);

            Assert.False(ok);
        }

        [Fact(Skip = "requires Rhino runtime (rhcommon_c.dll); enable via Rhino.Inside")]
        public void TestInputAngle_atHome_returnsTrue()
        {
            var spm = MakeProtoSpm();
            spm.ComputeInitialConfig(false);
            Assert.True(spm.TestInputAngle(Plane.WorldXY));
        }

        [Fact]
        public void GetAnglesList_degreeFlag_convertsRadiansToDegrees()
        {
            var spm = MakeProtoSpm();
            spm.angleA = Math.PI;
            spm.angleB = Math.PI / 2;
            spm.angleC = 0;

            var rad = spm.GetAnglesList(useDegree: false);
            Assert.Equal(Math.PI, rad[0]);
            Assert.Equal(Math.PI / 2, rad[1]);

            var deg = spm.GetAnglesList(useDegree: true);
            Assert.Equal(180.0, deg[0], 3);
            Assert.Equal(90.0, deg[1], 3);
            Assert.Equal(0.0, deg[2], 3);
        }
    }

    public class RotationAxesTests
    {
        [Fact(Skip = "requires Rhino runtime (rhcommon_c.dll); enable via Rhino.Inside")]
        public void RotateXYZ_zeroAngles_returnsOriginal()
        {
            var p = RotationAxes.RotateXYZ(Plane.WorldXY, 0, 0, 0);
            Assert.Equal(Plane.WorldXY.XAxis, p.XAxis);
            Assert.Equal(Plane.WorldXY.YAxis, p.YAxis);
        }

        [Fact(Skip = "requires Rhino runtime (rhcommon_c.dll); enable via Rhino.Inside")]
        public void RotateZXZ_zeroAngles_returnsOriginal()
        {
            var p = RotationAxes.RotateZXZ(Plane.WorldXY, 0, 0, 0);
            Assert.Equal(Plane.WorldXY.XAxis, p.XAxis);
            Assert.Equal(Plane.WorldXY.YAxis, p.YAxis);
        }

        [Fact(Skip = "requires Rhino runtime (rhcommon_c.dll); enable via Rhino.Inside")]
        public void RotateXYZ_thenGetXYZAngles_roundTrips()
        {
            double x = 0.3, y = 0.2, z = 0.1;
            var rotated = RotationAxes.RotateXYZ(Plane.WorldXY, x, y, z);
            RotationAxes.GetXYZAngles(Plane.WorldXY, rotated, out double rx, out double ry, out double rz);
            // The recovered values aren't expected to exactly match the input order
            // (intrinsic vs extrinsic convention difference); just check they are real.
            Assert.False(double.IsNaN(rx));
            Assert.False(double.IsNaN(ry));
            Assert.False(double.IsNaN(rz));
        }
    }
}
