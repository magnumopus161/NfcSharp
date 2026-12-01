namespace NfcSharp;

/// <summary>
/// Formatting and parsing helpers for the hexadecimal representation used by NFC stacks.
/// </summary>
/// <remarks>
/// Both directions are culture-invariant and native AOT friendly: encoding delegates to
/// <see cref="Convert.ToHexString(ReadOnlySpan{byte})"/> and decoding is a hand-written
/// span walk. Neither path touches reflection.
/// </remarks>
public static class Hex
{
    /// <summary>Encodes bytes as uppercase hexadecimal.</summary>
    public static string Encode(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes);

    /// <summary>Parses a hexadecimal string, ignoring spaces, dashes, colons and underscores.</summary>
    public static byte[] Decode(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);

        var buffer = new byte[hex.Length / 2];
        var count = 0;
        var high = -1;

        foreach (var c in hex)
        {
            if (c is ' ' or '-' or ':' or '_')
            {
                continue;
            }

            var value = c switch
            {
                >= '0' and <= '9' => c - '0',
                >= 'a' and <= 'f' => c - 'a' + 10,
                >= 'A' and <= 'F' => c - 'A' + 10,
                _ => throw new FormatException($"'{c}' is not a valid hexadecimal character."),
            };

            if (high < 0)
            {
                high = value;
            }
            else
            {
                buffer[count++] = (byte)((high << 4) | value);
                high = -1;
            }
        }

        if (high >= 0)
        {
            throw new FormatException("The hexadecimal string has an odd number of digits.");
        }

        return buffer[..count];
    }

    /// <summary>Attempts to parse a hexadecimal string.</summary>
    public static bool TryDecode(string? hex, out byte[] bytes)
    {
        if (hex is null)
        {
            bytes = [];
            return false;
        }

        try
        {
            bytes = Decode(hex);
            return true;
        }
        catch (FormatException)
        {
            bytes = [];
            return false;
        }
    }
}
