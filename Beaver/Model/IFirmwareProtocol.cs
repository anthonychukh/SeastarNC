namespace Seastar
{
    /// <summary>
    /// Wire protocol contract for a single host-side firmware variant.
    /// Lets <see cref="SerialComponentLibrary.Connect"/> stay firmware-
    /// agnostic — Marlin / Repetier behavior lives in MarlinRepetierProtocol;
    /// a future Klipper or RepRapFirmware variant slots in without touching
    /// Connect or ReadWrite.
    /// </summary>
    public interface IFirmwareProtocol
    {
        /// <summary>Init G-code sequence executed once after handshake.</summary>
        string InitSequence { get; }

        /// <summary>
        /// Format a payload line for the wire (prepend Nxxx, append checksum).
        /// </summary>
        string FormatLine(int n, string payload);

        /// <summary>
        /// Parse an "ok" acknowledgement. If the firmware returned a line
        /// number with the ack, fills <paramref name="n"/>; otherwise n=-1.
        /// </summary>
        bool TryParseAck(string line, out int n);

        /// <summary>Parse a resend request.</summary>
        bool TryParseResend(string line, out int n);

        /// <summary>True if the line indicates the printer is busy.</summary>
        bool IsBusy(string line);
    }
}
