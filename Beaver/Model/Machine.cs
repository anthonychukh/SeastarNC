using System.Collections.Generic;
using Rhino.Geometry;
using static System.Math;

namespace Seastar
{
    public enum DriveSystem
    {
        cartesian,
        delta
    }

    public enum BedShape
    {
        rectangular,
        circular,
        custom
    }

    public enum MachineDefault
    {
        dFeedrate = 40
    }

    /// <summary>
    /// Machine class contains machine/printer info, including axes class, tool class, dimension, etc.
    /// </summary>
    public class Machine
    {
        public Brep Volume;
        public Interval SizeX;
        public Interval SizeY;
        public Interval SizeZ;
        public int AxisCount = 3;
        readonly public BedShape Shape;
        readonly public Curve BedShape;
        readonly public DriveSystem system;
        public List<Tool> Tools;
        public string name = "";
        public bool hasCoolant;
        public Point3d parkPos = new Point3d(0, 0, 0);
        public RotationAxes rAxes = new RotationAxes();

        public bool IsDelta = false;
        readonly public Point3d[] dCol = new Point3d[3]; //contain 3 array of x,y,z of col position. ie 3 points. only represent kinematics
        private double Ae;  //END_EFFECTOR_HORIZONTAL_OFFSET
        private double Ar;  //DELTA_RADIUS
        private double L;   //DELTA_DIAGONAL_ROD
        private double Acz; //DELTA_Height
        private double Aco; //CARRIAGE_HORIZONTAL_OFFSET
        private double[] ColAngle = new double[3] { 210 * PI / 180, 330 * PI / 180, 90 * PI / 180 };

        public Machine()
        {
        }

        /*  =========== Parameter essential for delta calibration ===================

                    C, Y-Axis
                    |                      _  |___| CARRIAGE_HORIZONTAL_OFFSET
                    |                     |   |   \
                    |_________ X-axis     |   |    \
                   / \                    |   |     \  DELTA_DIAGONAL_ROD
                  /   \      DELTA_HEIGHT |          \
                 /     \                  |           \    Carriage is at printer center!
                 A      B                 |_           \_____/
                              Tool_H      |            |--| END_EFFECTOR_HORIZONTAL_OFFSET
                                          |_      |----| DELTA_RADIUS
                                              |-----------| PRINTER_RADIUS

            Column angles are measured from X-axis counterclockwise
            "Standard" positions: alpha_A = 210, alpha_B = 330, alpha_C = 90
        */

        /// <summary>
        /// Create a cartesian machine
        /// </summary>
        public Machine(Interval _x, Interval _y, Interval _z, List<Tool> _tools)
        {
            SizeX = _x;
            SizeY = _y;
            SizeZ = _z;

            Volume = new Box(Plane.WorldXY, SizeX, SizeY, SizeZ).ToBrep();
            Shape = Seastar.BedShape.rectangular;
            BedShape = new Rectangle3d(Plane.WorldXY, SizeX, SizeY).ToNurbsCurve();
            Tools = _tools;
            system = DriveSystem.cartesian;
            IsDelta = false;
        }

        /// <summary>
        /// Create a simple delta machine
        /// </summary>
        public Machine(Interval _d, Interval _z, List<Tool> _tools)
        {
            SizeX = _d;
            double _diameter = _d.Max - _d.Min;
            double r = _diameter * 0.5;
            SizeY = SizeX;
            SizeZ = _z;
            Plane pp = new Plane(new Point3d(0, 0, _z.Min), Vector3d.ZAxis);

            var cr = new Circle(pp, r);
            Volume = Brep.CreateFromCylinder(new Cylinder(cr, _z.Max - _z.Min), true, true);
            BedShape = cr.ToNurbsCurve();

            IsDelta = true;
            Shape = Seastar.BedShape.circular;
            Tools = _tools;
        }

        /// <summary>
        /// Create a delta machine with calibration constants and optional rotational axes.
        /// </summary>
        public Machine(Interval _d, Interval _z, double _Ae, double _Ar, double _Aco, double _L, List<Tool> _tools, RotationAxes _axes)
        {
            SizeX = _d;
            double _diameter = _d.Max - _d.Min;
            double r = _diameter * 0.5;
            SizeY = SizeX;
            SizeZ = _z;
            Plane pp = new Plane(new Point3d(0, 0, _z.Min), Vector3d.ZAxis);

            var cr = new Circle(pp, r);
            Volume = Brep.CreateFromCylinder(new Cylinder(cr, _z.Max - _z.Min), true, true);
            BedShape = cr.ToNurbsCurve();
            rAxes = _axes;

            IsDelta = true;
            system = DriveSystem.delta;

            Shape = Seastar.BedShape.circular;
            Tools = _tools;

            Ae = _Ae;
            Ar = _Ar;
            Aco = _Aco;
            L = _L;
            Acz = Sqrt(L * L - Ar * Ar);

            for (int i = 0; i < ColAngle.Length; i++)
            {
                dCol[i] = new Point3d(Ar * Cos(ColAngle[i]), Ar * Sin(ColAngle[i]), _z.Min);
            }
        }

        public override string ToString()
        {
            string msg = "";
            if (name.Length > 0)
            {
                msg += "machine name : " + name + "\n";
            }
            if (IsCircular)
            {
                msg += "machine shape : circular\n";
                double diameter = SizeX.Max - SizeX.Min;
                msg += "machine radius : " + diameter.ToString() + "mm\n";
                msg += "machine height : " + SizeZ.ToString() + "mm\n";
            }
            if (IsRectangular)
            {
                msg += "machine shape : rectangular\n";
                msg += "machine x size : " + SizeX.ToString() + "mm\n";
                msg += "machine y size : " + SizeX.ToString() + "mm\n";
                msg += "machine y size  : " + SizeZ.ToString() + "mm\n";
            }
            if (rAxes.type != RAxesType.None)
            {
                msg += rAxes.ToString();
            }
            for (int i = 0; i < Tools.Count - 1; i++)
            {
                msg += "\ntool 0 ::\n";
                msg += Tools[i].ToString() + "\n";
            }

            return msg;
        }

        public bool IsCircular
        {
            get { return Shape == Seastar.BedShape.circular; }
        }
        public bool IsRectangular
        {
            get { return Shape == Seastar.BedShape.rectangular; }
        }

        //using formula in en.wikipedia.org/wiki/True_range_multilateration
        public Point3d DeltaForwardKinematics(double[] dZ)
        {
            Point3d[] dColP = new Point3d[3];
            for (int ind = 0; ind < 3; ind++)
            {
                dColP[ind] = new Point3d(dCol[ind].X, dCol[ind].Y, dZ[ind]);
            }

            Plane tPln = new Plane(dColP[0], dColP[1], dColP[2]);
            Transform cb = Transform.ChangeBasis(Plane.WorldXY, tPln);
            Transform cbb = Transform.ChangeBasis(tPln, Plane.WorldXY);

            for (int j = 0; j < dColP.Length; j++)
            {
                dColP[j].Transform(cb);
            }

            double x = dCol[1].X * 0.5;
            double V2 = Sqrt(dCol[2].X * dCol[2].X + dCol[2].Y * dCol[2].Y);
            double y = V2 - 2 * dColP[2].X * x / (2 * dColP[2].Y);
            double z = -1 * Sqrt(L * L - x * x - y * y);
            Point3d cartesian = new Point3d(x, y, z);
            cartesian.Transform(cbb);
            return cartesian;
        }
    }
}
