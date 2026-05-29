using System;
using System.Collections.Generic;
using Rhino.Geometry;

namespace Seastar
{
    /// <summary>
    /// Contains location and speed etc. of a gcode point (one line of code).
    /// </summary>
    public class Block
    {
        public Point3d? coordinate;
        public Plane? orientation;   //six axis
        public Arc? arc;
        public double? F;            //Feed rate mm/min
        public double? ER;           //Extrusion rate mm^3/min
        public int? SS;              //Spindle speed
        public int? G;
        public int? T;               //tool to use
        public List<int?> M = new List<int?>();  //List of M-command. P, S, Pin and PWM should have same length otherwise null value
        public List<int?> P = new List<int?>();
        public List<int?> S = new List<int?>();

        public string comment = "";

        public Block()
        {
        }

        /// <summary>
        /// Rapid movement G0 command.
        /// </summary>
        public Block(Point3d _location, Plane _orientation, double _feedRate, int _toolIndex)
        {
            G = 0;
            coordinate = _location;
            Plane pln = new Plane(_orientation);
            pln.Origin = _location;
            orientation = pln;

            F = _feedRate;
            T = _toolIndex;
        }

        /// <summary>
        /// 3D printing linear move.
        /// </summary>
        public Block(Point3d _location, double _feedRate, double? _extrusionRate, int _toolIndex)
        {
            G = 1;
            coordinate = _location;
            F = _feedRate;
            ER = _extrusionRate;
            T = _toolIndex;
        }

        /// <summary>
        /// Generic waypoint for printing and milling.
        /// </summary>
        public Block(Point3d? _location, Plane? _orientation, double? _feedRate, double? _ES, int _toolIndex)
        {
            if (_feedRate == null)
            {
                Console.WriteLine("must provide feed rate for way point");
                return;
            }
            if (_ES == null)
            {
                G = (int)Command.GList.RapidPosition;
            }
            else
            {
                G = (int)Command.GList.LinearPosition;
                ER = _ES;
            }

            coordinate = _location;

            if (_orientation.HasValue)
            {
                Plane pln = new Plane(_orientation.Value);
                pln.Origin = _location.Value;
                orientation = pln;
            }

            F = _feedRate;
            T = _toolIndex;
        }

        /// <summary>
        /// Arc move.
        /// </summary>
        public Block(Point3d? _centre, Arc _arc, double _feedRate, double _ES, int _toolIndex)
        {
            coordinate = _centre;
            arc = _arc;
            F = _feedRate;
            ER = _ES;
            T = _toolIndex;
        }

        /// <summary>
        /// New M command block.
        /// </summary>
        public Block(int? _M, int? _P, int? _S)
        {
            List<int?> mm = new List<int?>();
            List<int?> pp = new List<int?>();
            List<int?> ss = new List<int?>();

            mm.Add(_M);
            pp.Add(_P);
            ss.Add(_S);
            M = mm;
            S = ss;
            P = pp;
        }

        /// <summary>
        /// New M command block with parallel lists.
        /// </summary>
        public Block(List<int?> _M, List<int?> _P, List<int?> _S)
        {
            if (_M.Count != _S.Count || _M.Count != _P.Count)
            {
                Console.WriteLine("Block(List<int?> _M, List<int?> _S, List<int?> _P), all list should be same length");
                return;
            }
            M = _M;
            S = _S;
            P = _P;
        }

        /// <summary>
        /// Append new M command to this block.
        /// </summary>
        public void AddM(int _M, int? _S, int? _P)
        {
            this.M.Add(_M);
            this.S.Add(_S);
            this.P.Add(_P);
        }

        public void Overlap(Block _block, bool _overwrite)
        {
            if (!this.G.HasValue || _overwrite && _block.G.HasValue)
            {
                this.G = _block.G;
            }
            if (!this.coordinate.HasValue || _overwrite && _block.coordinate.HasValue)
            {
                this.coordinate = _block.coordinate;
            }
            if (!this.orientation.HasValue || _overwrite && _block.orientation.HasValue)
            {
                this.orientation = _block.orientation;
            }
            if (!this.arc.HasValue || _overwrite && _block.arc.HasValue)
            {
                this.arc = _block.arc;
            }
            if (!this.F.HasValue || _overwrite && _block.F.HasValue)
            {
                this.F = _block.F;
            }
            if (!this.ER.HasValue || _overwrite && _block.ER.HasValue)
            {
                this.ER = _block.ER;
            }
            if (!this.T.HasValue || _overwrite && _block.T.HasValue)
            {
                this.T = _block.T;
            }
            M.AddRange(_block.M);
            P.AddRange(_block.P);
            S.AddRange(_block.S);
        }

        /// <summary>
        /// Convert block into Gcode.
        /// </summary>
        public string ToGCode(int _psc)
        {
            string text = "";
            string psc = "F" + _psc.ToString();

            if (this.G.HasValue)
            {
                text += "G";
                text += this.G.Value.ToString();
                text += " ";
            }
            if (this.coordinate.HasValue)
            {
                text += "X";
                text += this.coordinate.Value.X.ToString(psc);
                text += " Y";
                text += this.coordinate.Value.Y.ToString(psc);
                text += " Z";
                text += this.coordinate.Value.Z.ToString(psc);
                text += " ";
            }
            // orientation emission lives in Gcode.UpdateLines (this branch is preview-only)
            if (this.F.HasValue)
            {
                text += "F";
                text += this.F.Value.ToString("F0");
                text += " ";
            }
            if (this.ER.HasValue)
            {
                text += "ExtrusionRate";
                text += this.ER.Value.ToString();
                text += " ";
            }
            if (this.SS.HasValue)
            {
                text += "SpindleSpeed";
                text += this.SS.Value.ToString();
                text += " ";
            }

            if (M.Count > 0)
            {
                for (int i = 0; i < M.Count; i++)
                {
                    if (this.M[i].HasValue)
                    {
                        if (M[i].Value >= 0)
                        {
                            text += "M";
                            text += this.M[i].Value.ToString();
                        }
                        else
                        {
                            text += "G";
                            text += (this.M[i].Value * -1).ToString();
                        }

                        text += " ";
                    }
                    if (this.P[i].HasValue)
                    {
                        text += "P";
                        text += this.P[i].Value.ToString();
                        text += " ";
                    }
                    if (this.S[i].HasValue)
                    {
                        text += "S";
                        text += this.S[i].Value.ToString();
                        text += " ";
                    }
                    text += "\n";
                }
            }

            return text;
        }
    }
}
