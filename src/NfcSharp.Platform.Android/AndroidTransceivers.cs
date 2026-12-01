using Android.Nfc.Tech;

namespace NfcSharp.Platform.Android;

internal abstract class AndroidTechTransceiver(ITagTechnology tech) : INfcTransceiver, IDisposable
{
    protected ITagTechnology Tech { get; } = tech;

    public virtual NfcCrcHandling CrcHandling => NfcCrcHandling.Transparent;

    public abstract Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default);

    public void Dispose() => AndroidTransceive.CloseSafely(Tech);
}

/// <summary>
/// NfcA transceiver. The Android NFC controller appends and validates CRC_A, so the
/// transport is <see cref="NfcCrcHandling.Transparent"/>.
/// </summary>
internal sealed class AndroidNfcATransceiver(NfcA tech) : AndroidTechTransceiver(tech)
{
    public override Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(Tech, tech.Transceive!, frame, cancellationToken);
}

/// <summary>ISO-DEP (ISO 14443-4) transceiver; carries APDUs, never CRCs.</summary>
internal sealed class AndroidIsoDepTransceiver(IsoDep tech) : AndroidTechTransceiver(tech)
{
    public override Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(Tech, tech.Transceive!, frame, cancellationToken);
}

/// <summary>
/// NfcV (ISO 15693) transceiver. Android appends the CRC on send and strips it from
/// responses, so the transport is <see cref="NfcCrcHandling.Transparent"/>.
/// </summary>
internal sealed class AndroidNfcVTransceiver(NfcV tech) : AndroidTechTransceiver(tech)
{
    public override Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(Tech, tech.Transceive!, frame, cancellationToken);
}

/// <summary>NfcB transceiver.</summary>
internal sealed class AndroidNfcBTransceiver(NfcB tech) : AndroidTechTransceiver(tech)
{
    public override Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(Tech, tech.Transceive!, frame, cancellationToken);
}

/// <summary>
/// NfcF (FeliCa) transceiver. The Android NFC controller appends and validates the CRC,
/// so the transport is <see cref="NfcCrcHandling.Transparent"/>.
/// </summary>
internal sealed class AndroidNfcFTransceiver(NfcF tech) : AndroidTechTransceiver(tech)
{
    public override Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(Tech, tech.Transceive!, frame, cancellationToken);
}

/// <summary>MIFARE Ultralight transceiver (the legacy, page oriented API).</summary>
internal sealed class AndroidMifareUltralightTransceiver(MifareUltralight tech) : AndroidTechTransceiver(tech)
{
    public override Task<byte[]> TransceiveAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
        => AndroidTransceive.RunAsync(Tech, tech.Transceive!, frame, cancellationToken);
}

internal static class AndroidTransceive
{
    public static async Task<byte[]> RunAsync(
        ITagTechnology tech,
        Func<byte[], byte[]> transceive,
        ReadOnlyMemory<byte> frame,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var payload = frame.ToArray();
            var response = await Task.Run(() =>
            {
                if (!tech.IsConnected)
                {
                    tech.Connect();
                }

                return transceive(payload);
            }, cancellationToken).ConfigureAwait(false);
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

    public static void CloseSafely(ITagTechnology? tech)
    {
        if (tech is null)
        {
            return;
        }

        try
        {
            if (tech.IsConnected)
            {
                tech.Close();
            }
        }
        catch (Java.IO.IOException)
        {
            // Tag already out of field or closed.
        }
        catch (Java.Lang.Exception)
        {
            // Ignore teardown failures.
        }
    }
}
