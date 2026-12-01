using System.Text;

namespace NfcSharp.Ndef;

/// <summary>A single NDEF record: a type, an optional id and an opaque payload.</summary>
public sealed class NdefRecord : IEquatable<NdefRecord>
{
    /// <summary>Maximum type length accepted when encoding.</summary>
    public const int MaxTypeLength = 255;

    /// <summary>Maximum id length accepted when encoding.</summary>
    public const int MaxIdLength = 255;

    public NdefRecord(
        NdefTnf tnf,
        byte[]? type = null,
        byte[]? payload = null,
        byte[]? id = null)
    {
        type ??= [];
        payload ??= [];
        id ??= [];

        if (tnf is NdefTnf.Reserved or NdefTnf.Unchanged || (byte)tnf > (byte)NdefTnf.Unknown)
        {
            throw new ArgumentException($"TNF 0x{(byte)tnf:X2} ({tnf}) cannot be encoded on a standalone NDEF record.", nameof(tnf));
        }

        if (type.Length > MaxTypeLength)
        {
            throw new ArgumentException($"NDEF record types cannot exceed {MaxTypeLength} bytes.", nameof(type));
        }

        if (id.Length > MaxIdLength)
        {
            throw new ArgumentException($"NDEF record ids cannot exceed {MaxIdLength} bytes.", nameof(id));
        }

        if (tnf == NdefTnf.Empty && (type.Length > 0 || payload.Length > 0 || id.Length > 0))
        {
            throw new ArgumentException("An empty NDEF record cannot carry a type, id or payload.", nameof(tnf));
        }

        if (tnf is NdefTnf.WellKnown or NdefTnf.MediaType or NdefTnf.AbsoluteUri or NdefTnf.ExternalType
            && type.Length == 0)
        {
            throw new ArgumentException($"TNF {tnf} requires a non-empty type.", nameof(type));
        }

        Tnf = tnf;
        _type = [.. type];
        _payload = [.. payload];
        _id = [.. id];
    }

    public NdefTnf Tnf { get; }

    private readonly byte[] _type = [];
    private readonly byte[] _id = [];
    private readonly byte[] _payload = [];

    public ReadOnlyMemory<byte> Type => _type;
    public ReadOnlyMemory<byte> Id => _id;
    public ReadOnlyMemory<byte> Payload => _payload;

    public bool IsEmpty => Tnf == NdefTnf.Empty;

    /// <summary>Creates an empty record (<c>D0 00 00</c> style).</summary>
    public static NdefRecord Empty() => new(NdefTnf.Empty);

    /// <summary>Creates a well-known <see href="https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_Text_1.0.pdf">text</see> record.</summary>
    public static NdefRecord CreateText(string text, string language = "en", bool utf16 = false)
        => new TextRecord(text, language, utf16).ToNdefRecord();

    /// <summary>Creates a well-known <see href="https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_URI_1.0.pdf">URI</see> record.</summary>
    public static NdefRecord CreateUri(string uri) => new UriRecord(uri).ToNdefRecord();

    /// <summary>Creates a well-known <see href="https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_URI_1.0.pdf">URI</see> record.</summary>
    public static NdefRecord CreateUri(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return CreateUri(uri.AbsoluteUri);
    }

    /// <summary>Creates a media type record such as <c>application/json</c> (<see href="https://datatracker.ietf.org/doc/html/rfc2046">RFC 2046</see>).</summary>
    public static NdefRecord CreateMime(string mediaType, ReadOnlySpan<byte> payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);
        return new NdefRecord(NdefTnf.MediaType, EncodeAscii(mediaType, nameof(mediaType)), payload.ToArray());
    }

    /// <summary>Creates a media type record carrying UTF-8 text.</summary>
    public static NdefRecord CreateMimeText(string text, string mediaType = "text/plain")
    {
        ArgumentNullException.ThrowIfNull(text);
        return CreateMime(mediaType, Encoding.UTF8.GetBytes(text));
    }

    /// <summary>
    /// Creates an <see href="https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf">external type</see> record.
    /// The type must be <c>domain:type</c>, for example <c>com.example:product</c>.
    /// </summary>
    public static NdefRecord CreateExternal(string externalType, ReadOnlySpan<byte> payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalType);
        var colon = externalType.IndexOf(':');
        if (colon <= 0 || colon == externalType.Length - 1)
        {
            throw new ArgumentException(
                "External types must be of the form 'domain:type'.", nameof(externalType));
        }

        return new NdefRecord(NdefTnf.ExternalType, EncodeAscii(externalType, nameof(externalType)), payload.ToArray());
    }

    /// <summary>Creates an <see href="https://datatracker.ietf.org/doc/html/rfc3986">RFC 3986</see> absolute URI type record.</summary>
    public static NdefRecord CreateAbsoluteUri(string uri, ReadOnlySpan<byte> payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uri);
        return new NdefRecord(NdefTnf.AbsoluteUri, EncodeAscii(uri, nameof(uri)), payload.ToArray());
    }

    /// <summary>Creates an opaque record whose type is not interpreted.</summary>
    public static NdefRecord CreateUnknown(ReadOnlySpan<byte> type, ReadOnlySpan<byte> payload)
        => new(NdefTnf.Unknown, type.ToArray(), payload.ToArray());

    /// <summary>Returns true when this record is the given well-known type.</summary>
    public bool IsWellKnownType(string type)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (Tnf != NdefTnf.WellKnown || Type.Length != type.Length)
        {
            return false;
        }

        for (var i = 0; i < type.Length; i++)
        {
            if (type[i] > 0x7F || Type.Span[i] != (byte)type[i])
            {
                return false;
            }
        }

        return true;
    }

    internal static byte[] EncodeAscii(string value, string paramName)
    {
        if (!Ascii.IsValid(value))
        {
            throw new ArgumentException("NDEF type strings must contain ASCII characters only.", paramName);
        }

        return Encoding.ASCII.GetBytes(value);
    }

    public bool Equals(NdefRecord? other)
    {
        if (other is null)
        {
            return false;
        }

        return Tnf == other.Tnf
            && Type.Span.SequenceEqual(other.Type.Span)
            && Id.Span.SequenceEqual(other.Id.Span)
            && Payload.Span.SequenceEqual(other.Payload.Span);
    }

    public override bool Equals(object? obj) => obj is NdefRecord other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Tnf);
        hash.AddBytes(Type.Span);
        hash.AddBytes(Id.Span);
        hash.AddBytes(Payload.Span);
        return hash.ToHashCode();
    }

    public override string ToString()
    {
        var type = Tnf == NdefTnf.WellKnown
            ? Encoding.ASCII.GetString(Type.Span)
            : Hex.Encode(Type.Span);

        return $"{Tnf} [{type}] {Payload.Length} byte(s)";
    }

    public static bool operator ==(NdefRecord? left, NdefRecord? right) => Equals(left, right);

    public static bool operator !=(NdefRecord? left, NdefRecord? right) => !Equals(left, right);
}
