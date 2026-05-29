using Rhino.Geometry;
using static System.Math;

namespace Seastar
{
    public enum RAxesType
    {
        None,
        SPM,
        SphericalAxes
    }

    /// <summary>
    /// RotationalAxes contains classes like SPM, Spherical class, etc.
    /// </summary>
    public class RotationAxes
    {
        public SPM spm;
        public SphericalAxes sa;
        public RAxesType type;

        public RotationAxes()
        {
            type = RAxesType.None;
        }
        public RotationAxes(SPM _spm)
        {
            spm = _spm;
            type = RAxesType.SPM;
        }

        public RotationAxes(SphericalAxes _sa)
        {
            sa = _sa;
            type = RAxesType.SphericalAxes;
        }

        /// <summary>
        /// Return a rotated plane according to Euler Angle/ZXZ
        /// </summary>
        public static Plane RotateZXZ(Plane _pln, double _alpha, double _beta, double _gamma)
        {
            _pln.Rotate(_alpha, _pln.ZAxis);
            _pln.Rotate(_beta, _pln.XAxis);
            _pln.Rotate(_gamma, _pln.ZAxis);

            return _pln;
        }

        public static void GetZXZAngles(Plane _home, Plane _target, out double _z0, out double _x, out double _z1)
        {
            _home.Origin = Point3d.Origin;
            _target.Origin = Point3d.Origin;

            Transform e = Transform.ChangeBasis(_home, _target);

            _x = Acos(e.M33);
            if (_x == 0 || _x % PI == 0) //singularity
            {
                _z1 = 0;
                _z0 = Vector3d.VectorAngle(_home.XAxis, _target.XAxis);
            }
            else
            {
                _z0 = Acos(-1 * e.M23 / Sin(_x));
                _z1 = Acos(e.M32 / Sin(_x));
            }
        }

        /// <summary>
        /// Return a rotated plane by its local x, y, z axes in this order.
        /// </summary>
        public static Plane RotateXYZ(Plane _pln, double _x, double _y, double _z)
        {
            _pln.Rotate(_x, _pln.XAxis);
            _pln.Rotate(_y, _pln.YAxis);
            _pln.Rotate(_z, _pln.ZAxis);

            return _pln;
        }

        /// <summary>
        /// Get the xyz rotation for this rotational transformation.
        /// </summary>
        public static void GetXYZAngles(Plane _home, Plane _target, out double _x, out double _y, out double _z)
        {
            _home.Origin = Point3d.Origin;
            _target.Origin = Point3d.Origin;

            Transform e = Transform.ChangeBasis(_home, _target);
            _x = -1 * Asin(e.M33);
            _y = Atan2(e.M32 / Cos(_x), e.M33 / Cos(_x));
            _z = Atan2(e.M21 / Cos(_x), e.M11 / Cos(_x));
        }

        /// <summary>
        /// Return a rotated plane by its local x, y, z axes in this order.
        /// </summary>
        /// <param name="_mode">Rotate axes order. 00 - 00(first xy) - 00(second xy) - 00(third xy)</param>
        public static Plane RotatePlane(Plane _pln, double _a, double _b, double _c, int _mode)
        {
            byte flag = (byte)_mode;
            //first rotation
            if ((flag & 48) == 32) _pln.Rotate(_a, _pln.XAxis);
            if ((flag & 48) == 16) _pln.Rotate(_a, _pln.YAxis);
            if ((flag & 48) == 0) _pln.Rotate(_a, _pln.ZAxis);
            //second rotation
            if ((flag & 12) == 8) _pln.Rotate(_a, _pln.XAxis);
            if ((flag & 12) == 4) _pln.Rotate(_a, _pln.YAxis);
            if ((flag & 12) == 0) _pln.Rotate(_a, _pln.ZAxis);
            //third rotation
            if ((flag & 3) == 2) _pln.Rotate(_a, _pln.XAxis);
            if ((flag & 3) == 1) _pln.Rotate(_a, _pln.YAxis);
            if ((flag & 3) == 0) _pln.Rotate(_a, _pln.ZAxis);

            return _pln;
        }

        public override string ToString()
        {
            switch (this.type)
            {
                case RAxesType.SPM:
                    return "Rotational axis: SPM";
                case RAxesType.SphericalAxes:
                    return "Rotational axis: Spherical Axes";
                case RAxesType.None:
                    return "Rotational axis: None";
            }

            return "Rotational axis type returns null";
        }
    }
}
