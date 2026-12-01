namespace NfcSharp.Ndef;

/// <summary>
/// NDEF tag implementation on top of a raw Type 2 memory region.
/// </summary>
/// <remarks>
/// This type contains all the Type 2 logic (capability container + TLV) and performs
/// no I/O of its own, which makes it reusable by every raw tag family (NTAG21x,
/// MIFARE Ultralight, ST25TN, ...) and trivially testable.
/// </remarks>
public sealed class NdefTag : INdefTag
{
    private readonly INdefMemory _memory;
    private NdefTagInfo? _cachedInfo;

    public NdefTag(INdefMemory memory)
    {
        ArgumentNullException.ThrowIfNull(memory);
        if (memory.Size < NdefCapabilityContainer.Size)
        {
            throw new ArgumentException("NDEF memory region is smaller than a capability container.", nameof(memory));
        }

        _memory = memory;
    }

    /// <inheritdoc />
    public async Task<NdefTagInfo> GetInfoAsync(CancellationToken cancellationToken = default)
    {
        if (_cachedInfo is { } cached)
        {
            return cached;
        }

        var header = await _memory.ReadAsync(0, NdefCapabilityContainer.Size, cancellationToken)
            .ConfigureAwait(false);

        if (!NdefCapabilityContainer.TryParse(header, out var container))
        {
            throw new NfcProtocolException("The tag does not contain a valid NDEF capability container.");
        }

        var availableMemory = _memory.Size - NdefCapabilityContainer.Size;
        if (container.Capacity > availableMemory)
        {
            throw new NfcProtocolException(
                $"Capability container capacity ({container.Capacity} bytes) exceeds NDEF memory size ({availableMemory} bytes).");
        }

        var info = new NdefTagInfo(
            container.Capacity,
            container.IsWritable ? NdefTagStatus.ReadWrite : NdefTagStatus.ReadOnly);

        _cachedInfo = info;
        return info;
    }

    /// <inheritdoc />
    public async Task<NdefMessage?> ReadAsync(CancellationToken cancellationToken = default)
    {
        var info = await GetInfoAsync(cancellationToken).ConfigureAwait(false);
        var region = await _memory
            .ReadAsync(NdefCapabilityContainer.Size, info.MaxMessageLength, cancellationToken)
            .ConfigureAwait(false);

        return NdefTlvCodec.TryRead(region, out var message, out _) ? message : null;
    }

    /// <inheritdoc />
    public async Task WriteAsync(NdefMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var info = await GetInfoAsync(cancellationToken).ConfigureAwait(false);
        if (!info.IsWritable)
        {
            throw new NfcProtocolException("The NDEF container is locked read-only.");
        }

        var payload = NdefTlvCodec.Encode(message, info.MaxMessageLength);
        await _memory
            .WriteAsync(NdefCapabilityContainer.Size, payload, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task MakeReadOnlyAsync(CancellationToken cancellationToken = default)
    {
        await _memory.MakeReadOnlyAsync(cancellationToken).ConfigureAwait(false);
        if (_cachedInfo is { } cached)
        {
            _cachedInfo = cached with { Status = NdefTagStatus.ReadOnly };
        }
    }

    /// <summary>Re-reads the container state, for example after another writer touched the tag.</summary>
    public void InvalidateCache() => _cachedInfo = null;
}
