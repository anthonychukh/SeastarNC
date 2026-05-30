using System.Collections.Generic;

namespace Seastar
{
    /// <summary>
    /// Source for machine configuration. SeastarNC has historically loaded
    /// Slic3r INI bundles; modern Marlin/Klipper users get config from
    /// firmware queries or vendor-specific JSON. Implementations adapt their
    /// chosen format into a populated <see cref="Machine"/>.
    /// </summary>
    public interface IMachineConfigSource
    {
        /// <summary>Build a Machine instance from the source.</summary>
        Machine LoadMachine();

        /// <summary>
        /// Raw key/value settings as parsed from the source, useful for the
        /// print-settings half of a slicer bundle (layer height, feedrate)
        /// that doesn't map onto the Machine model.
        /// </summary>
        IReadOnlyDictionary<string, string> RawSettings { get; }
    }
}
