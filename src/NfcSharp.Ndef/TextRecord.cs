using System.Text;

namespace NfcSharp.Ndef;

/// <summary>
/// NFC Forum "Text" well-known record (<c>T</c>), defined by the
/// <see href="https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_Text_1.0.pdf">Text RTD</see>.
/// </summary>
public sealed class TextRecord
{
    /// <summary>The well-known type code for text records.</summary>
    public const string TypeName = "T";

    private const byte Utf16Flag = 0x80;
    private const byte ReservedFlag = 0x40;
    private const byte LanguageLengthMask = 0x3F;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UnicodeEncoding StrictUtf16Be = new(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true);
    private static readonly UnicodeEncoding StrictUtf16Le = new(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);

    public TextRecord(string text, string language = "en", bool utf16 = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(language);

        if (language.Length > LanguageLengthMask)
        {
            throw new ArgumentException("Language codes are limited to 63 ASCII characters.", nameof(language));
        }

        if (language.Any(static c => c > 0x7F))
        {
            throw new ArgumentException("Language codes must be ASCII (RFC 5646 tags).", nameof(language));
        }

        Text = text;
        Language = language;
        IsUtf16 = utf16;
    }

    public string Text { get; }

    /// <summary>A <see href="https://datatracker.ietf.org/doc/html/rfc5646">RFC 5646</see> language tag such as <c>en</c> or <c>vi</c>.</summary>
    public string Language { get; }

    public bool IsUtf16 { get; }

    public NdefRecord ToNdefRecord()
    {
        var encoding = IsUtf16 ? Encoding.BigEndianUnicode : Encoding.UTF8;
        byte[] languageBytes = Encoding.ASCII.GetBytes(Language);
        byte[] textBytes = encoding.GetBytes(Text);

        byte[] payload = new byte[1 + languageBytes.Length + textBytes.Length];
        payload[0] = (byte)((IsUtf16 ? Utf16Flag : 0) | (languageBytes.Length & LanguageLengthMask));
        languageBytes.CopyTo(payload, 1);
        textBytes.CopyTo(payload, 1 + languageBytes.Length);

        return new NdefRecord(NdefTnf.WellKnown, Encoding.ASCII.GetBytes(TypeName), payload);
    }

    /// <summary>Parses a record that must be a text record.</summary>
    /// <exception cref="NfcProtocolException">The record is not a valid text record.</exception>
    public static TextRecord Parse(NdefRecord record)
    {
        if (!TryParse(record, out var text))
        {
            throw new NfcProtocolException("The record is not a valid NFC Forum text record.");
        }

        return text!;
    }

    /// <summary>Attempts to parse a text record.</summary>
    public static bool TryParse(NdefRecord record, out TextRecord? text)
    {
        ArgumentNullException.ThrowIfNull(record);
        text = null;

        if (!record.IsWellKnownType(TypeName))
        {
            return false;
        }

        var payload = record.Payload.Span;
        if (payload.Length < 1)
        {
            return false;
        }

        byte status = payload[0];
        if ((status & ReservedFlag) != 0)
        {
            return false;
        }

        bool isUtf16 = (status & Utf16Flag) != 0;
        int languageLength = status & LanguageLengthMask;
        if (1 + languageLength > payload.Length)
        {
            return false;
        }

        var languageSlice = payload.Slice(1, languageLength);
        if (!Ascii.IsValid(languageSlice))
        {
            return false;
        }

        string language = Encoding.ASCII.GetString(languageSlice);
        var textBytes = payload[(1 + languageLength)..];
        Encoding encoding;
        if (isUtf16)
        {
            if ((textBytes.Length & 1) != 0)
            {
                return false;
            }

            if (textBytes.Length >= 2 && textBytes[0] == 0xFE && textBytes[1] == 0xFF)
            {
                textBytes = textBytes[2..];
                encoding = StrictUtf16Be;
            }
            else if (textBytes.Length >= 2 && textBytes[0] == 0xFF && textBytes[1] == 0xFE)
            {
                textBytes = textBytes[2..];
                encoding = StrictUtf16Le;
            }
            else
            {
                encoding = StrictUtf16Be;
            }
        }
        else
        {
            encoding = StrictUtf8;
        }

        try
        {
            string value = encoding.GetString(textBytes);
            text = new TextRecord(value, language, isUtf16);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}
