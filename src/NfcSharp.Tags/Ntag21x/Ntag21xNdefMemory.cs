using NfcSharp.Ndef;

namespace NfcSharp.Tags.Ntag21x;

/// <summary>
/// Exposes the NTAG21x Type 2 region (capability container at page 3, data from
/// page 4) as an <see cref="INdefMemory"/> so that <see cref="NdefTag"/> can drive it.
/// </summary>
public sealed class Ntag21xNdefMemory : INdefMemory
{
    private const int CapabilityContainerByteOffset = Ntag21xProfile.CapabilityContainerPage * 4;

    private readonly Ntag21xTag _tag;

    public Ntag21xNdefMemory(Ntag21xTag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        _tag = tag;
    }

    public Ntag21xTag Tag => _tag;

    /// <summary>Four capability container bytes followed by the whole user memory.</summary>
    public int Size => NdefCapabilityContainer.Size + _tag.Profile.NdefCapacity;

    public async Task<byte[]> ReadAsync(int offset, int count, CancellationToken cancellationToken = default)
    {
        Guard(offset, count);
        return await _tag
            .ReadAbsoluteAsync(CapabilityContainerByteOffset + offset, count, cancellationToken)
            .ConfigureAwait(false);
    }

    public Task WriteAsync(int offset, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        Guard(offset, data.Length);
        return _tag.WriteAbsoluteAsync(CapabilityContainerByteOffset + offset, data, cancellationToken);
    }

    public Task MakeReadOnlyAsync(CancellationToken cancellationToken = default)
        => _tag.MakeReadOnlyAsync(cancellationToken);

    private void Guard(int offset, int count)
    {
        if (offset < 0 || count < 0 || offset > Size || count > Size - offset)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offset),
                offset,
                $"NDEF region access {offset}+{count} exceeds {Size} byte(s).");
        }
    }
}
