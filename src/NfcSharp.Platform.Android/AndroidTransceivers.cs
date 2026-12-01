using Android.Nfc.Tech;

namespace NfcSharp.Platform.Android;

/// <summary>
/// NfcA transceiver. The Android NFC controller appends and validates CRC_A, so the
/// transport is <see cref="NfcCrcHandling.Transparent"/>.
/// </summary>
internal sealed class AndroidNfcATransceiver : INfcTransceiver
{
    private readonly NfcA _tech;

    public AndroidNfcATransceiver(NfcA tech)
    {
        _tech = tech;
        try
        {
            _tech.Connect();
        }
        catch (Java.IO.IOException)
        {
            throw new NfcTagLostException("Could not connect to the NfcA tag.");
        }
    }

    public NfcCrcHandling CrcHandling => NfcCrcHandling.Transparent;

    public Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(_tech.Transceive!, frame, cancellationToken);
}

/// <summary>ISO-DEP (ISO 14443-4) transceiver; carries APDUs, never CRCs.</summary>
internal sealed class AndroidIsoDepTransceiver : INfcTransceiver
{
    private readonly IsoDep _tech;

    public AndroidIsoDepTransceiver(IsoDep tech)
    {
        _tech = tech;
        try
        {
            _tech.Connect();
        }
        catch (Java.IO.IOException)
        {
            throw new NfcTagLostException("Could not connect to the ISO-DEP tag.");
        }
    }

    public NfcCrcHandling CrcHandling => NfcCrcHandling.Transparent;

    public Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(_tech.Transceive!, frame, cancellationToken);
}

/// <summary>
/// NfcV (ISO 15693) transceiver. Android expects the caller to append the CRC and
/// returns the CRC in the response, hence <see cref="NfcCrcHandling.None"/>.
/// </summary>
internal sealed class AndroidNfcVTransceiver : INfcTransceiver
{
    private readonly NfcV _tech;

    public AndroidNfcVTransceiver(NfcV tech)
    {
        _tech = tech;
        try
        {
            _tech.Connect();
        }
        catch (Java.IO.IOException)
        {
            throw new NfcTagLostException("Could not connect to the NfcV tag.");
        }
    }

    public NfcCrcHandling CrcHandling => NfcCrcHandling.None;

    public Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(_tech.Transceive!, frame, cancellationToken);
}

/// <summary>NfcB transceiver.</summary>
internal sealed class AndroidNfcBTransceiver : INfcTransceiver
{
    private readonly NfcB _tech;

    public AndroidNfcBTransceiver(NfcB tech)
    {
        _tech = tech;
        try
        {
            _tech.Connect();
        }
        catch (Java.IO.IOException)
        {
            throw new NfcTagLostException("Could not connect to the NfcB tag.");
        }
    }

    public NfcCrcHandling CrcHandling => NfcCrcHandling.Transparent;

    public Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(_tech.Transceive!, frame, cancellationToken);
}

/// <summary>NfcF (FeliCa) transceiver; frames carry their own length and CRC.</summary>
internal sealed class AndroidNfcFTransceiver : INfcTransceiver
{
    private readonly NfcF _tech;

    public AndroidNfcFTransceiver(NfcF tech)
    {
        _tech = tech;
        try
        {
            _tech.Connect();
        }
        catch (Java.IO.IOException)
        {
            throw new NfcTagLostException("Could not connect to the NfcF tag.");
        }
    }

    public NfcCrcHandling CrcHandling => NfcCrcHandling.Transparent;

    public Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(_tech.Transceive!, frame, cancellationToken);
}

/// <summary>MIFARE Ultralight transceiver (the legacy, page oriented API).</summary>
internal sealed class AndroidMifareUltralightTransceiver : INfcTransceiver
{
    private readonly MifareUltralight _tech;

    public AndroidMifareUltralightTransceiver(MifareUltralight tech)
    {
        _tech = tech;
        try
        {
            _tech.Connect();
        }
        catch (Java.IO.IOException)
        {
            throw new NfcTagLostException("Could not connect to the MIFARE Ultralight tag.");
        }
    }

    public NfcCrcHandling CrcHandling => NfcCrcHandling.Transparent;

    public Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(_tech.Transceive!, frame, cancellationToken);
}

internal static class AndroidTransceive
{
    public static async Task<byte[]> RunAsync(
        Func<byte[], byte[]> transceive,
        ReadOnlyMemory<byte> frame,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var response = await Task.Run(() => transceive(frame.ToArray()), cancellationToken)
                .ConfigureAwait(false);
            return response ?? [];
        }
        catch (Java.IO.IOException exception)
        {
            throw new NfcTagLostException("The tag left the field during transceive.", exception);
        }
        catch (Java.Lang.Exception exception)
        {
            throw new NfcProtocolException($"Android rejected the frame: {exception.Message}", exception);
        }
    }
}
