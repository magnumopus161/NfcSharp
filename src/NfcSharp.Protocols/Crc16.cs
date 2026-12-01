namespace NfcSharp.Protocols;

/// <summary>
/// CRC-16/X-25, the reflected CRC used by ISO/IEC 14443-3 (CRC_A), ISO/IEC 15693
/// and ISO/IEC 18092.
/// </summary>
/// <remarks>
/// Polynomial 0x1021 (reflected 0x8408), initial value 0xFFFF, final XOR 0xFFFF.
/// The trailer is transmitted least significant byte first, which is what
/// <see cref="Append"/> does.
/// </remarks>
public static class Crc16
{
    /// <summary>Check value for the ASCII string <c>123456789</c>.</summary>
    public const ushort CheckValue = 0x906E;

    /// <summary>Computes the CRC over <paramref name="data"/>.</summary>
    public static ushort Compute(ReadOnlySpan<byte> data, ushort initial = 0xFFFF)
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

        return (ushort)~crc;
    }

    /// <summary>Appends the CRC in transmission order (LSB first) to <paramref name="destination"/>.</summary>
    public static void Append(ReadOnlySpan<byte> data, Span<byte> destination)
    {
        if (destination.Length < data.Length + 2)
        {
            throw new ArgumentException("Destination must hold the data plus a two byte CRC.", nameof(destination));
        }

        data.CopyTo(destination);
        var crc = Compute(data);
        destination[data.Length] = (byte)(crc & 0xFF);
        destination[data.Length + 1] = (byte)(crc >> 8);
    }

    /// <summary>Returns a copy of <paramref name="data"/> with the CRC appended.</summary>
    public static byte[] WithCrc(ReadOnlySpan<byte> data)
    {
        var frame = new byte[data.Length + 2];
        Append(data, frame);
        return frame;
    }

    /// <summary>Validates the two trailing CRC bytes of a received frame.</summary>
    public static bool Validate(ReadOnlySpan<byte> frameWithCrc)
    {
        if (frameWithCrc.Length < 2)
        {
            return false;
        }

        var body = frameWithCrc[..^2];
        var crc = Compute(body);
        return frameWithCrc[^2] == (byte)(crc & 0xFF) && frameWithCrc[^1] == (byte)(crc >> 8);
    }

    /// <summary>Verifies and strips the CRC, returning the payload.</summary>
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
}
