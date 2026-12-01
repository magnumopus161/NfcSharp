using CoreNFC;
using Foundation;

namespace NfcSharp.Platform.iOS;

/// <summary>Maps <see cref="NSError"/> values produced by CoreNFC onto library exceptions.</summary>
internal static class IosNfcErrors
{
    private const string NfcErrorDomain = "NFCError";

    public static bool IsZeroLengthNdefError(NSError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return string.Equals(error.Domain, NfcErrorDomain, StringComparison.Ordinal)
            && (NFCReaderError)(long)error.Code == NFCReaderError.NdefReaderSessionErrorZeroLengthMessage;
    }

    public static Exception Translate(NSError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        if (!string.Equals(error.Domain, NfcErrorDomain, StringComparison.Ordinal))
        {
            return new NfcProtocolException(
                $"CoreNFC failed ({error.Domain}): {error.LocalizedDescription} ({(long)error.Code}).");
        }

        var code = (NFCReaderError)(long)error.Code;
        return code switch
        {
            NFCReaderError.ReaderTransceiveErrorTagConnectionLost
                or NFCReaderError.ReaderTransceiveErrorTagNotConnected
                or NFCReaderError.ReaderTransceiveErrorSessionInvalidated
                or NFCReaderError.ReaderSessionInvalidationErrorSessionTerminatedUnexpectedly
                => new NfcTagLostException(error.LocalizedDescription),

            NFCReaderError.ReaderSessionInvalidationErrorUserCanceled
                => new OperationCanceledException($"The NFC session was cancelled. {error.LocalizedDescription}"),

            NFCReaderError.ReaderSessionInvalidationErrorSessionTimeout
                => new NfcScanTimeoutException($"The NFC session timed out. {error.LocalizedDescription}"),

            NFCReaderError.RadioDisabled => new NfcDisabledException("NFC is disabled in the system settings."),
            NFCReaderError.UnsupportedFeature => new NfcUnsupportedException(error.LocalizedDescription),
            _ => new NfcProtocolException(
                $"CoreNFC failed: {error.LocalizedDescription} ({(long)error.Code})."),
        };
    }
}
