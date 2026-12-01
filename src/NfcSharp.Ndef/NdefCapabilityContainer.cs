namespace NfcSharp.Ndef;

/// <summary>
/// The four byte capability container (CC) that turns plain tag memory into an
/// NDEF container, as defined for NFC Forum Type 2 tags.
/// </summary>
public readonly record struct NdefCapabilityContainer
{
    /// <summary>CC magic <c>0xE1</c> ("E" for NDEF).</summary>
    public const byte Magic = 0xE1;

    /// <summary>Size of the Type 2 capability container in bytes.</summary>
    public const int Size = 4;

    /// <summary>Mapping version, for example <c>0x10</c> for version 1.0.</summary>
    public byte Version { get; init; }

    /// <summary>Total bytes available for the NDEF TLV.</summary>
    public int Capacity { get; init; }

    /// <summary>False once the tag has been locked read-only.</summary>
    public bool IsWritable { get; init; }

    /// <summary>Creates a version 1.0 container for the given capacity.</summary>
    public static NdefCapabilityContainer Create(int capacity, bool writable = true)
    {
        if (capacity <= 0 || capacity % 8 != 0 || capacity / 8 > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity), capacity, "Type 2 capacity must be a positive multiple of 8 under 2048 bytes.");
        }

        return new NdefCapabilityContainer
        {
            Version = 0x10,
            Capacity = capacity,
            IsWritable = writable,
        };
    }

    /// <summary>Parses the first four bytes of a Type 2 memory image.</summary>
    public static bool TryParse(ReadOnlySpan<byte> memory, out NdefCapabilityContainer container)
    {
        if (memory.Length < Size || memory[0] != Magic)
        {
            container = default;
            return false;
        }

        var version = memory[1];
        var access = memory[3];
        container = new NdefCapabilityContainer
        {
            Version = version,
            Capacity = memory[2] * 8,
            // 0x00 = read/write, 0x0F = read-only. Anything else is vendor specific;
            // treat it as writable only when the low nibble is zero.
            IsWritable = (access & 0x0F) == 0x00,
        };

        return container.Capacity > 0;
    }

    /// <summary>Serializes the four CC bytes.</summary>
    public byte[] ToByteArray()
    {
        if (Capacity <= 0 || Capacity % 8 != 0 || Capacity / 8 > byte.MaxValue)
        {
            throw new InvalidOperationException($"Capacity {Capacity} cannot be represented in a Type 2 CC.");
        }

        var capacity = Capacity / 8;

        return
        [
            Magic,
            Version == 0 ? (byte)0x10 : Version,
            (byte)capacity,
            IsWritable ? (byte)0x00 : (byte)0x0F,
        ];
    }
}
