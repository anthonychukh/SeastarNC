using System.Collections.Generic;

namespace Seastar
{
    /// <summary>
    /// Tools contains properties for milling and extruder, such as offset.
    /// </summary>
    public class Tool
    {
        public static List<string> ShapeList()
        {
            List<string> shp = new List<string>();
            //for (int i = 0; i < ToolShap)
            return shp;
        }
        //all tool properties
        public string ToolName = "";
        public ToolType ToolType;
        public string Descriptions = "";
        public double Diameter = 0;
        public double OffsetX = 0;
        public double OffsetY = 0;
        public double OffsetZ = 0;
        public double Max = double.MaxValue;
        public double Min = 0;
        public List<string> ToolChange = new List<string>();


        //mill properties
        public ToolShape Shape;
        public bool RightHand; //true for right hand tool, false for left hand tool
        public double Feed;
        public double SpindleSpeed;
        public double PlungeRate;
        public double RetractRate;


        public Tool()
        {

        }

        /// <summary>
        /// Extruder tool constructor only
        /// </summary>
        public Tool(string _toolName, ToolType _extruder, double _diameter, double _offsetX, double _offsetY, double _offsetZ)
        {

            ToolName = _toolName;
            ToolType = _extruder;
            Diameter = _diameter;
            OffsetX = _offsetX;
            OffsetY = _offsetY;
            OffsetZ = _offsetZ;
        }

        /// <summary>
        /// Mill tool constructor only
        /// </summary>
        public Tool(string _toolName, ToolType _mill, double _diameter, double _offsetX, double _offsetY, double _offsetZ, ToolShape _shape, double _feed, double _spindleSpeed, double _plungeRate, double _retractRate)
        {
            ToolName = _toolName;
            ToolType = _mill;
            Shape = _shape;
            Diameter = _diameter;
            OffsetX = _offsetX;
            OffsetY = _offsetY;
            OffsetZ = _offsetZ;
            Feed = _feed;
            SpindleSpeed = _spindleSpeed;
            PlungeRate = _plungeRate;
            RetractRate = _retractRate;
        }

        public override string ToString()
        {
            string msg = "";

            if (ToolName.Length > 0)
            {
                msg += "tool name : " + ToolName + "\n";
            }
            if (IsExtruder)
            {
                msg += "tool type : 3D printing extruder\n";
                if (Descriptions.Length > 0)
                {
                    msg += "tool descriptions : " + Descriptions + "\n";
                }
                msg += "tool noozle diameter : " + Diameter.ToString() + "mm\n";
                msg += "tool offset X : " + OffsetX.ToString() + "mm\n";
                msg += "tool offset Y : " + OffsetY.ToString() + "mm\n";
                msg += "tool offset Z : " + OffsetZ.ToString() + "mm\n";

            }
            if (IsMill)
            {
                msg += "tool type : milling bit\n";
                if (Descriptions.Length > 0)
                {
                    msg += "tool descriptions : " + Descriptions + "\n";
                }
                msg += "tool bit diameter : " + Diameter.ToString() + "mm\n";
                msg += "tool offset X : " + OffsetX.ToString() + "mm\n";
                msg += "tool offset Y : " + OffsetY.ToString() + "mm\n";
                msg += "tool offset Z : " + OffsetZ.ToString() + "mm\n";
                msg += "tool feed : " + Feed.ToString() + "mm/min\n";
                msg += "tool spindle speed : " + SpindleSpeed.ToString() + "rpm\n";
                msg += "tool plunge rate : " + PlungeRate.ToString() + "mm/min\n";
                msg += "tool retract rate : " + RetractRate.ToString() + "mm/min\n";
            }

            return msg;
        }

        public bool IsMill
        {
            get { return ToolType == ToolType.mill; }
        }
        public bool IsExtruder
        {
            get { return ToolType == ToolType.extruder; }
        }
    }
}
