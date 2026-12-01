namespace NfcSharp.Tags.Ntag21x;

/// <summary>NTAG21x command codes.</summary>
public static class Ntag21xCommands
{
    /// <summary><c>READ</c>: reads four pages starting at the given page.</summary>
    public const byte Read = 0x30;

    /// <summary><c>FAST_READ</c>: reads a page range in one go.</summary>
    public const byte FastRead = 0x3A;

    /// <summary><c>WRITE</c>: writes exactly one page.</summary>
    public const byte Write = 0xA2;

    /// <summary><c>COMPATIBILITY_WRITE</c>: legacy 16 byte write.</summary>
    public const byte CompatibilityWrite = 0xA0;

    /// <summary><c>READ_CNT</c>: reads a 24 bit one-way counter.</summary>
    public const byte ReadCounter = 0x39;

    /// <summary><c>PWD_AUTH</c>: exchanges a 4 byte password for a 2 byte PACK.</summary>
    public const byte PasswordAuth = 0x1B;

    /// <summary><c>READ_SIG</c>: returns the 32 byte ECC originality signature.</summary>
    public const byte ReadSignature = 0x3C;

    /// <summary><c>GET_VERSION</c>: returns the 8 byte product version.</summary>
    public const byte GetVersion = 0x60;

    /// <summary>Positive acknowledgement byte returned by <c>WRITE</c>.</summary>
    public const byte Ack = 0x0A;
}

/// <summary>Parsed response to <c>GET_VERSION</c>.</summary>
public sealed class Ntag21xVersion
{
    /// <summary>NXP manufacturer id.</summary>
    public const byte NxpVendorId = 0x04;

    /// <summary>NTAG product type reported in byte 2 of <c>GET_VERSION</c>.</summary>
    public const byte NtagProductType = 0x04;

    private Ntag21xVersion(
        byte vendorId,
        byte productType,
        byte productSubtype,
        byte majorVersion,
        byte minorVersion,
        byte storageSize,
        byte protocol)
    {
        VendorId = vendorId;
        ProductType = productType;
        ProductSubtype = productSubtype;
        MajorVersion = majorVersion;
        MinorVersion = minorVersion;
        StorageSize = storageSize;
        Protocol = protocol;
    }

    public byte VendorId { get; }

    public byte ProductType { get; }

    public byte ProductSubtype { get; }

    public byte MajorVersion { get; }

    public byte MinorVersion { get; }

    public byte StorageSize { get; }

    public byte Protocol { get; }

    public bool IsNxp => VendorId == NxpVendorId;

    /// <summary>Version string such as <c>1.0</c>.</summary>
    public string VersionString => $"{MajorVersion}.{MinorVersion}";

    public Ntag21xVariant Variant => ProductType == NtagProductType
        ? StorageSize switch
        {
            0x0F => Ntag21xVariant.Ntag213,
            0x11 => Ntag21xVariant.Ntag215,
            0x13 => Ntag21xVariant.Ntag216,
            _ => Ntag21xVariant.Unknown,
        }
        : Ntag21xVariant.Unknown;

    /// <summary>Parses the eight byte <c>GET_VERSION</c> response.</summary>
    public static Ntag21xVersion Parse(ReadOnlySpan<byte> response)
    {
        if (response.Length < 8)
        {
            throw new NfcProtocolException($"GET_VERSION returned {response.Length} byte(s), expected 8.");
        }

        if (response[0] != 0x00)
        {
            throw new NfcProtocolException($"Unexpected GET_VERSION fixed byte 0x{response[0]:X2}.");
        }

        return new Ntag21xVersion(
            response[1],
            response[2],
            response[3],
            response[4],
            response[5],
            response[6],
            response[7]);
    }

    public override string ToString()
        => $"NTAG {Variant} v{VersionString} (vendor 0x{VendorId:X2}, storage 0x{StorageSize:X2})";
}

/// <summary>Result of a <c>PWD_AUTH</c> exchange.</summary>
public readonly record struct Ntag21xAuthenticationResult(bool Success, ushort Pack)
{
    public static Ntag21xAuthenticationResult Failed => new(false, 0);
}

/// <summary>Helpers for the 24 bit counters exposed by NTAG21x.</summary>
public static class Ntag21xCounter
{
    /// <summary>Parses the three little-endian bytes returned by <c>READ_CNT</c>.</summary>
    public static uint Parse(ReadOnlySpan<byte> response)
    {
        if (response.Length < 3)
        {
            throw new NfcProtocolException($"READ_CNT returned {response.Length} byte(s), expected at least 3.");
        }

        return (uint)(response[0] | (response[1] << 8) | (response[2] << 16));
    }

    /// <summary>Encodes a counter value for tests and tooling.</summary>
    public static byte[] Encode(uint value)
    {
        var buffer = new byte[3];
        buffer[0] = (byte)(value & 0xFF);
        buffer[1] = (byte)((value >> 8) & 0xFF);
        buffer[2] = (byte)((value >> 16) & 0xFF);
        return buffer;
    }
}
