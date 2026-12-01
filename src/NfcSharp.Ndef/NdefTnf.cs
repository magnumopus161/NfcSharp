namespace NfcSharp.Ndef;

/// <summary>
/// NFC Forum "Type Name Format" nibble stored in the low three bits of the NDEF flags.
/// </summary>
public enum NdefTnf : byte
{
    /// <summary>No type and no payload; used for an empty record.</summary>
    Empty = 0x00,

    /// <summary>Type is an NFC Forum well-known type such as <c>T</c> or <c>U</c>.</summary>
    WellKnown = 0x01,

    /// <summary>Type is a media type as described by RFC 2046, for example <c>text/plain</c>.</summary>
    MediaType = 0x02,

    /// <summary>Type is an absolute URI as described by RFC 3986.</summary>
    AbsoluteUri = 0x03,

    /// <summary>Type is a URI relative to the NFC Forum external type namespace.</summary>
    ExternalType = 0x04,

    /// <summary>The payload type is unknown to the encoder; the reader keeps the bytes opaque.</summary>
    Unknown = 0x05,

    /// <summary>Continuation of a chunked record; only valid when the chunk flag is set.</summary>
    Unchanged = 0x06,

    /// <summary>Reserved by the specification.</summary>
    Reserved = 0x07,
}
