namespace NfcSharp.Protocols;

/// <summary>
/// ISO/IEC 15693 request flags (first byte of every request frame).
/// </summary>
/// <remarks>
/// Bit 1 selects the 26 kbit/s data rate, bit 5 is the address flag (and the
/// single-slot flag in an inventory request) and bit 6 is the option flag. See
/// ISO/IEC 15693-3, "Request flags".
/// </remarks>
[Flags]
public enum Iso15693RequestFlags : byte
{
    None = 0,

    /// <summary>Use two subcarriers (FSK) instead of one (ASK).</summary>
    TwoSubcarriers = 0x01,

    /// <summary>Use the high data rate (26 kbit/s).</summary>
    HighDataRate = 0x02,

    /// <summary>Inventory request.</summary>
    Inventory = 0x04,

    ProtocolExtension = 0x08,

    /// <summary>Select mode: only the selected tag responds.</summary>
    Select = 0x10,

    /// <summary>Address mode: the request carries an 8 byte UID.</summary>
    Addressed = 0x20,

    /// <summary>Inventory with a single slot; clear this bit to request sixteen.</summary>
    InventorySingleSlot = 0x20,

    /// <summary>Option flag; the response includes the command specific optional field.</summary>
    Option = 0x40,
}

/// <summary>ISO/IEC 15693 response flags (first byte of every response frame).</summary>
[Flags]
public enum Iso15693ResponseFlags : byte
{
    None = 0,

    /// <summary>The command failed; the next byte holds the error code.</summary>
    Error = 0x01,

    /// <summary>Protocol extension is present.</summary>
    Extension = 0x08,
}

/// <summary>ISO/IEC 15693 command codes.</summary>
public static class Iso15693Commands
{
    public const byte Inventory = 0x01;
    public const byte StayQuiet = 0x02;
    public const byte ReadSingleBlock = 0x20;
    public const byte WriteSingleBlock = 0x21;
    public const byte LockBlock = 0x22;
    public const byte ReadMultipleBlocks = 0x23;
    public const byte WriteMultipleBlocks = 0x24;
    public const byte Select = 0x25;
    public const byte ResetToReady = 0x26;
    public const byte WriteAfi = 0x27;
    public const byte LockAfi = 0x28;
    public const byte WriteDsfid = 0x29;
    public const byte LockDsfid = 0x2A;
    public const byte GetSystemInformation = 0x2B;
    public const byte GetMultipleBlockSecurityStatus = 0x2C;
}

/// <summary>Builds and validates ISO/IEC 15693 frames, CRC included.</summary>
public static class Iso15693Frame
{
    /// <summary>
    /// Builds a request frame. ISO 15693 always requires the caller to supply the CRC,
    /// which is why there is no flag to omit it.
    /// </summary>
    public static byte[] Build(
        Iso15693RequestFlags flags,
        byte command,
        ReadOnlySpan<byte> parameters = default)
    {
        var frame = new byte[2 + parameters.Length];
        frame[0] = (byte)flags;
        frame[1] = command;
        parameters.CopyTo(frame.AsSpan(2));
        return Crc16.WithCrc(frame);
    }

    /// <summary>Builds an addressed request carrying the 8 byte UID.</summary>
    public static byte[] BuildAddressed(
        Iso15693RequestFlags flags,
        byte command,
        ReadOnlySpan<byte> uid,
        ReadOnlySpan<byte> parameters = default)
    {
        if (uid.Length != 8)
        {
            throw new ArgumentException("ISO 15693 UIDs are exactly eight bytes.", nameof(uid));
        }

        var payload = new byte[8 + parameters.Length];
        uid.CopyTo(payload);
        parameters.CopyTo(payload.AsSpan(8));

        return Build(flags | Iso15693RequestFlags.Addressed, command, payload);
    }

    /// <summary>Validates the CRC of a response frame.</summary>
    public static bool TryValidateResponse(ReadOnlySpan<byte> response, out ReadOnlySpan<byte> payload)
        => Crc16.TryStrip(response, out payload);

    /// <summary>Reads the response flags, throwing on error responses.</summary>
    public static Iso15693ResponseFlags ReadResponseFlags(ReadOnlySpan<byte> payload, out byte errorCode)
    {
        if (payload.IsEmpty)
        {
            throw new NfcProtocolException("ISO 15693 response is empty.");
        }

        var flags = (Iso15693ResponseFlags)payload[0];
        errorCode = 0;

        if (flags.HasFlag(Iso15693ResponseFlags.Error))
        {
            if (payload.Length < 2)
            {
                throw new NfcProtocolException("ISO 15693 error response without an error code.");
            }

            errorCode = payload[1];
            throw new NfcProtocolException($"ISO 15693 command failed with error 0x{errorCode:X2}.");
        }

        return flags;
    }
}

/// <summary>CRC8 helper (non-reflected <c>0x1D</c>). Note: ISO/IEC 15693-3 addressed requests do not append CRC8 to the UID.</summary>
public static class Iso15693Crc
{
    /// <summary>CRC8 with polynomial <c>x^8 + x^4 + x^3 + x^2 + 1</c> (non-reflected 0x1D), initial 0xFF, final complement.</summary>
    public static byte Crc8(ReadOnlySpan<byte> data)
    {
        var crc = (byte)0xFF;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x80) != 0 ? (byte)((crc << 1) ^ 0x1D) : (byte)(crc << 1);
            }
        }

        return (byte)~crc;
    }
}
