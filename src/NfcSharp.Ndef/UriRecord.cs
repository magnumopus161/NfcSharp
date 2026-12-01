using System.Text;

namespace NfcSharp.Ndef;

/// <summary>
/// NFC Forum "URI" well-known record (<c>U</c>), including the identifier code
/// compression table from the
/// <see href="https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_URI_1.0.pdf">URI RTD</see>.
/// </summary>
public sealed class UriRecord
{
    /// <summary>The well-known type code for URI records.</summary>
    public const string TypeName = "U";

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Prefix table indexed by the identifier code stored in the first payload byte.
    /// Index 0 means "no compression".
    /// </summary>
    private static readonly string[] Prefixes =
    [
        string.Empty,
        "http://www.",
        "https://www.",
        "http://",
        "https://",
        "tel:",
        "mailto:",
        "ftp://anonymous:anonymous@",
        "ftp://ftp.",
        "ftps://",
        "sftp://",
        "smb://",
        "nfs://",
        "ftp://",
        "dav://",
        "news:",
        "telnet://",
        "imap:",
        "rtsp://",
        "urn:",
        "pop:",
        "sip:",
        "sips:",
        "tftp:",
        "btspp://",
        "btl2cap://",
        "btgoep://",
        "tcpobex://",
        "irdaobex://",
        "file://",
        "urn:epc:id:",
        "urn:epc:tag:",
        "urn:epc:pat:",
        "urn:epc:raw:",
        "urn:epc:",
        "urn:nfc:",
    ];

    public UriRecord(string uri)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uri);

        if (!System.Uri.TryCreate(uri, UriKind.Absolute, out _))
        {
            throw new ArgumentException($"'{uri}' is not an absolute URI.", nameof(uri));
        }

        Uri = uri;
    }

    public string Uri { get; }

    public NdefRecord ToNdefRecord()
    {
        byte code = 0;
        string prefix = string.Empty;

        for (byte i = 1; i < Prefixes.Length; i++)
        {
            string candidate = Prefixes[i];
            if (Uri.StartsWith(candidate, StringComparison.Ordinal) && candidate.Length > prefix.Length)
            {
                code = i;
                prefix = candidate;
            }
        }

        byte[] suffix = Encoding.UTF8.GetBytes(Uri[prefix.Length..]);
        byte[] payload = new byte[suffix.Length + 1];
        payload[0] = code;
        suffix.CopyTo(payload, 1);

        return new NdefRecord(NdefTnf.WellKnown, Encoding.ASCII.GetBytes(TypeName), payload);
    }

    /// <summary>Parses a record that must be a URI record.</summary>
    /// <exception cref="NfcProtocolException">The record is not a valid URI record.</exception>
    public static UriRecord Parse(NdefRecord record)
    {
        if (!TryParse(record, out var uri))
        {
            throw new NfcProtocolException("The record is not a valid NFC Forum URI record.");
        }

        return uri!;
    }

    /// <summary>Attempts to parse a URI record.</summary>
    public static bool TryParse(NdefRecord record, out UriRecord? uri)
    {
        ArgumentNullException.ThrowIfNull(record);
        uri = null;

        if (!record.IsWellKnownType(TypeName))
        {
            return false;
        }

        var payload = record.Payload.Span;
        if (payload.Length < 1)
        {
            return false;
        }

        byte code = payload[0];
        if (code >= Prefixes.Length)
        {
            return false;
        }

        string suffix;
        try
        {
            suffix = StrictUtf8.GetString(payload[1..]);
        }
        catch (DecoderFallbackException)
        {
            return false;
        }

        string value = Prefixes[code] + suffix;
        if (!System.Uri.TryCreate(value, UriKind.Absolute, out _))
        {
            return false;
        }

        uri = new UriRecord(value);
        return true;
    }
}
