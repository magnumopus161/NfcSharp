namespace NfcSharp.Protocols;

/// <summary>A short ISO/IEC 7816-4 command APDU (up to 255 data bytes).</summary>
public sealed class ApduCommand
{
    public ApduCommand(
        byte cla,
        byte ins,
        byte p1,
        byte p2,
        ReadOnlyMemory<byte> data = default,
        int? expectedLength = null)
    {
        if (data.Length > byte.MaxValue)
        {
            throw new ArgumentException("Short APDUs carry at most 255 data bytes.", nameof(data));
        }

        if (expectedLength is <= 0 or > 256)
        {
            throw new ArgumentOutOfRangeException(
                nameof(expectedLength), expectedLength, "Le must be between 1 and 256 (256 encodes as 0x00), or null for no Le.");
        }

        Cla = cla;
        Ins = ins;
        P1 = p1;
        P2 = p2;
        Data = data.ToArray();
        ExpectedLength = expectedLength;
    }

    public byte Cla { get; }

    public byte Ins { get; }

    public byte P1 { get; }

    public byte P2 { get; }

    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>Expected response length (<c>Le</c>), or <see langword="null"/> for "no Le".</summary>
    public int? ExpectedLength { get; }

    /// <summary>Encodes the APDU for any of the four ISO 7816-4 command cases.</summary>
    public byte[] ToByteArray()
    {
        var hasData = Data.Length > 0;
        var hasLe = ExpectedLength.HasValue;
        var length = 4 + (hasData ? 1 + Data.Length : 0) + (hasLe ? 1 : 0);
        var buffer = new byte[length];

        buffer[0] = Cla;
        buffer[1] = Ins;
        buffer[2] = P1;
        buffer[3] = P2;

        var offset = 4;
        if (hasData)
        {
            buffer[offset++] = (byte)Data.Length;
            Data.Span.CopyTo(buffer.AsSpan(offset));
            offset += Data.Length;
        }

        if (hasLe)
        {
            var le = ExpectedLength!.Value;
            buffer[offset] = (byte)(le == 256 ? 0x00 : le);
        }

        return buffer;
    }

    public override string ToString()
        => $"APDU {Cla:X2} {Ins:X2} {P1:X2} {P2:X2} ({Data.Length} byte(s))";
}
