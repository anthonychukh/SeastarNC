using System;
using System.Collections.Generic;

namespace Seastar
{
    public class Command
    {
        /// <summary>Supported G format. 0 denotes available input, p/s for optional PS, P/S for required.</summary>
        public enum GList
        {
            RapidPosition = 0,
            LinearPosition = 1,
            CircularInterpolationCW = 2,
            CircularInterpolationCCW = 3,
            Dwell = 4,
            HPCC = 5,
            ExactStop = 9,
            XYPlane = 17,
            ZXPlane = 18,
            YZPlane = 19,
            Empirical = 20,
            Metric = 21,
            Home = 28,
            SecondaryHome = 30,
            PositionRegister = 92
        }

        /// <summary>Supported M format. 0 denotes available input, p/s for optional PS, P/S for required.</summary>
        public enum MList
        {
            Dwell0P = -4,
            Unconditional_Stop = 0,
            Sleep = 1,
            Program_End = 2,
            Spindle_On_CW = 3,
            Spindle_On_CCW = 4,
            Spindle_Off = 5,
            Auto_Tool_Change = 6,
            Coolant_On_Mist = 7,
            Coolant_On_Flood = 8,
            Coolant_Off = 9,
            Vacuum_On = 10,
            Vacuum_Off = 11,
            Enable_all_stepper_motor = 17,
            Diable_all_stepper_motor = 18,
            List_SD_card0ps = 20,
            Initialize_SD_card0p = 21,
            Switch_IO_pin0PS = 22
        }

        public string StartingGcode =
            "G21 ; Use Millimeter\n" +
            "G28 ; Home\n";

        public string EndingGcode =
            "M104 S0 ; turn off all temperature\n" +
            "M140 S0 ; turn off bed\n" +
            "G28 ; Home all\n" +
            "M84 ; Disable all motor";

        /// <summary>
        /// Check if this M command supports or requires P input.
        /// 0 for not support, 1 for optional, 2 for required.
        /// </summary>
        public static int SupportP(int _MCommand)
        {
            string name = Enum.GetName(typeof(Command.MList), _MCommand);
            string[] nameSplit = name.Split('0');

            if (name.Contains("0") && nameSplit[1].Contains("p"))
            {
                return 1;
            }
            if (name.Contains("0") && nameSplit[1].Contains("P"))
            {
                return 2;
            }
            else
            {
                return 0;
            }
        }

        /// <summary>
        /// Check if this M command supports or requires S input.
        /// 0 for not support, 1 for optional, 2 for required.
        /// </summary>
        public static int SupportS(int _MCommand)
        {
            string name = Enum.GetName(typeof(Command.MList), _MCommand);
            string[] nameSplit = name.Split('0');

            if (name.Contains("0") && nameSplit[1].Contains("s"))
            {
                return 1;
            }
            if (name.Contains("0") && nameSplit[1].Contains("S"))
            {
                return 2;
            }
            else
            {
                return 0;
            }
        }

        public static List<string> GetNames(Type _type)
        {
            List<string> names = new List<string>();
            Array ar = Enum.GetNames(_type);
            for (int i = 0; i < ar.Length; i++)
            {
                string n = (string)ar.GetValue(i);
                if (n.Contains("0"))
                {
                    string[] sn = n.Split('0');
                    names.Add(sn[0]);
                }
                else
                {
                    names.Add(n);
                }
            }
            return names;
        }

        public static List<string> GetValues(Type _type)
        {
            List<string> values = new List<string>();
            foreach (int i in Enum.GetValues(_type))
            {
                values.Add(i.ToString());
            }
            return values;
        }
    }
}
