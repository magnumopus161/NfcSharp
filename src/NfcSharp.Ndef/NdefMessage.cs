namespace NfcSharp.Ndef;

/// <summary>An ordered list of <see cref="NdefRecord"/> values.</summary>
public sealed class NdefMessage : IEquatable<NdefMessage>
{
    private readonly NdefRecord[] _records;

    public NdefMessage(params NdefRecord[] records)
        : this((IEnumerable<NdefRecord>)records)
    {
    }

    public NdefMessage(IEnumerable<NdefRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        _records = [.. records];
        if (_records.Length == 0)
        {
            throw new ArgumentException("An NDEF message must contain at least one record.", nameof(records));
        }

        if (_records.Any(static r => r is null))
        {
            throw new ArgumentException("An NDEF message cannot contain null records.", nameof(records));
        }
    }

    public IReadOnlyList<NdefRecord> Records => _records;

    public int Count => _records.Length;

    /// <summary>Convenience factory for a single text record message.</summary>
    public static NdefMessage FromText(string text, string language = "en", bool utf16 = false)
        => new(NdefRecord.CreateText(text, language, utf16));

    /// <summary>Convenience factory for a single URI record message.</summary>
    public static NdefMessage FromUri(string uri) => new(NdefRecord.CreateUri(uri));

    /// <summary>Serializes the message to the NFC Forum binary representation.</summary>
    public byte[] ToByteArray() => NdefMessageCodec.Encode(this);

    /// <summary>Parses the NFC Forum binary representation.</summary>
    public static NdefMessage Parse(ReadOnlySpan<byte> data) => NdefMessageCodec.Decode(data);

    /// <summary>Tries to parse, returning false instead of throwing on malformed input.</summary>
    public static bool TryParse(ReadOnlySpan<byte> data, out NdefMessage? message)
    {
        try
        {
            message = NdefMessageCodec.Decode(data);
            return true;
        }
        catch (NfcException)
        {
            message = null;
            return false;
        }
    }

    public bool Equals(NdefMessage? other)
    {
        if (other is null || other._records.Length != _records.Length)
        {
            return false;
        }

        for (var i = 0; i < _records.Length; i++)
        {
            if (!_records[i].Equals(other._records[i]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is NdefMessage other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var record in _records)
        {
            hash.Add(record);
        }

        return hash.ToHashCode();
    }

    public override string ToString() => $"{_records.Length} record NDEF message";
}
