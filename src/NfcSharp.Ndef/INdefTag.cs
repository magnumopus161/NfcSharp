namespace NfcSharp.Ndef;

/// <summary>
/// Byte oriented view of an NDEF Type 2 memory region.
/// </summary>
/// <remarks>
/// Offset <c>0</c> is the first byte of the capability container, so the NDEF TLV
/// data begins at offset <see cref="NdefCapabilityContainer.Size"/>. Implementations
/// are responsible for translating byte offsets into whatever page/block granularity
/// the tag uses.
/// </remarks>
public interface INdefMemory
{
    /// <summary>Total size of the region, including the four capability container bytes.</summary>
    int Size { get; }

    /// <summary>Reads <paramref name="count"/> bytes starting at <paramref name="offset"/>.</summary>
    Task<byte[]> ReadAsync(int offset, int count, CancellationToken cancellationToken = default);

    /// <summary>Writes <paramref name="data"/> at <paramref name="offset"/>.</summary>
    Task WriteAsync(int offset, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default);

    /// <summary>Permanently locks the container and returns it read-only.</summary>
    Task MakeReadOnlyAsync(CancellationToken cancellationToken = default);
}

/// <summary>State of an NDEF tag.</summary>
public enum NdefTagStatus
{
    /// <summary>The tag carries no NDEF container yet and must be formatted.</summary>
    Uninitialized = 0,

    /// <summary>The tag can be written.</summary>
    ReadWrite = 1,

    /// <summary>The tag has been permanently locked.</summary>
    ReadOnly = 2,
}

/// <summary>Snapshot of an NDEF tag's capacity and lock state.</summary>
public readonly record struct NdefTagInfo(int MaxMessageLength, NdefTagStatus Status)
{
    public bool IsWritable => Status == NdefTagStatus.ReadWrite;
}

/// <summary>
/// An NDEF capable tag, as exposed by the platform (Android <c>Ndef</c>, CoreNFC
/// <c>NFCNdefTag</c>) or by a raw tag implementation such as <c>Ntag21x</c>.
/// </summary>
public interface INdefTag
{
    /// <summary>Reads capacity and lock state from the tag.</summary>
    Task<NdefTagInfo> GetInfoAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads the NDEF message, or <see langword="null"/> when the container is empty.</summary>
    Task<NdefMessage?> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>Writes an NDEF message, replacing the current content.</summary>
    Task WriteAsync(NdefMessage message, CancellationToken cancellationToken = default);

    /// <summary>Permanently locks the tag.</summary>
    Task MakeReadOnlyAsync(CancellationToken cancellationToken = default);
}
