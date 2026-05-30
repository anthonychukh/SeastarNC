using System;
using System.Collections.Generic;
using Grasshopper;
using Grasshopper.Kernel.Data;
using Rhino.Geometry;

namespace Seastar
{
    /// <summary>
    /// SPM axes to be added to RotationalAxes Class
    /// </summary>
    public class SPM : IRotationAxes
    {
        //SPM config, assume η is equally divided
        readonly public double alpha1; //radian
        readonly public double alpha2;
        readonly public double gamma;
        readonly public double beta;
        readonly public double radius;      //radius of base/chasis, from axis to leg
        public Plane homePlane = Plane.WorldXY;    //also centre of rotation
        public Plane targetPlane = Plane.WorldXY;
        public Plane mountPlane = Plane.WorldXY;
        private double minVal = 0.001;


        public readonly double offsetX = 0;   //end effector offset from center
        public readonly double offsetY = 0;
        public readonly double offsetZ = 0;
        public readonly double offsetXmount = 0;   //mount offset from center
        public readonly double offsetYmount = 0;
        public readonly double offsetZmount = 0;

        public List<Vector3d> axesU; //axes
        public List<Vector3d> axesW;
        public List<Vector3d> axesV;

        public double angleAHome = 0; //home state
        public double angleBHome = 0;
        public double angleCHome = 0;
        public double angleA; //current state
        public double angleB;
        public double angleC;

        public SPM()
        {

        }

        public SPM(SPM _other)
        {
            homePlane = _other.homePlane;
            alpha1 = _other.alpha1;
            alpha2 = _other.alpha2;
            gamma = _other.gamma;
            beta = _other.beta;
            radius = _other.radius;
        }
        public SPM(Plane _homePlane, double _alpha1, double _alpha2, double _gamma, double _beta, double _radius)
        {
            if (_alpha1 <= minVal) { _alpha1 = minVal; }
            if (_alpha2 <= minVal) { _alpha2 = minVal; }
            if (_gamma <= minVal) { _gamma = minVal; }
            if (_beta <= minVal) { _beta = minVal; }
            if (_radius <= minVal) { _radius = minVal; }

            homePlane = _homePlane;
            alpha1 = _alpha1;
            alpha2 = _alpha2;
            gamma = _gamma;
            beta = _beta;
            radius = _radius;
        }
        public SPM(Plane _homePlane, double _alpha1, double _alpha2, double _gamma, double _beta, double _radius, Vector3d _planeOffset, Vector3d _mountOffset)
        {
            if (_alpha1 <= minVal) { _alpha1 = minVal; }
            if (_alpha2 <= minVal) { _alpha2 = minVal; }
            if (_gamma <= minVal) { _gamma = minVal; }
            if (_beta <= minVal) { _beta = minVal; }
            if (_radius <= minVal) { _radius = minVal; }

            homePlane = _homePlane;
            alpha1 = _alpha1;
            alpha2 = _alpha2;
            gamma = _gamma;
            beta = _beta;
            radius = _radius;
            offsetX = _planeOffset.X;
            offsetY = _planeOffset.Y;
            offsetZ = _planeOffset.Z;
            offsetXmount = _mountOffset.X;
            offsetYmount = _mountOffset.Y;
            offsetZmount = _mountOffset.Z;
        }


        public double C(double _angle)
        {
            return Math.Cos(_angle);
        }

        public double S(double _angle)
        {
            return Math.Sin(_angle);
        }

        /// <summary>
        /// Return offset plane
        /// </summary>
        public Plane offsetPlane()
        {
            Vector3d ov = new Vector3d(0, 0, 0);
            ov += targetPlane.XAxis * offsetX;
            ov += targetPlane.YAxis * offsetY;
            ov += targetPlane.ZAxis * offsetZ;
            Plane op = new Plane(targetPlane);
            op.Origin += ov;

            return op;
        }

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
        /// offset home plane and mount plane base on new target and offset values
        /// </summary>
        public void UpdateHomeMountPlane()
        {
            this.homePlane = new Plane(this.targetPlane.Origin + this.offsetVector(), Vector3d.ZAxis); //offset plane base on new target
            this.mountPlane = new Plane(this.homePlane.Origin + this.offsetMountVector(), Vector3d.ZAxis);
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

        /*---------------
         * Following kinematics from paper below
         *
         * [Optimum design of spherical parallel manipulators
         * for a prescribed workspace]
         *
         * Shaoping Bai
         * Department of Mechanical Engineering, Aalborg University, Denmark
         */

        /// <summary>
        /// Initiate internal configuration. Update it with UpdateConfig()
        /// </summary>
        /// <param name="_moveToTarget">this should match UpdateConfig()</param>
        public void ComputeInitialConfig(bool _moveToTarget)
        {
            List<Vector3d> lnU = new List<Vector3d>();
            List<Vector3d> lnW = new List<Vector3d>();
            List<Vector3d> lnV = new List<Vector3d>();
            Plane tempHome = homePlane;
            tempHome.Origin = Point3d.Origin;

            if (_moveToTarget)
            {
                tempHome.YAxis = tempHome.YAxis * -1;
                tempHome.XAxis = tempHome.XAxis * -1;
                tempHome.ZAxis = tempHome.ZAxis * -1;
            }

            Transform cb = Transform.ChangeBasis(tempHome, Plane.WorldXY);

            for (int i = 0; i < 3; i++)
            {
                double n = 2 * i * Math.PI / 3;

                Vector3d v = new Vector3d(-1 * S(n) * S(beta), C(n) * S(beta), C(beta));
                v.Unitize();
                v.Transform(cb);

                lnV.Add(v);

                double _initialA = this.InputAngle(v, i);

                switch (i)
                {
                    case 0:
                        angleAHome = _initialA;
                        break;
                    case 1:
                        angleBHome = _initialA;
                        break;
                    case 2:
                        angleCHome = _initialA;
                        break;
                }

                Vector3d u = new Vector3d(-1 * S(n) * S(gamma), C(n) * S(gamma), -1 * C(gamma));
                u.Unitize();
                lnU.Add(u);

                Plane pln = new Plane(homePlane.Origin, u, Vector3d.ZAxis);
                pln.Rotate(_initialA, u);
                Vector3d w = new Vector3d(u);
                w.Rotate(alpha1, pln.ZAxis);

                w.Unitize();
                lnW.Add(w);
            }

            this.axesU = lnU;
            this.axesW = lnW;
            this.axesV = lnV;
        }

        /// <summary>
        /// Update and save current position internally
        /// </summary>
        /// <param name="_target">target plane of end effector</param>
        /// <param name="_moveToTarget">if true, the SPM will move to target location and default Z axis point downward. if false, SPM will be at origin and default Z point up</param>
        public bool UpdateConfig(Plane _target, bool _moveToTarget)
        {
            this.targetPlane = _target;
            List<Vector3d> lnU = new List<Vector3d>();
            List<Vector3d> lnW = new List<Vector3d>();
            List<Vector3d> lnV = new List<Vector3d>();

            //move target origin to worldXY and flip
            //in calculation, default SPM position with Z axis align with world Z
            targetPlane.Origin = Point3d.Origin;
            if (_moveToTarget)
            {
                targetPlane.YAxis = targetPlane.YAxis * -1;
                targetPlane.XAxis = targetPlane.XAxis * -1;
                targetPlane.ZAxis = targetPlane.ZAxis * -1;
            }

            Transform cb = Transform.ChangeBasis(targetPlane, Plane.WorldXY);
            Transform cbb = Transform.ChangeBasis(targetPlane, _target); //should just be a flip and translation

            for (int i = 0; i < 3; i++)
            {
                double n = 2 * i * Math.PI / 3;

                Vector3d v = new Vector3d(-1 * S(n) * S(beta), C(n) * S(beta), C(beta));
                v.Unitize();

                v.Transform(cb); //move v to target plane

                double _initialA = this.InputAngle(v, i);
                if (double.IsNaN(_initialA))
                {
                    return false;
                }
                switch (i)
                {
                    case 0:
                        angleA = _initialA;
                        break;
                    case 1:
                        angleB = _initialA;
                        break;
                    case 2:
                        angleC = _initialA;
                        break;
                }

                Vector3d u = new Vector3d(-1 * S(n) * S(gamma), C(n) * S(gamma), -1 * C(gamma));
                u.Unitize();

                Plane pln = new Plane(Point3d.Origin, u, Vector3d.ZAxis);
                pln.Rotate(_initialA, u);
                Vector3d w = new Vector3d(u);
                w.Rotate(alpha1, pln.ZAxis);
                w.Unitize();

                if (_moveToTarget)
                {
                    v.Transform(cbb);
                    u.Transform(cbb);
                    w.Transform(cbb);
                    targetPlane = _target;
                }

                lnV.Add(v);
                lnU.Add(u);
                lnW.Add(w);
            }

            this.axesU = lnU;
            this.axesW = lnW;
            this.axesV = lnV;

            this.UpdateHomeMountPlane();
            return true;
        }

        /// <summary>
        /// Calculate input angle with the current internal configuration. Works in worldXY only.
        /// </summary>
        public double InputAngle(Vector3d v, int i)
        {
            double n = 2 * i * Math.PI / 3;
            v.Rotate(-1 * n, Vector3d.ZAxis); // return v to leg 1 position

            double a = v.Y * (S(gamma) * C(alpha1) - C(gamma) * S(alpha1)) - v.Z * (C(gamma) * C(alpha1) + S(gamma) * S(alpha1)) - C(alpha2);
            double b = v.X * S(alpha1);
            double c = v.Y * (S(gamma) * C(alpha1) + C(gamma) * S(alpha1)) - v.Z * (C(gamma) * C(alpha1) - S(gamma) * S(alpha1)) - C(alpha2);

            double t = (-2 * b - Math.Sqrt(4 * b * b - 4 * a * c)) / (2 * a);

            double _initialA = 2 * Math.Atan(t);
            return _initialA;
        }

        public List<double> InputAngle()
        {
            List<double> ial = new List<double>();
            for (int i = 0; i < 3; i++)
            {
                double ia = InputAngle(this.axesV[i], i);
                ial.Add(ia);
            }
            return ial;
        }

        /// <summary>
        /// Get absolute input angle. This will not update internal config.
        /// </summary>
        public List<double> InputAngle(Plane _target)
        {
            List<double> ial = new List<double>();
            for (int i = 0; i < 3; i++)
            {
                double n = 2 * i * Math.PI / 3;

                Vector3d v = new Vector3d(-1 * S(n) * S(beta), C(n) * S(beta), C(beta));
                v.Unitize();
                Transform cb = Transform.ChangeBasis(_target, Plane.WorldXY);
                v.Transform(cb);

                ial.Add(this.InputAngle(v, i));
            }
            return ial;
        }

        public bool TestInputAngle(Plane _target)
        {
            for (int i = 0; i < 3; i++)
            {
                double n = 2 * i * Math.PI / 3;

                Vector3d v = new Vector3d(-1 * S(n) * S(beta), C(n) * S(beta), C(beta));
                v.Unitize();
                Transform cb = Transform.ChangeBasis(_target, Plane.WorldXY);
                v.Transform(cb);

                if (double.IsNaN(this.InputAngle(v, i)))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Draw the arcs that represent the SPM arms. Make sure internal configuration has been updated.
        /// </summary>
        public DataTree<Arc> LinkArc()
        {
            DataTree<Arc> la = new DataTree<Arc>();

            for (int i = 0; i < 3; i++)
            {
                GH_Path pth = new GH_Path(i);

                Point3d spt = new Point3d(this.homePlane.Origin + this.axesU[i] * radius);
                Point3d ept = new Point3d(this.homePlane.Origin + this.axesW[i] * radius);
                Vector3d bi = new Vector3d((this.axesU[i] + this.axesW[i]) / 2);
                bi.Unitize();
                Point3d mpt = new Point3d(this.homePlane.Origin + bi * radius);
                Arc a = new Arc(spt, mpt, ept);
                la.Add(a, pth);

                Point3d sptb = new Point3d(this.homePlane.Origin + this.axesW[i] * radius);
                Point3d eptb = new Point3d(this.homePlane.Origin + this.axesV[i] * radius);
                Vector3d bib = new Vector3d((this.axesV[i] + this.axesW[i]) / 2);
                bib.Unitize();
                Point3d mptb = new Point3d(this.homePlane.Origin + bib * radius);
                Arc b = new Arc(sptb, mptb, eptb);
                la.Add(b, pth);
            }
            return la;
        }

        /// <summary>
        /// Work space of this SPM.
        /// </summary>
        /// <param name="_res">resolution along each axis</param>
        /// <param name="_intervalMax">max value of angle interval to check</param>
        #region IRotationAxes
        bool IRotationAxes.TryResolve(Plane target, out double a, out double b, out double c)
        {
            bool ok = UpdateConfig(target, true);
            a = angleA;
            b = angleB;
            c = angleC;
            return ok;
        }

        bool IRotationAxes.IsInWorkspace(Plane target) => TestInputAngle(target);

        Plane IRotationAxes.HomePlane => homePlane;
        Plane IRotationAxes.MountPlane => mountPlane;
        #endregion

        public List<Point3d> WorkSpace(int _res, double _intervalMax)
        {
            int res = _res;
            Interval range = new Interval(_intervalMax * -1, _intervalMax);

            List<Point3d> validPts = new List<Point3d>();
            double dt = (range.Max - range.Min) / res;
            for (int i = 0; i < res; i++)
            {
                for (int j = 0; j < res; j++)
                {
                    for (int k = 0; k < res; k++)
                    {
                        Plane testPln = RotationAxes.RotateXYZ(Plane.WorldXY, i * dt, j * dt, k * dt);
                        if (TestInputAngle(testPln))
                        {
                            validPts.Add(new Point3d(i * dt, j * dt, k * dt));
                        }
                    }
                }
            }
            return validPts;
        }
    }
}
