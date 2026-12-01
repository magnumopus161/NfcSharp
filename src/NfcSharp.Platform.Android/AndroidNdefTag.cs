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
public sealed class AndroidNdefTag : NdefTagContract
{
    private readonly Tag _tag;
    private readonly AndroidNfc? _ndef;
    private readonly AndroidNdefFormatable? _formatable;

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

    public Task<NdefTagInfo> GetInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_ndef is null)
        {
            return Task.FromResult(new NdefTagInfo(0, NdefTagStatus.Uninitialized));
        }

        Connect(_ndef);
        var status = _ndef.IsWritable ? NdefTagStatus.ReadWrite : NdefTagStatus.ReadOnly;
        return Task.FromResult(new NdefTagInfo(_ndef.MaxSize, status));
    }

    public Task<NfcMessage?> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_ndef is null)
        {
            return Task.FromResult<NfcMessage?>(null);
        }

        Connect(_ndef);
        var raw = _ndef.NdefMessage;
        if (raw is null)
        {
            return Task.FromResult<NfcMessage?>(null);
        }

        try
        {
            return Task.FromResult<NfcMessage?>(NfcMessage.Parse(raw.ToByteArray()));
        }
        catch (Exception exception) when (exception is NfcException or System.FormatException)
        {
            throw new NfcProtocolException("Android returned a malformed NDEF message.", exception);
        }
    }

    public Task WriteAsync(NfcMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();

        var androidMessage = new AndroidNdefMessage(message.ToByteArray());

        try
        {
            if (_ndef is not null)
            {
                Connect(_ndef);
                _ndef.WriteNdefMessage(androidMessage);
                return Task.CompletedTask;
            }

            if (_formatable is not null)
            {
                Connect(_formatable);
                _formatable.Format(androidMessage);
                return Task.CompletedTask;
            }
        }
        catch (Java.IO.IOException exception)
        {
            throw new NfcTagLostException("The NDEF write failed because the tag left the field.", exception);
        }
        catch (global::Android.Nfc.FormatException exception)
        {
            throw new NfcProtocolException($"Android rejected the NDEF message: {exception.Message}", exception);
        }

        throw new NfcUnsupportedException("The tag is not NDEF capable.");
    }

    public Task MakeReadOnlyAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            if (_ndef is not null)
            {
                Connect(_ndef);
                _ndef.MakeReadOnly();
                return Task.CompletedTask;
            }

            if (_formatable is not null)
            {
                Connect(_formatable);
                _formatable.FormatReadOnly(new AndroidNdefMessage(new byte[] { 0xD0, 0x00, 0x00 }));
                return Task.CompletedTask;
            }
        }
        catch (Java.IO.IOException exception)
        {
            throw new NfcTagLostException("The lock failed because the tag left the field.", exception);
        }
        catch (global::Android.Nfc.FormatException exception)
        {
            throw new NfcProtocolException($"Android rejected the NDEF format: {exception.Message}", exception);
        }

        throw new NfcUnsupportedException("The tag is not NDEF capable.");
    }

    private static void Connect(ITagTechnology tech)
    {
        try
        {
            tech.Connect();
        }
        catch (Java.IO.IOException exception)
        {
            throw new NfcTagLostException("Could not connect to the NDEF tag.", exception);
        }
    }
}
