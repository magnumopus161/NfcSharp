using CoreNFC;
using Foundation;

namespace NfcSharp.Platform.iOS;

/// <summary>Maps <see cref="NSError"/> values produced by CoreNFC onto library exceptions.</summary>
internal static class IosNfcErrors
{
    public static Exception Translate(NSError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        var code = (NFCReaderError)(long)error.Code;
        return code switch
        {
            NFCReaderError.ReaderTransceiveErrorTagConnectionLost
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
