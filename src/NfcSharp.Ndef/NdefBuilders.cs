namespace NfcSharp.Ndef;

/// <summary>
/// Fluent builder for immutable <see cref="NdefMessage"/> instances.
/// </summary>
/// <remarks>
/// <para>
/// The builder is a short-lived mutable accumulator; the message it produces is
/// immutable. Every <c>Add…</c> call returns the same builder so calls chain, and
/// <see cref="Build"/> hands out a snapshot that is unaffected by later changes to the
/// builder.
/// </para>
/// <para>
/// Validation happens in the <see cref="NdefRecord"/> constructor, which the
/// <c>Add…</c> methods invoke immediately, so an invalid record is rejected at the step
/// where it is introduced rather than at <see cref="Build"/>.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// NdefMessage message = new NdefMessageBuilder()
///     .AddText("Xin chào", "vi")
///     .AddUri("https://example.com/nfc")
///     .Build();
/// </code>
/// </example>
public sealed class NdefMessageBuilder
{
    private readonly List<NdefRecord> _records = [];

    /// <summary>Number of records accumulated so far.</summary>
    public int Count => _records.Count;

    /// <summary>A snapshot of the records accumulated so far.</summary>
    public IReadOnlyList<NdefRecord> Records => [.. _records];

    /// <summary>Appends an existing record.</summary>
    public NdefMessageBuilder Add(NdefRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        _records.Add(record);
        return this;
    }

    /// <summary>Appends every record from <paramref name="records"/>.</summary>
    public NdefMessageBuilder AddRange(IEnumerable<NdefRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var snapshot = records.ToArray();
        foreach (var record in snapshot)
        {
            ArgumentNullException.ThrowIfNull(record, nameof(records));
        }

        _records.AddRange(snapshot);
        return this;
    }

    /// <summary>Appends an empty record (<c>D0 00 00</c>).</summary>
    public NdefMessageBuilder AddEmpty() => Add(NdefRecord.Empty());

    /// <summary>Appends a well-known text record.</summary>
    public NdefMessageBuilder AddText(string text, string language = "en", bool utf16 = false)
        => Add(NdefRecord.CreateText(text, language, utf16));

    /// <summary>Appends a well-known URI record.</summary>
    public NdefMessageBuilder AddUri(string uri) => Add(NdefRecord.CreateUri(uri));

    /// <summary>Appends a well-known URI record.</summary>
    public NdefMessageBuilder AddUri(Uri uri) => Add(NdefRecord.CreateUri(uri));

    /// <summary>Appends a media type record.</summary>
    public NdefMessageBuilder AddMime(string mediaType, ReadOnlySpan<byte> payload)
        => Add(NdefRecord.CreateMime(mediaType, payload));

    /// <summary>Appends a media type record carrying UTF-8 text.</summary>
    public NdefMessageBuilder AddMimeText(string text, string mediaType = "text/plain")
        => Add(NdefRecord.CreateMimeText(text, mediaType));

    /// <summary>Appends an external type record (<c>domain:type</c>).</summary>
    public NdefMessageBuilder AddExternal(string externalType, ReadOnlySpan<byte> payload)
        => Add(NdefRecord.CreateExternal(externalType, payload));

    /// <summary>Appends an absolute URI type record.</summary>
    public NdefMessageBuilder AddAbsoluteUri(string uri, ReadOnlySpan<byte> payload)
        => Add(NdefRecord.CreateAbsoluteUri(uri, payload));

    /// <summary>Appends a record whose type is not interpreted.</summary>
    public NdefMessageBuilder AddUnknown(ReadOnlySpan<byte> type, ReadOnlySpan<byte> payload)
        => Add(NdefRecord.CreateUnknown(type, payload));

    /// <summary>Creates the immutable message.</summary>
    /// <exception cref="ArgumentException">No records were added.</exception>
    public NdefMessage Build() => new(_records);
}

/// <summary>
/// Fluent builder for records whose type name format is decided at construction time.
/// </summary>
/// <remarks>
/// Prefer the <see cref="NdefRecord"/> factories for well-known, MIME, external or
/// unknown records; this builder exists for code that discovers the TNF, type, id and
/// payload incrementally, for example when bridging a platform record.
/// </remarks>
/// <example>
/// <code>
/// NdefRecord record = new NdefRecordBuilder()
///     .WithTnf(NdefTnf.ExternalType)
///     .WithType("com.example:product")
///     .WithId(new byte[] { 0x01 })
///     .WithPayload(payload)
///     .Build();
/// </code>
/// </example>
public sealed class NdefRecordBuilder
{
    private NdefTnf _tnf = NdefTnf.Empty;
    private byte[]? _type;
    private byte[]? _payload;
    private byte[]? _id;

    /// <summary>Sets the type name format.</summary>
    public NdefRecordBuilder WithTnf(NdefTnf tnf)
    {
        _tnf = tnf;
        return this;
    }

    /// <summary>Sets the raw type bytes.</summary>
    public NdefRecordBuilder WithType(ReadOnlySpan<byte> type)
    {
        _type = type.ToArray();
        return this;
    }

    /// <summary>Sets the type bytes from an ASCII string such as <c>T</c> or <c>text/plain</c>.</summary>
    public NdefRecordBuilder WithType(string asciiType)
    {
        ArgumentNullException.ThrowIfNull(asciiType);
        _type = NdefRecord.EncodeAscii(asciiType, nameof(asciiType));
        return this;
    }

    /// <summary>Sets the payload.</summary>
    public NdefRecordBuilder WithPayload(ReadOnlySpan<byte> payload)
    {
        _payload = payload.ToArray();
        return this;
    }

    /// <summary>Sets the record id.</summary>
    public NdefRecordBuilder WithId(ReadOnlySpan<byte> id)
    {
        _id = id.ToArray();
        return this;
    }

    /// <summary>Creates the immutable record, validating the TNF/type combination.</summary>
    /// <exception cref="ArgumentException">The combination is not encodable.</exception>
    public NdefRecord Build() => new(_tnf, _type, _payload, _id);
}
