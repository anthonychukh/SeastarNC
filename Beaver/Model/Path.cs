using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using Rhino.Geometry;

namespace Seastar
{
    /// <summary>
    /// Contains a list of Blocks.
    /// </summary>
    public class Path
    {
        public List<Block> blocks = new List<Block>();
        public int? startCoori;
        public int? endCoori;
        public Color DefaultColor = Color.Red;
        public Config config = new Config();
        public List<int> Servo = new List<int>();

        public Path(Block _block)
        {
            this.blocks = new List<Block>();
            this.blocks.Add(_block);
            if (_block.coordinate.HasValue)
            {
                startCoori = 0;
                endCoori = 0;
            }
        }
        public Path(Block _block, Config _config)
        {
            this.blocks = new List<Block>();
            this.blocks.Add(_block);
            if (_block.coordinate.HasValue)
            {
                startCoori = 0;
                endCoori = 0;
            }
            config = _config;
        }

        /// <summary>
        /// Construct path from waypoints.
        /// </summary>
        public Path(List<Block> _wayPoints)
        {
            this.blocks = _wayPoints;

            int nowStarti = -1;
            do
            {
                nowStarti++;
            } while (!_wayPoints[nowStarti].coordinate.HasValue && nowStarti < _wayPoints.Count - 1);

            if (nowStarti == _wayPoints.Count - 1)  //none of the blocks contains coordinate, just command line
            {
                startCoori = null;
                endCoori = null;
            }
            else
            {
                startCoori = nowStarti;

                int nowEndi = _wayPoints.Count;
                do
                {
                    nowEndi--;
                } while (!_wayPoints[nowEndi].coordinate.HasValue && nowEndi > 0);

                endCoori = nowEndi;
            }
        }

        public Path(List<Block> _wayPoints, Config _config)
        {
            this.blocks = _wayPoints;

            int nowStarti = -1;
            do
            {
                nowStarti++;
            } while (_wayPoints.Count > 0 && !_wayPoints[nowStarti].coordinate.HasValue && nowStarti < _wayPoints.Count - 1);

            if (nowStarti == _wayPoints.Count - 1)
            {
                startCoori = null;
                endCoori = null;
            }
            else
            {
                startCoori = nowStarti;

                int nowEndi = _wayPoints.Count;
                do
                {
                    nowEndi--;
                } while (_wayPoints.Count > 0 && !_wayPoints[nowEndi].coordinate.HasValue && nowEndi > 0);

                endCoori = nowEndi;
            }
            config = _config;
        }

        public Path(Path _other)
        {
            blocks = new List<Block>(_other.blocks);
            startCoori = _other.startCoori;
            endCoori = _other.endCoori;
            config = _other.config;
        }

        public Path() { }

        public int Length
        {
            get { return this.blocks.Count; }
        }

        public Point3d StartCoor
        {
            get { return new Point3d(this.blocks[this.startCoori.Value].coordinate.Value); }
        }

        public Point3d EndCoor
        {
            get { return new Point3d(this.blocks[this.endCoori.Value].coordinate.Value); }
        }

        public void Flip()
        {
            blocks.Reverse();

            var temp = startCoori;
            startCoori = blocks.Count - 1 - endCoori;
            endCoori = blocks.Count - 1 - temp;
        }

        public void Add(Block _block)
        {
            this.blocks.Add(_block);
            if (startCoori == null && _block.coordinate.HasValue) //if current has no start and end
            {
                this.startCoori = this.blocks.Count - 1;
            }
            if (startCoori != null && _block.coordinate.HasValue) //if this point is added to path with start
            {
                this.endCoori = this.blocks.Count - 1;
            }
        }

        public void Add(Path _path)
        {
            this.Insert(_path, this.blocks.Count);
        }

        public void Insert(Block _block, int i)
        {
            if (startCoori != null)
            {
                if (i < startCoori && _block.coordinate.HasValue)
                {
                    startCoori = i;
                }
                if (i > endCoori && _block.coordinate.HasValue)
                {
                    endCoori = i;
                }
                else
                {
                    if (startCoori != null)
                    {
                        endCoori += 1;
                    }
                }
            }
            else
            {
                if (_block.coordinate.HasValue)
                {
                    startCoori = i;
                    endCoori = i;
                }
            }
            blocks.Insert(i, _block);
        }

        public void Insert(Path _path, int i)
        {
            if (startCoori.HasValue && _path.startCoori.HasValue)
            {
                if (i < endCoori && i > startCoori)
                {
                    endCoori += _path.blocks.Count;
                }
                if (i <= startCoori)
                {
                    startCoori = _path.startCoori;
                    endCoori += (_path.blocks.Count - 1);
                }
                if (i == endCoori)
                {
                    endCoori = this.blocks.Count + _path.endCoori;
                }
            }
            if (!startCoori.HasValue && _path.startCoori.HasValue)
            {
                this.startCoori = i + _path.startCoori;
                this.endCoori = i + _path.endCoori;
            }
            if (this.startCoori.HasValue && !_path.startCoori.HasValue)
            {
                if (i < this.endCoori)
                {
                    endCoori += _path.blocks.Count;
                }
                if (i < this.startCoori)
                {
                    startCoori += _path.blocks.Count;
                }
            }

            blocks.InsertRange(i, _path.blocks);
        }

        public static Interval FeedRange(List<Path> _pathList)
        {
            Interval fRange = new Interval();
            for (int i = 0; i < _pathList.Count; i++)
            {
                Interval iv = _pathList[i].FeedRange();
                if (i == 0)
                {
                    fRange = iv;
                }
                else
                {
                    fRange = Interval.FromUnion(iv, fRange);
                }
            }
            return fRange;
        }

        public Interval FeedRange()
        {
            Interval fRange = new Interval(0, 0);
            if (this.startCoori.HasValue && this.blocks.Count > 0)
            {
                double low = (double)this.blocks[(int)this.startCoori].F;
                double high = (double)this.blocks[(int)this.startCoori].F;
                for (int i = 0; i < this.Length; i++)
                {
                    if (this.blocks[i].F.HasValue && this.blocks[i].F > high)
                    {
                        high = (double)this.blocks[i].F;
                    }
                    if (this.blocks[i].F.HasValue && this.blocks[i].F < low)
                    {
                        low = (double)this.blocks[i].F;
                    }
                }

                fRange = new Interval(low, high);
            }
            return fRange;
        }

        public static Interval ESRange(List<Path> _pathList)
        {
            Interval esRange = new Interval();
            for (int i = 0; i < _pathList.Count; i++)
            {
                Interval iv = _pathList[i].ESRange();
                if (i == 0)
                {
                    esRange = iv;
                }
                else
                {
                    esRange = Interval.FromUnion(iv, esRange);
                }
            }
            return esRange;
        }

        public Interval ESRange()
        {
            Interval esRange = new Interval(0, 0);
            if (this.startCoori.HasValue)
            {
                double low = (double)this.blocks[(int)this.startCoori].ER;
                double high = (double)this.blocks[(int)this.startCoori].ER;
                for (int i = 0; i < this.Length; i++)
                {
                    if (this.blocks[i].ER.HasValue && this.blocks[i].ER > high)
                    {
                        high = (double)this.blocks[i].ER;
                    }
                    if (this.blocks[i].ER.HasValue && this.blocks[i].ER < low)
                    {
                        low = (double)this.blocks[i].ER;
                    }
                }

                esRange = new Interval(low, high);
            }
            return esRange;
        }

        /// <summary>
        /// Join two paths together.
        /// </summary>
        /// <param name="_other">Other path to join</param>
        /// <param name="_tolerance">start/end point tolerance. Set to double.Max to ignore start/end point proximity, and add all blocks in list order</param>
        /// <param name="_preserveDirection">if true, path that meet but in wrong direction will not be joined</param>
        public bool Join(Path _other, double _tolerance, bool _preserveDirection)
        {
            bool success = false;

            if (this.startCoori != null && _other.startCoori != null)
            {
                Point3d nowStart = this.StartCoor;
                Point3d nowEnd = this.EndCoor;
                Point3d nextStart = _other.StartCoor;
                Point3d nextEnd = _other.EndCoor;

                if (nowStart.DistanceTo(nextEnd) < _tolerance) //add path in front
                {
                    this.blocks.RemoveAt(0);
                    this.Insert(_other, 0);
                    success = true;
                }
                if (nowEnd.DistanceTo(nextStart) < _tolerance) //add path behind
                {
                    this.blocks.RemoveAt(this.endCoori.Value);
                    this.Add(_other);
                    success = true;
                }
                if (nowStart.DistanceTo(nextStart) < _tolerance && !_preserveDirection) //flip and add path in front
                {
                    _other.Flip();
                    this.blocks.RemoveAt(0);
                    this.Insert(_other, 0);
                    success = true;
                }

                if (nowEnd.DistanceTo(nextEnd) < _tolerance && !_preserveDirection) //flip and add path behind
                {
                    _other.Flip();
                    this.blocks.RemoveAt(this.endCoori.Value);
                    this.Add(_other);
                    success = true;
                }
            }
            return success;
        }

        /// <summary>
        /// Join multiple paths together. First path's configuration is used.
        /// </summary>
        public static List<Path> Join(List<Path> _paths, double _tolerance, bool _preserveDirection)
        {
            Debug.WriteLine("JoinPath::join begins");
            List<Path> pathsOut = new List<Path>();
            List<Path> pathsIn = new List<Path>(_paths);
            {
                int x = pathsIn.Count;
                int j = 0;
                int d = 0;
                bool terminate = false;
                pathsOut.Add(new Path(pathsIn[0]));
                pathsIn.RemoveAt(0);
                do
                {
                    x = pathsIn.Count;
                    Debug.WriteLine("run do loop");
                    for (int i = 0; i < x; i++)
                    {
                        bool joinSuccess = pathsOut[j].Join(pathsIn[i], _tolerance, _preserveDirection);
                        if (joinSuccess)
                        {
                            pathsIn.RemoveAt(i);
                            Debug.WriteLine("join once");
                            break;
                        }
                        if (!joinSuccess && i == x - 1)
                        {
                            pathsOut.Add(new Path(pathsIn[0]));
                            j++;
                            Debug.WriteLine("no more adjacent curve");
                            if (x == 1)
                            {
                                d = 10001;
                                terminate = false;
                                Debug.WriteLine("terminate join");
                            }
                            pathsIn.RemoveAt(0);
                        }
                    }
                    d++;
                } while (x > 0 && pathsIn.Count > 0 && !terminate && d < 10000);

                if (d >= 10000 && pathsIn.Count > 0)
                {
                    // The 10000-iteration failsafe tripped before the input list
                    // was empty. Result is partial; flag rather than silently
                    // truncate. Typical cause: paths with no shared endpoints
                    // and _tolerance too tight for the geometry.
                    Debug.WriteLine($"Path.Join: failsafe tripped with {pathsIn.Count} paths unjoined.");
                }
            }
            Debug.WriteLine("finished joining\n....");
            return pathsOut;
        }

        public Polyline ToPolyline()
        {
            List<Point3d> pts = new List<Point3d>();

            for (int i = 0; i < this.blocks.Count; i++)
            {
                if (this.blocks[i].coordinate.HasValue)
                {
                    pts.Add(this.blocks[i].coordinate.Value);
                }
            }

            return new Polyline(pts);
        }
    }
}
