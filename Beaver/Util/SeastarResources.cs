using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Resources;

namespace Seastar
{
    /// <summary>
    /// Legacy shim around the auto-generated Seastar.Properties.Resources used by
    /// a couple of internal callers. Kept for backward compatibility.
    /// </summary>
    public class Resources
    {
        private static ResourceManager resourceMan;

        [EditorBrowsable(EditorBrowsableState.Advanced)]
        public static ResourceManager ResourceManager
        {
            get
            {
                if (resourceMan == null)
                {
                    resourceMan = new ResourceManager("Seastar.Properties.Resources", typeof(Resources).Assembly);
                }
                return resourceMan;
            }
        }

        [EditorBrowsable(EditorBrowsableState.Advanced)]
        public static CultureInfo Culture { get; set; }

        public static Bitmap joker
        {
            get
            {
                object obj = ResourceManager.GetObject("joker2", Culture);
                return (Bitmap)obj;
            }
        }
    }
}
