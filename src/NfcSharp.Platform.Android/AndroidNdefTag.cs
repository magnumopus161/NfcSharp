using Android.Nfc;
using Android.Nfc.Tech;
using AndroidNfc = Android.Nfc.Tech.Ndef;
using AndroidNdefFormatable = Android.Nfc.Tech.NdefFormatable;
using AndroidNdefMessage = Android.Nfc.NdefMessage;
using NdefTagContract = NfcSharp.Ndef.INdefTag;
using NdefTagInfo = NfcSharp.Ndef.NdefTagInfo;
using NdefTagStatus = NfcSharp.Ndef.NdefTagStatus;
using NfcMessage = NfcSharp.Ndef.NdefMessage;

namespace NfcSharp.Platform.Android;

/// <summary>
/// NDEF capability over the Android <c>Ndef</c> / <c>NdefFormatable</c> technologies.
/// </summary>
public sealed class AndroidNdefTag : NdefTagContract, IDisposable
{
    private readonly Tag _tag;
    private AndroidNfc? _ndef;
    private AndroidNdefFormatable? _formatable;

    private AndroidNdefTag(Tag tag, AndroidNfc? ndef, AndroidNdefFormatable? formatable)
    {
        _tag = tag;
        _ndef = ndef;
        _formatable = formatable;
    }

    /// <summary>Creates a wrapper when the tag exposes NDEF or is NDEF formatable.</summary>
    public static AndroidNdefTag? TryCreate(Tag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);

        var ndef = AndroidNfc.Get(tag);
        if (ndef is not null)
        {
            return new AndroidNdefTag(tag, ndef, null);
        }

        var formatable = AndroidNdefFormatable.Get(tag);
        return formatable is not null ? new AndroidNdefTag(tag, null, formatable) : null;
    }

    public async Task<NdefTagInfo> GetInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_ndef is null)
        {
            return new NdefTagInfo(0, NdefTagStatus.Uninitialized);
        }

        try
        {
            return await Task.Run(() =>
            {
                Connect(_ndef);
                var status = _ndef.IsWritable ? NdefTagStatus.ReadWrite : NdefTagStatus.ReadOnly;
                return new NdefTagInfo(_ndef.MaxSize, status);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (NfcException)
        {
            throw;
        }
        catch (Java.IO.IOException exception)
        {
            throw new NfcTagLostException("Could not connect to the NDEF tag.", exception);
        }
    }

    public async Task<NfcMessage?> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_ndef is null)
        {
            return null;
        }

        try
        {
            var rawBytes = await Task.Run(() =>
            {
                Connect(_ndef);
                return _ndef.NdefMessage?.ToByteArray();
            }, cancellationToken).ConfigureAwait(false);

            return rawBytes is null ? null : NfcMessage.Parse(rawBytes);
        }
        catch (NfcException)
        {
            throw;
        }
        catch (Java.IO.IOException exception)
        {
            throw new NfcTagLostException("Could not read the NDEF tag.", exception);
        }
        catch (Exception exception) when (exception is global::Android.Nfc.FormatException or System.FormatException)
        {
            throw new NfcProtocolException("Android returned a malformed NDEF message.", exception);
        }
    }

    public async Task WriteAsync(NfcMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var encoded = message.ToByteArray();
            await Task.Run(() =>
            {
                using var androidMessage = new AndroidNdefMessage(encoded);

                if (_ndef is not null)
                {
                    Connect(_ndef);
                    _ndef.WriteNdefMessage(androidMessage);
                    return;
                }

                if (_formatable is not null)
                {
                    Connect(_formatable);
                    _formatable.Format(androidMessage);
                    AndroidTransceive.CloseSafely(_formatable);
                    _formatable = null;
                    _ndef = AndroidNfc.Get(_tag);
                    return;
                }

                throw new NfcUnsupportedException("The tag is not NDEF capable.");
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (NfcException)
        {
            throw;
        }
        catch (Java.IO.IOException exception)
        {
            throw new NfcTagLostException("The NDEF write failed because the tag left the field.", exception);
        }
        catch (global::Android.Nfc.FormatException exception)
        {
            throw new NfcProtocolException($"Android rejected the NDEF message: {exception.Message}", exception);
        }
    }

    public async Task MakeReadOnlyAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await Task.Run(() =>
            {
                if (_ndef is not null)
                {
                    Connect(_ndef);
                    if (!_ndef.MakeReadOnly())
                    {
                        throw new NfcProtocolException("Android could not lock the NDEF tag read-only.");
                    }

                    return;
                }

                if (_formatable is not null)
                {
                    Connect(_formatable);
                    using var emptyMessage = new AndroidNdefMessage(new byte[] { 0xD0, 0x00, 0x00 });
                    _formatable.FormatReadOnly(emptyMessage);
                    AndroidTransceive.CloseSafely(_formatable);
                    _formatable = null;
                    _ndef = AndroidNfc.Get(_tag);
                    return;
                }

                throw new NfcUnsupportedException("The tag is not NDEF capable.");
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (NfcException)
        {
            throw;
        }
        catch (Java.IO.IOException exception)
        {
            throw new NfcTagLostException("The lock failed because the tag left the field.", exception);
        }
        catch (global::Android.Nfc.FormatException exception)
        {
            throw new NfcProtocolException($"Android rejected the NDEF format: {exception.Message}", exception);
        }
    }

    public void Dispose()
    {
        AndroidTransceive.CloseSafely(_ndef);
        AndroidTransceive.CloseSafely(_formatable);
    }

    private static void Connect(ITagTechnology tech)
    {
        try
        {
            if (!tech.IsConnected)
            {
                tech.Connect();
            }
        }
        catch (Java.IO.IOException exception)
        {
            throw new NfcTagLostException("Could not connect to the NDEF tag.", exception);
        }
    }
}
