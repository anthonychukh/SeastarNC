using System;
using System.Collections.Generic;
using System.IO;
using Rhino.Geometry;
using static System.Math;

namespace Seastar
{
    /// <summary>
    /// Gcode compiler and checker; contains a collection of paths.
    /// </summary>
    public class Gcode
    {
        readonly public List<string> lines = new List<string>();
        public List<Path> paths = new List<Path>();
        public Config config;
        public string psc; //precision
        public bool absPos = true;
        public bool absE = true;
        public string msg = "";

        public Gcode(List<string> _line)
        {
            lines = _line;
        }

        public Gcode() { }

        /// <summary>
        /// Create gcode from path.
        /// </summary>
        public Gcode(Path _path, int _psc, bool _absPos, bool _absE, Config _config)
        {
            this.paths.Add(_path);

            this.absPos = _absPos;
            this.absE = _absE;
            this.config = _path.config;
            this.psc = "F" + _psc.ToString();
            this.config = _config;
        }

        /// <summary>
        /// Internally convert Path to string. Then use ToString to print out lines.
        /// </summary>
        public void UpdateLines(bool _ignoreOS, out string _msg)
        {
            _msg = "";
            int _psc = Convert.ToInt32(psc.Replace("F", ""));

            int pscUnderCount = 0; //check if more precision needed
            double tol = Pow(10, -1 * _psc);
            double lastX = -99999;
            double lastY = -99999;
            double lastZ = -99999;
            Point3d lastPt = new Point3d(config.Machine.parkPos);

            double lastF = -99999;
            double lastS = -99999;
            double lastE = -99999;

            double scale = 1.0;
            Rhino.RhinoDoc doc = Rhino.RhinoDoc.ActiveDoc;
            Rhino.UnitSystem system = doc.ModelUnitSystem;

            #region scale to match machine unit and rhino unit
            if (system.ToString() == "Meters")
            {
                scale = 1000;
                _msg += "Rhino unit = Meters. All points scaled 1000x\n";
            }
            if (system.ToString() == "Millimeters")
            {
                scale = 1;
                _msg += "Rhino unit = Millimeters.\n";
            }
            if (system.ToString() == "Centimeters")
            {
                scale = 10;
                _msg += "Rhino unit = Centimeters. All points scaled 10x\n";
            }
            if (system.ToString() == "Inches")
            {
                scale = 25.4;
                _msg += "Rhino unit = Inches. All points scaled 25.4x\n";
            }
            if (system.ToString() == "Feet")
            {
                scale = 304.8;
                _msg += "Rhino unit = Feet. All points scaled 304.8x\n";
            }
            #endregion

            if (absPos)
                lines.Add("G90 ; Use absolute position");
            else
                lines.Add("G91 ; Use relative position");

            if (absE)
                lines.Add("M82 ; Use absolute E");
            else
                lines.Add("M83 ; Use relative E");

            for (int k = 0; k < paths.Count; k++)
            {
                if (this.config.Machine.Volume == null)
                    msg += "No machine configuration detected";

                for (int j = 0; j < paths[k].blocks.Count; j++)
                {
                    Block nowBlk = paths[k].blocks[j];

                    string text = "";
                    bool moved = false;

                    bool go = true;
                    if (nowBlk.coordinate.HasValue && this.config.Machine.Volume != null)
                    {
                        go = this.config.Machine.Volume.IsPointInside(nowBlk.coordinate.Value, tol, true);
                    }
                    if (!go)
                    {
                        _msg += "Skipped point[" + j.ToString() + "]. Reason: Outside machine boundary.\n";
                        continue;
                    }

                    if (nowBlk.G.HasValue)
                    {
                        text += "G";
                        text += nowBlk.G.Value.ToString();
                    }

                    if (this.config.Machine.rAxes.type != RAxesType.None && nowBlk.coordinate.HasValue)
                    {
                        switch (this.config.Machine.rAxes.type)
                        {
                            case RAxesType.SPM:
                                this.config.Machine.rAxes.spm.UpdateConfig(nowBlk.orientation.Value, true);
                                nowBlk.coordinate = this.config.Machine.rAxes.spm.mountPlane.Origin;
                                break;
                            case RAxesType.SphericalAxes:
                                this.config.Machine.rAxes.sa.UpdateConfig(nowBlk.orientation.Value);
                                nowBlk.coordinate = this.config.Machine.rAxes.sa.mountPlane.Origin;
                                break;
                        }
                    }

                    if (nowBlk.coordinate.HasValue && absPos)
                    {
                        if (Abs(lastX - nowBlk.coordinate.Value.X) > tol)
                        {
                            text += " X";
                            text += nowBlk.coordinate.Value.X.ToString(psc);
                            lastX = nowBlk.coordinate.Value.X;
                            moved = true;
                        }
                        if (Abs(lastY - nowBlk.coordinate.Value.Y) > tol)
                        {
                            text += " Y";
                            text += nowBlk.coordinate.Value.Y.ToString(psc);
                            lastY = nowBlk.coordinate.Value.Y;
                            moved = true;
                        }
                        if (Abs(lastZ - nowBlk.coordinate.Value.Z) > tol)
                        {
                            text += " Z";
                            text += nowBlk.coordinate.Value.Z.ToString(psc);
                            lastZ = nowBlk.coordinate.Value.Z;
                            moved = true;
                        }
                        else
                        {
                            if (lastPt.DistanceTo(nowBlk.coordinate.Value) < tol)
                            {
                                pscUnderCount += 1;
                                moved = true;
                            }
                        }
                    }

                    if (nowBlk.coordinate.HasValue && !absPos)
                    {
                        double moveX = Abs(lastX - nowBlk.coordinate.Value.X);
                        double moveY = Abs(lastY - nowBlk.coordinate.Value.Y);
                        double moveZ = Abs(lastZ - nowBlk.coordinate.Value.Z);

                        if (moveX > tol)
                        {
                            text += " X";
                            text += moveX.ToString(psc);
                            lastX = nowBlk.coordinate.Value.X;
                            moved = true;
                        }
                        if (moveY > tol)
                        {
                            text += " Y";
                            text += nowBlk.coordinate.Value.Y.ToString(psc);
                            lastY = nowBlk.coordinate.Value.Y;
                            moved = true;
                        }
                        if (moveZ > tol)
                        {
                            text += " Z";
                            text += nowBlk.coordinate.Value.Z.ToString(psc);
                            lastZ = nowBlk.coordinate.Value.Z;
                            moved = true;
                        }

                        lastX += moveX;
                        lastY += moveY;
                        lastZ += moveZ;
                    }

                    if (nowBlk.orientation.HasValue)
                    {
                        if (config.Machine.rAxes.type == RAxesType.SPM)
                        {
                            SPM s1 = config.Machine.rAxes.spm;

                            s1.UpdateConfig(nowBlk.orientation.Value, false);

                            List<double> angles = new List<double>();
                            for (int i = 0; i < 3; i++)
                            {
                                double ia = s1.InputAngle(s1.axesV[i], i);
                                ia *= 180 / Math.PI;
                                angles.Add(ia);
                            }

                            text += " A";
                            text += angles[0].ToString(psc);
                            text += " B";
                            text += angles[1].ToString(psc);
                            text += " C";
                            text += angles[2].ToString(psc);
                        }
                        if (config.Machine.rAxes.type == RAxesType.None)
                        {
                            if (nowBlk.orientation.Value != Plane.WorldXY)
                            {
                                msg += "A,B,C value cannot be generated because rotational axes mechanism was not specified.";
                            }
                        }
                    }

                    if (nowBlk.F.HasValue)
                    {
                        if (Abs(lastF - nowBlk.F.Value) > tol)
                        {
                            text += " F";
                            text += nowBlk.F.Value.ToString("F0");
                            lastF = nowBlk.F.Value;
                        }
                    }

                    if (nowBlk.ER.HasValue && moved && absE)
                    {
                        double er = nowBlk.ER.Value;
                        double dist = lastPt.DistanceTo(nowBlk.coordinate.Value);
                        double e = er / dist;
                        lastE += e;

                        text += " E";
                        text += lastE.ToString();
                    }

                    if (nowBlk.ER.HasValue && moved && !absE)
                    {
                        double er = nowBlk.ER.Value;
                        double dist = lastPt.DistanceTo(nowBlk.coordinate.Value);
                        double e = er / dist;

                        text += " E";
                        text += e.ToString();
                    }

                    if (nowBlk.SS.HasValue && Abs(lastS - nowBlk.SS.Value) > tol)
                    {
                        text += " S";
                        text += nowBlk.SS.Value.ToString();
                        lastS = nowBlk.SS.Value;
                    }

                    if (nowBlk.M.Count > 0)
                    {
                        for (int i = 0; i < nowBlk.M.Count; i++)
                        {
                            if (nowBlk.M[i].HasValue)
                            {
                                if (nowBlk.M[i].Value >= 0)
                                {
                                    text += " M";
                                    text += nowBlk.M[i].Value.ToString();
                                }
                                else
                                {
                                    text += "G";
                                    text += (nowBlk.M[i].Value * -1).ToString();
                                }
                                text += " ";
                            }
                            if (nowBlk.P[i].HasValue)
                            {
                                text += "P";
                                text += nowBlk.P[i].Value.ToString();
                                text += " ";
                            }
                            if (nowBlk.S[i].HasValue)
                            {
                                text += "S";
                                text += nowBlk.S[i].Value.ToString();
                                text += " ";
                            }
                        }
                    }
                    if (moved)
                    {
                        lastPt = nowBlk.coordinate.Value;
                    }

                    this.lines.Add(text);
                }
            }

            if (pscUnderCount > 0)
            {
                _msg += "warning! points get closer than the precision allowed " + psc.ToString() + " times! Consider higher precision.";
            }
        }

        /// <summary>
        /// Print out string stored in gcode. Make sure you have used UpdateLines before using ToString.
        /// </summary>
        public override string ToString()
        {
            string txt = "";
            for (int i = 0; i < this.lines.Count; i++)
            {
                txt += this.lines[i];
                txt += "\n";
            }
            return txt;
        }

        public static string AddCheckSum(string _line)
        {
            int cs = 0;
            for (int i = 0; i < _line.Length; i++)
                cs ^= _line[i];
            cs &= 0xff;

            return _line + "*" + cs.ToString();
        }

        /// <summary>
        /// Add line number and check sum to each line of gcode string.
        /// </summary>
        public static string LineSyntax(string _line, ref int _lineNum)
        {
            string ln = $"N{_lineNum} {_line}";
            _lineNum++;
            return AddCheckSum(ln);
        }

        public static string SaveFile(string loc, string name, string ext, List<string> lines, bool overwrite, bool write)
        {
            string[] ln = lines.ToArray();

            //file path
            if (loc[loc.Length - 1] != '\\')
            {
                loc += "\\";
            }
            if (ext[0] != '.')
            {
                ext = "." + ext;
            }
            if (!Directory.Exists(loc))
            {
                Directory.CreateDirectory(loc);
            }

            string msg = "Ready to write file";

            string path = loc + name + ext;

            if (write)
            {
                if (!System.IO.File.Exists(path))
                {
                    System.IO.File.WriteAllLines(path, ln);
                    msg = "File saved to " + path;
                }
                else
                {
                    if (overwrite)
                    {
                        System.IO.File.WriteAllLines(path, ln);
                        msg = "File overwritten, saved to " + path;
                    }
                    else
                    {
                        int i = 1; bool saved = false;
                        do
                        {
                            string pathi = loc + name + "_" + i.ToString() + ext;
                            if (!System.IO.File.Exists(pathi))
                            {
                                System.IO.File.WriteAllLines(pathi, ln);
                                saved = true;
                                msg = "File saved incrementally to " + path;
                            }
                            else
                            {
                                i++;
                            }
                        } while (!saved);
                    }
                }
            }
            return msg;
        }
    }
}
