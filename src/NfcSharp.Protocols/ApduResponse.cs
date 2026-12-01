namespace NfcSharp.Protocols;

/// <summary>An ISO/IEC 7816-4 response APDU.</summary>
public readonly struct ApduResponse
{
    public ApduResponse(ReadOnlyMemory<byte> data, byte sw1, byte sw2)
    {
        Data = data.ToArray();
        Sw1 = sw1;
        Sw2 = sw2;
    }

    /// <summary>Response data without the two status bytes.</summary>
    public ReadOnlyMemory<byte> Data { get; }

    public byte Sw1 { get; }

    public byte Sw2 { get; }

    public ushort StatusWord => (ushort)((Sw1 << 8) | Sw2);

    /// <summary>True for <c>90 00</c>.</summary>
    public bool IsSuccess => Sw1 == 0x90 && Sw2 == 0x00;

    /// <summary>True for <c>61 xx</c>, meaning the card has more data available.</summary>
    public bool HasMoreData => Sw1 == 0x61;

    /// <summary>Number of bytes still available when <see cref="HasMoreData"/> is true.</summary>
    public byte RemainingBytes => HasMoreData ? Sw2 : (byte)0;

    /// <summary>True for warning statuses <c>62 xx</c> and <c>63 xx</c>.</summary>
    public bool IsWarning => Sw1 is 0x62 or 0x63;

    /// <summary>
    /// Parses a raw response. A response with fewer than two bytes is a protocol error.
    /// </summary>
    public static ApduResponse Parse(ReadOnlySpan<byte> response)
    {
        if (response.Length < 2)
        {
            throw new NfcProtocolException(
                $"ISO 7816 response must carry at least SW1/SW2, got {response.Length} byte(s).");
        }

        return new ApduResponse(
            response[..^2].ToArray(),
            response[^2],
            response[^1]);
    }

    /// <summary>Throws <see cref="NfcProtocolException"/> unless the card returned <c>90 00</c>.</summary>
    public void ThrowIfFailed(string? operation = null)
    {
        if (IsSuccess)
        {
            return;
        }

        var context = string.IsNullOrEmpty(operation) ? "APDU" : operation;
        throw new NfcProtocolException(
            $"{context} failed with status {StatusWord:X4} ({Iso7816Status.Describe(StatusWord)}).");
    }

    public override string ToString() => $"{StatusWord:X4} ({Data.Length} byte(s))";
}
