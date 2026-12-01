namespace NfcSharp;

/// <summary>Base type for all NFC failures surfaced by the library.</summary>
public class NfcException : Exception
{
    public NfcException()
    {
    }

    public NfcException(string message)
        : base(message)
    {
    }

    public NfcException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The device or the tag does not support the requested operation.</summary>
public sealed class NfcUnsupportedException : NfcException
{
    public NfcUnsupportedException(string message)
        : base(message)
    {
    }
}

/// <summary>NFC hardware exists but is switched off in system settings.</summary>
public sealed class NfcDisabledException : NfcException
{
    public NfcDisabledException(string message)
        : base(message)
    {
    }
}

/// <summary>No tag entered the field before <see cref="NfcScanOptions.Timeout"/> elapsed.</summary>
public sealed class NfcScanTimeoutException : NfcException
{
    public NfcScanTimeoutException(string message)
        : base(message)
    {
    }
}

/// <summary>The tag was removed or the RF field was lost mid exchange.</summary>
public sealed class NfcTagLostException : NfcException
{
    public NfcTagLostException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>A frame or NDEF structure violated its protocol rules.</summary>
public class NfcProtocolException : NfcException
{
    public NfcProtocolException(string message)
        : base(message)
    {
    }

    public NfcProtocolException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The tag answered successfully but the payload was not what the protocol expects.</summary>
public sealed class NfcUnexpectedResponseException : NfcProtocolException
{
    public NfcUnexpectedResponseException(string message, ReadOnlyMemory<byte> response)
        : base(message)
    {
        Response = response;
    }

    /// <summary>The raw response that triggered the failure.</summary>
    public ReadOnlyMemory<byte> Response { get; }
}
