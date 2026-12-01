namespace NfcSharp;

/// <summary>
/// Describes how a platform transceiver treats the ISO/IEC 13239 CRC trailer.
/// </summary>
/// <remarks>
/// This is the single most important detail when writing cross-platform frame code:
/// Android <c>NfcA.transceive</c> and CoreNFC <c>SendMiFareCommand</c> append the CRC
/// themselves (<see cref="Transparent"/>), while Android <c>NfcV.transceive</c> and
/// CoreNFC <c>SendCustomCommand</c> expect the caller to append it (<see cref="None"/>).
/// Protocol code must not hardcode either behaviour.
/// </remarks>
public enum NfcCrcHandling
{
    /// <summary>The caller supplies the CRC as part of the frame; responses contain a CRC.</summary>
    None = 0,

    /// <summary>The NFC controller appends and strips the CRC; the caller never sees it.</summary>
    Transparent = 1,
}

/// <summary>
/// A raw bidirectional byte pipe to a tag (no NDEF semantics, no APDU semantics).
/// </summary>
/// <remarks>
/// Implementations are only available for tags that allow raw access. A tag opened
/// through a platform NDEF-only session (for example an iOS <c>NFCNDEFReaderSession</c>
/// or Android <c>Ndef</c> without <c>NfcA</c>) does not expose a transceiver.
/// </remarks>
public interface INfcTransceiver
{
    /// <summary>
    /// How the CRC trailer is handled for this transport. See <see cref="NfcCrcHandling"/>.
    /// </summary>
    NfcCrcHandling CrcHandling { get; }

    /// <summary>
    /// Sends a frame and returns the raw response.
    /// </summary>
    /// <param name="frame">
    /// The frame to send. When <see cref="CrcHandling"/> is <see cref="NfcCrcHandling.None"/>
    /// the caller must already have appended the CRC; when it is
    /// <see cref="NfcCrcHandling.Transparent"/> the frame must not contain a CRC.
    /// </param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <exception cref="NfcTagLostException">The tag left the field.</exception>
    /// <exception cref="NfcProtocolException">The platform rejected the frame.</exception>
    Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default);
}
