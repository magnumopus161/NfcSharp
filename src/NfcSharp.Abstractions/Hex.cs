namespace NfcSharp;

/// <summary>
/// Formatting and parsing helpers for the hexadecimal representation used by NFC stacks.
/// </summary>
public static class Hex
{
    private const string Digits = "0123456789ABCDEF";

    /// <summary>Encodes bytes as uppercase hexadecimal, optionally separated.</summary>
    public static string Encode(ReadOnlySpan<byte> bytes, string separator = "")
    {
        if (bytes.IsEmpty)
        {
            return string.Empty;
        }

        var separatorLength = separator.Length;
        var length = bytes.Length * 2 + (separatorLength * (bytes.Length - 1));
        return string.Create(length, (bytes.ToArray(), separator), static (span, state) =>
        {
            var (data, sep) = state;
            var position = 0;
            for (var i = 0; i < data.Length; i++)
            {
                if (i > 0 && sep.Length > 0)
                {
                    sep.AsSpan().CopyTo(span[position..]);
                    position += sep.Length;
                }

                span[position++] = Digits[data[i] >> 4];
                span[position++] = Digits[data[i] & 0x0F];
            }
        });
    }

    /// <summary>Parses a hexadecimal string, ignoring spaces, dashes and colons.</summary>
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
        try
        {
            bytes = hex is null ? [] : Decode(hex);
            return true;
        }
        catch (FormatException)
        {
            bytes = [];
            return false;
        }
    }
}
