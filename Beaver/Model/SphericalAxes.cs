using System;
using System.Collections.Generic;
using Rhino.Geometry;

namespace Seastar
{
    /// <summary>
    /// Spherical axes to be added to RotationalAxes Class
    /// </summary>
    public class SphericalAxes : IRotationAxes
    {
        public readonly Interval aRange;
        public readonly Interval bRange;
        public readonly Interval cRange;
        public Plane homePlane = new Plane(Plane.WorldXY); //origin
        public Plane targetPlane = new Plane(Plane.WorldXY);
        public Plane mountPlane;
        public byte system;
        public List<Line> axes = new List<Line>();

        //00 - 00(first xy) - 00(second xy) - 00(third xy)
        //00100100 = xyz = 72
        //00100001 = xzy = 33
        //00011000 = yxz = 24
        //00010010 = yzx = 18
        //00001001 = zxy = 9
        //00001000 = zxz = 8
        //00000110 = zyx = 6

        public readonly double offsetX = 0;      //end effector offset from center plane
        public readonly double offsetY = 0;
        public readonly double offsetZ = 0;
        public readonly double offsetXmount = 0; //mount offset from center plane
        public readonly double offsetYmount = 0;
        public readonly double offsetZmount = 0;

        public double angleA;           //current state
        public double angleB;
        public double angleC;


        public SphericalAxes() { }

        /// <param name="_system">xyz = 72, zxz = 8, zyx = 6</param>
        public SphericalAxes(Plane _homePlane, int _system, Interval _aRange, Interval _bRange, Interval _cRange, Vector3d _planeOffset, Vector3d _mountOffset)
        {
            homePlane = _homePlane;
            targetPlane = _homePlane;
            system = (byte)_system;
            aRange = _aRange;
            bRange = _bRange;
            cRange = _cRange;

            offsetX = _planeOffset.X;
            offsetY = _planeOffset.Y;
            offsetZ = _planeOffset.Z;
            offsetXmount = _mountOffset.X;
            offsetYmount = _mountOffset.Y;
            offsetZmount = _mountOffset.Z;
        }

        /// <summary>
        /// Offset vector pointing from origin to end effector.
        /// </summary>
        public Vector3d offsetVector()
        {
            Vector3d ov = new Vector3d(0, 0, 0);
            ov += targetPlane.XAxis * offsetX;
            ov += targetPlane.YAxis * offsetY;
            ov += targetPlane.ZAxis * offsetZ;
            ov *= -1;

            return ov;
        }

        public Vector3d offsetMountVector()
        {
            Vector3d ov = new Vector3d(0, 0, 0);
            ov += homePlane.XAxis * offsetXmount;
            ov += homePlane.YAxis * offsetYmount;
            ov += homePlane.ZAxis * offsetZmount;

            return ov;
        }

        /// <summary>
        /// Offset home plane and mount plane and axes line based on new target and offset values.
        /// </summary>
        public void UpdateHomeMountPlane()
        {
            this.homePlane = new Plane(this.targetPlane.Origin + this.offsetVector(), Vector3d.ZAxis); //offset plane base on new target
            this.mountPlane = new Plane(this.homePlane.Origin + this.offsetMountVector(), Vector3d.ZAxis);

            this.axes.Clear();
            Line a1 = new Line(homePlane.Origin, targetPlane.ZAxis * offsetZ);
            Line a2 = new Line(homePlane.Origin, mountPlane.ZAxis * offsetZmount);
            this.axes.Add(a1);
            this.axes.Add(a2);
        }

        public List<double> GetAnglesList(bool useDegree)
        {
            List<double> angles = new List<double>();
            if (useDegree)
            {
                angles.Add(angleA * 180 / Math.PI);
                angles.Add(angleB * 180 / Math.PI);
                angles.Add(angleC * 180 / Math.PI);
            }
            else
            {
                angles.Add(angleA);
                angles.Add(angleB);
                angles.Add(angleC);
            }
            return angles;
        }

        public void UpdateConfig(Plane _target)
        {
            this.targetPlane = _target;
            if (!GetPlaneRotation(out angleA, out angleB, out angleC))
            {
                return;
            }
            UpdateHomeMountPlane();
        }

        public void RotatePlane(double _a, double _b, double _c)
        {
            if (system == 72) //is xyz
            {
                this.targetPlane = RotationAxes.RotateXYZ(this.homePlane, _a, _b, _c);
            }
            if (system == 8) //is zxz
            {
                this.targetPlane = RotationAxes.RotateZXZ(this.homePlane, _a, _b, _c);
            }
        }

        #region IRotationAxes
        bool IRotationAxes.TryResolve(Plane target, out double a, out double b, out double c)
        {
            UpdateConfig(target);
            a = angleA;
            b = angleB;
            c = angleC;
            return !double.IsNaN(a);
        }

        bool IRotationAxes.IsInWorkspace(Plane target)
        {
            // Euler decomposition is defined everywhere except at gimbal lock,
            // which GetPlaneRotation already handles. Treat NaN result as out.
            var saved = targetPlane;
            try
            {
                targetPlane = target;
                if (!GetPlaneRotation(out double a, out double b, out double c)) return false;
                return !(double.IsNaN(a) || double.IsNaN(b) || double.IsNaN(c));
            }
            finally
            {
                targetPlane = saved;
            }
        }

        Plane IRotationAxes.HomePlane => homePlane;
        Plane IRotationAxes.MountPlane => mountPlane;
        #endregion

        public bool GetPlaneRotation(out double _a, out double _b, out double _c)
        {
            if (system == 72) //is xyz
            {
                RotationAxes.GetXYZAngles(this.homePlane, this.targetPlane, out _a, out _b, out _c);
                return true;
            }
            if (system == 8) //is zxz
            {
                RotationAxes.GetZXZAngles(this.homePlane, this.targetPlane, out _a, out _b, out _c);
                return true;
            }
            else
            {
                _a = double.NaN;
                _b = double.NaN;
                _c = double.NaN;
                return false;
            }
        }
    }
}
