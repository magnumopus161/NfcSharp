namespace NfcSharp.Protocols;

/// <summary>
/// Reflected CRC-16 helpers for contactless framing: CRC-16/X-25 used by
/// ISO/IEC 15693 and ISO/IEC 14443-3B (<c>CRC_B</c>), plus ISO/IEC 14443-3A
/// (<c>CRC_A</c>).
/// </summary>
/// <remarks>
/// Both use polynomial 0x1021 (reflected 0x8408) transmitted least significant byte
/// first: CRC-16/X-25 uses initial value 0xFFFF with final XOR 0xFFFF, while
/// <c>CRC_A</c> uses initial value 0x6363 with no final XOR.
/// </remarks>
public static class Crc16
{
    /// <summary>CRC-16/X-25 check value for the ASCII string <c>123456789</c>.</summary>
    public const ushort CheckValue = 0x906E;

    /// <summary>ISO/IEC 14443-3A <c>CRC_A</c> check value for the ASCII string <c>123456789</c>.</summary>
    public const ushort CheckValueA = 0xBF05;

    /// <summary>Computes CRC-16/X-25 (ISO/IEC 15693, <c>CRC_B</c>) over <paramref name="data"/>.</summary>
    public static ushort Compute(ReadOnlySpan<byte> data, ushort initial = 0xFFFF)
        => (ushort)~ComputeCore(data, initial);

    /// <summary>Computes ISO/IEC 14443-3A <c>CRC_A</c> over <paramref name="data"/>.</summary>
    public static ushort ComputeA(ReadOnlySpan<byte> data) => ComputeCore(data, 0x6363);

    /// <summary>Appends CRC-16/X-25 in transmission order (LSB first) to <paramref name="destination"/>.</summary>
    public static void Append(ReadOnlySpan<byte> data, Span<byte> destination)
        => AppendCore(data, destination, Compute(data));

    /// <summary>Appends <c>CRC_A</c> in transmission order (LSB first) to <paramref name="destination"/>.</summary>
    public static void AppendA(ReadOnlySpan<byte> data, Span<byte> destination)
        => AppendCore(data, destination, ComputeA(data));

    /// <summary>Returns a copy of <paramref name="data"/> with CRC-16/X-25 appended.</summary>
    public static byte[] WithCrc(ReadOnlySpan<byte> data)
    {
        var frame = new byte[data.Length + 2];
        Append(data, frame);
        return frame;
    }

    /// <summary>Returns a copy of <paramref name="data"/> with <c>CRC_A</c> appended.</summary>
    public static byte[] WithCrcA(ReadOnlySpan<byte> data)
    {
        var frame = new byte[data.Length + 2];
        AppendA(data, frame);
        return frame;
    }

    /// <summary>Validates the two trailing CRC-16/X-25 bytes of a received frame.</summary>
    public static bool Validate(ReadOnlySpan<byte> frameWithCrc)
        => frameWithCrc.Length >= 2 && MatchesTrailer(frameWithCrc, Compute(frameWithCrc[..^2]));

    /// <summary>Validates the two trailing <c>CRC_A</c> bytes of a received frame.</summary>
    public static bool ValidateA(ReadOnlySpan<byte> frameWithCrc)
        => frameWithCrc.Length >= 2 && MatchesTrailer(frameWithCrc, ComputeA(frameWithCrc[..^2]));

    /// <summary>Verifies and strips CRC-16/X-25, returning the payload.</summary>
    public static bool TryStrip(ReadOnlySpan<byte> frameWithCrc, out ReadOnlySpan<byte> payload)
    {
        if (!Validate(frameWithCrc))
        {
            payload = default;
            return false;
        }

        payload = frameWithCrc[..^2];
        return true;
    }

    /// <summary>Verifies and strips <c>CRC_A</c>, returning the payload.</summary>
    public static bool TryStripA(ReadOnlySpan<byte> frameWithCrc, out ReadOnlySpan<byte> payload)
    {
        if (!ValidateA(frameWithCrc))
        {
            payload = default;
            return false;
        }

        payload = frameWithCrc[..^2];
        return true;
    }

    private static ushort ComputeCore(ReadOnlySpan<byte> data, ushort initial)
    {
        var crc = initial;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (ushort)((crc >> 1) ^ 0x8408) : (ushort)(crc >> 1);
            }
        }

        return crc;
    }

    private static void AppendCore(ReadOnlySpan<byte> data, Span<byte> destination, ushort crc)
    {
        if (destination.Length < data.Length + 2)
        {
            throw new ArgumentException("Destination must hold the data plus a two byte CRC.", nameof(destination));
        }

        data.CopyTo(destination);
        destination[data.Length] = (byte)(crc & 0xFF);
        destination[data.Length + 1] = (byte)(crc >> 8);
    }

    private static bool MatchesTrailer(ReadOnlySpan<byte> frameWithCrc, ushort crc)
        => frameWithCrc[^2] == (byte)(crc & 0xFF) && frameWithCrc[^1] == (byte)(crc >> 8);
}
