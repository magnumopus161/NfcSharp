namespace NfcSharp.Ndef;

/// <summary>TLV tag identifiers used inside a Type 2 / Type 4 NDEF container.</summary>
public static class NdefTlv
{
    public const byte Null = 0x00;
    public const byte LockControl = 0x01;
    public const byte MemoryControl = 0x02;
    public const byte Ndef = 0x03;
    public const byte Proprietary = 0xFD;
    public const byte Terminator = 0xFE;
}

/// <summary>Location of the NDEF TLV inside a tag memory image.</summary>
public readonly record struct NdefTlvInfo(
    int MessageOffset,
    int MessageLength,
    bool HasTerminator);

/// <summary>
/// Reads and writes the NDEF TLV wrapper that Type 2 tags store in plain memory.
/// </summary>
public static class NdefTlvCodec
{
    private const byte ExtendedLengthMarker = 0xFF;

    /// <summary>Maximum NDEF message length representable in a Type 2 TLV (0xFFFE; 0xFFFF is reserved).</summary>
    public const int MaxMessageLength = 0xFFFE;

    /// <summary>
    /// Scans a Type 2 memory image (starting at the first byte after the capability
    /// container) for an NDEF TLV and decodes its message.
    /// </summary>
    /// <returns>False when the image contains no NDEF TLV at all.</returns>
    /// <exception cref="NfcProtocolException">An NDEF TLV was found but its length or message is malformed.</exception>
    public static bool TryRead(
        ReadOnlySpan<byte> memory,
        out NdefMessage? message,
        out NdefTlvInfo info)
    {
        var offset = 0;
        while (offset < memory.Length)
        {
            var tag = memory[offset++];
            if (tag == NdefTlv.Null)
            {
                continue;
            }

            if (tag == NdefTlv.Terminator)
            {
                break;
            }

            if (!TryReadLength(memory, ref offset, out var length))
            {
                if (tag == NdefTlv.Ndef)
                {
                    throw new NfcProtocolException("Truncated NDEF TLV length.");
                }

                break;
            }

            if (length == 0xFFFF)
            {
                if (tag == NdefTlv.Ndef)
                {
                    throw new NfcProtocolException("NDEF TLV uses reserved length 0xFFFF.");
                }

                break;
            }

            if (length > memory.Length - offset)
            {
                if (tag == NdefTlv.Ndef)
                {
                    throw new NfcProtocolException(
                        $"NDEF TLV claims {length} byte(s) but only {memory.Length - offset} remain.");
                }

                break;
            }

            if (tag == NdefTlv.Ndef)
            {
                var payload = memory.Slice(offset, length);
                message = length == 0 ? null : NdefMessageCodec.Decode(payload);
                var terminatorOffset = offset + length;
                info = new NdefTlvInfo(
                    offset,
                    length,
                    terminatorOffset < memory.Length && memory[terminatorOffset] == NdefTlv.Terminator);
                return true;
            }

            offset += length;
        }

        message = null;
        info = default;
        return false;
    }

    /// <summary>
    /// Wraps a message in an NDEF TLV and pads the result with <c>0x00</c> up to
    /// <paramref name="capacity"/> bytes.
    /// </summary>
    /// <param name="message">The message, or <see langword="null"/> for an empty NDEF container.</param>
    /// <param name="capacity">Bytes available for the TLV value and terminator.</param>
    public static byte[] Encode(NdefMessage? message, int capacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Capacity must be positive.");
        }

        byte[] body = message is null ? [] : NdefMessageCodec.Encode(message);
        if (body.Length > MaxMessageLength)
        {
            throw new NfcProtocolException(
                $"NDEF message length {body.Length} exceeds maximum Type 2 TLV length ({MaxMessageLength}).");
        }

        var lengthFieldSize = body.Length <= 254 ? 1 : 3;
        var required = 1 + lengthFieldSize + body.Length;
        if (required > capacity)
        {
            throw new NfcProtocolException(
                $"NDEF message needs {required} bytes but only {capacity} are available.");
        }

        var buffer = new byte[capacity];
        var offset = 0;
        buffer[offset++] = NdefTlv.Ndef;

        if (body.Length <= 254)
        {
            buffer[offset++] = (byte)body.Length;
        }
        else
        {
            buffer[offset++] = ExtendedLengthMarker;
            buffer[offset++] = (byte)(body.Length >> 8);
            buffer[offset++] = (byte)(body.Length & 0xFF);
        }

        body.CopyTo(buffer, offset);
        offset += body.Length;

        if (offset < capacity)
        {
            buffer[offset++] = NdefTlv.Terminator;
        }

        // Remaining bytes stay zero, which is the NULL TLV padding value.
        return buffer;
    }

    private static bool TryReadLength(ReadOnlySpan<byte> memory, ref int offset, out int length)
    {
        if (offset >= memory.Length)
        {
            length = 0;
            return false;
        }

        if (memory[offset] == ExtendedLengthMarker)
        {
            if (offset + 2 >= memory.Length)
            {
                length = 0;
                return false;
            }

            length = (memory[offset + 1] << 8) | memory[offset + 2];
            offset += 3;
            return true;
        }

        length = memory[offset];
        offset += 1;
        return true;
    }
}
