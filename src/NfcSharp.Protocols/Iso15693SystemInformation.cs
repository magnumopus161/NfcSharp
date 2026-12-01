namespace NfcSharp.Protocols;

/// <summary>
/// Parsed ISO/IEC 15693 <c>Get System Information</c> response.
/// </summary>
public sealed class Iso15693SystemInformation
{
    private const byte FlagDsfid = 0x01;
    private const byte FlagAfi = 0x02;
    private const byte FlagMemorySize = 0x04;
    private const byte FlagIcReference = 0x08;

    public NfcUid Uid { get; init; }

    public byte? Dsfid { get; init; }

    public byte? Afi { get; init; }

    /// <summary>Number of bytes per block, typically 4.</summary>
    public int? BlockSize { get; init; }

    /// <summary>Number of addressable blocks.</summary>
    public int? BlockCount { get; init; }

    public byte? IcReference { get; init; }

    /// <summary>Raw information flags byte from the response.</summary>
    public byte InformationFlags { get; init; }

    /// <summary>Total memory in bytes when the tag reported its memory layout.</summary>
    public int? MemorySize => BlockSize.HasValue && BlockCount.HasValue
        ? BlockSize.Value * BlockCount.Value
        : null;

    /// <summary>
    /// Parses a raw response frame (including CRC) returned for
    /// <see cref="Iso15693Commands.GetSystemInformation"/>.
    /// </summary>
    public static Iso15693SystemInformation Parse(ReadOnlySpan<byte> responseFrame)
    {
        if (!Crc16.TryStrip(responseFrame, out var payload))
        {
            throw new NfcProtocolException("ISO 15693 response has an invalid CRC.");
        }

        if (payload.Length < 10)
        {
            throw new NfcProtocolException($"ISO 15693 system information is too short ({payload.Length} bytes).");
        }

        Iso15693Frame.ReadResponseFlags(payload, out _);

        // payload[0] = response flags
        var infoFlags = payload[1];
        var offset = 2;

        if (payload.Length < offset + 8)
        {
            throw new NfcProtocolException("ISO 15693 system information is missing the UID.");
        }

        var uid = new NfcUid(payload.Slice(offset, 8));
        offset += 8;

        byte? dsfid = null;
        byte? afi = null;
        int? blockSize = null;
        int? blockCount = null;
        byte? icReference = null;

        if ((infoFlags & FlagDsfid) != 0)
        {
            dsfid = ReadByte(payload, ref offset, "DSFID");
        }

        if ((infoFlags & FlagAfi) != 0)
        {
            afi = ReadByte(payload, ref offset, "AFI");
        }

        if ((infoFlags & FlagMemorySize) != 0)
        {
            blockSize = ReadByte(payload, ref offset, "block size");
            blockCount = ReadByte(payload, ref offset, "block count") + 1;
        }

        if ((infoFlags & FlagIcReference) != 0)
        {
            icReference = ReadByte(payload, ref offset, "IC reference");
        }

        return new Iso15693SystemInformation
        {
            Uid = uid,
            Dsfid = dsfid,
            Afi = afi,
            BlockSize = blockSize,
            BlockCount = blockCount,
            IcReference = icReference,
            InformationFlags = infoFlags,
        };
    }

    private static byte ReadByte(ReadOnlySpan<byte> payload, ref int offset, string field)
    {
        if (offset >= payload.Length)
        {
            throw new NfcProtocolException($"ISO 15693 system information is missing the {field} field.");
        }

        return payload[offset++];
    }
}
