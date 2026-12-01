using CsCheck;
using NfcSharp.Ndef;

namespace NfcSharp.PropertyBased.Tests;

/// <summary>
/// Generators constrained to the values the library accepts by contract. Invalid input
/// is covered by the example based tests; these generators describe the valid space.
/// </summary>
internal static class Generators
{
    /// <summary>Zero to thirty two bytes.</summary>
    public static readonly Gen<byte[]> Bytes = Gen.Byte.Array[0, 32];

    /// <summary>One to sixteen bytes, the sizes used by CRC and APDU framing.</summary>
    public static readonly Gen<byte[]> NonEmptyBytes = Gen.Byte.Array[1, 16];

    /// <summary>
    /// BMP characters outside the UTF-16 surrogate range. A lone surrogate is replaced,
    /// not rejected, by <see cref="System.Text.Encoding.UTF8"/>, so a text round-trip
    /// property must not generate one.
    /// </summary>
    private static readonly Gen<char> SafeChar = Gen.OneOf(
        Gen.Int[0x20, 0x7E],
        Gen.Int[0xA0, 0xD7FF],
        Gen.Int[0xE000, 0xFFFD]).Select(value => (char)value);

    /// <summary>Arbitrary text without surrogates.</summary>
    public static readonly Gen<string> Text = Gen.String[SafeChar, 0, 16];

    private static readonly Gen<char> LowerAscii = Gen.Int['a', 'z'].Select(value => (char)value);

    /// <summary>RFC 5646 shaped language tags such as <c>en</c>, <c>vi</c> or <c>fil</c>.</summary>
    public static readonly Gen<string> LanguageTag = Gen.String[LowerAscii, 2, 3];

    private static readonly string[] UriBases =
    [
        "http://www.",
        "https://www.",
        "http://",
        "https://",
        "ftp://",
        "file://",
        "urn:nfc:",
        "mailto:",
        "tel:",
    ];

    /// <summary>Absolute URIs that hit several entries of the URI RTD prefix table.</summary>
    public static readonly Gen<string> AbsoluteUri =
        from index in Gen.Int[0, UriBases.Length - 1]
        from path in Gen.String[Gen.Char.AlphaNumeric, 1, 8]
        select UriBases[index] + "example.com/" + path;

    /// <summary>
    /// NDEF records that satisfy the constructor invariants. Every TNF except
    /// <c>Reserved</c> and <c>Unchanged</c> is generated; the former cannot be encoded
    /// and the latter is only valid inside a chunked record.
    /// </summary>
    public static readonly Gen<NdefRecord> Record =
        from kind in Gen.Int[0, 5]
        from type in Gen.Byte.Array[0, 8]
        from payload in Gen.Byte.Array[0, 24]
        from id in Gen.Byte.Array[0, 4]
        select RecordOf(kind, type, payload, id);

    /// <summary>Messages of one to three records.</summary>
    public static readonly Gen<NdefMessage> Message =
        Record.Array[1, 3].Select(records => new NdefMessage(records));

    /// <summary>One record whose payload needs the long record form.</summary>
    public static readonly Gen<NdefMessage> LargeMessage =
        Gen.Byte.Array[300, 400].Select(payload =>
            new NdefMessage(new NdefRecord(NdefTnf.Unknown, [(byte)'x'], payload)));

    /// <summary>Small records that fit an NTAG213 NDEF container.</summary>
    public static readonly Gen<NdefRecord> SmallRecord =
        from kind in Gen.Int[0, 5]
        from type in Gen.Byte.Array[1, 8]
        from payload in Gen.Byte.Array[0, 12]
        from id in Gen.Byte.Array[0, 2]
        select RecordOf(kind, type, payload, id);

    /// <summary>
    /// Maps a random TNF selector to a record. <c>Empty</c> ignores the other inputs
    /// because it may not carry a type, id or payload.
    /// </summary>
    public static NdefRecord RecordOf(int kind, byte[] type, byte[] payload, byte[] id) => kind switch
    {
        0 => NdefRecord.Empty(),
        1 => new NdefRecord(NdefTnf.WellKnown, NonEmpty(type), payload, id),
        2 => new NdefRecord(NdefTnf.MediaType, NonEmpty(type), payload, id),
        3 => new NdefRecord(NdefTnf.AbsoluteUri, NonEmpty(type), payload, id),
        4 => new NdefRecord(NdefTnf.ExternalType, NonEmpty(type), payload, id),
        _ => new NdefRecord(NdefTnf.Unknown, type, payload, id),
    };

    private static byte[] NonEmpty(byte[] type) => type.Length == 0 ? [(byte)'x'] : type;
}
