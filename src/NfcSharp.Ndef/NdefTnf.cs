namespace NfcSharp.Ndef;

/// <summary>
/// NFC Forum "Type Name Format" nibble stored in the low three bits of the NDEF flags.
/// </summary>
public enum NdefTnf : byte
{
    /// <summary>No type and no payload; used for an empty record.</summary>
    Empty = 0x00,

    /// <summary>Type is an NFC Forum well-known type such as <c>T</c> or <c>U</c> (see the <see href="https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_1.0.pdf">RTD 1.0</see>).</summary>
    WellKnown = 0x01,

    /// <summary>Type is a media type as described by <see href="https://datatracker.ietf.org/doc/html/rfc2046">RFC 2046</see>, for example <c>text/plain</c>.</summary>
    MediaType = 0x02,

    /// <summary>Type is an absolute URI as described by <see href="https://datatracker.ietf.org/doc/html/rfc3986">RFC 3986</see>.</summary>
    AbsoluteUri = 0x03,

    /// <summary>Type is a URI relative to the <see href="https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf">NFC Forum</see> external type namespace.</summary>
    ExternalType = 0x04,

    /// <summary>The payload type is unknown to the encoder; the reader keeps the bytes opaque.</summary>
    Unknown = 0x05,

    /// <summary>Continuation of a chunked record; only valid when the chunk flag is set.</summary>
    Unchanged = 0x06,

    /// <summary>Reserved by the specification.</summary>
    Reserved = 0x07,
}
