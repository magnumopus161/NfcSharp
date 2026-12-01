using System.Runtime.Versioning;
using CoreNFC;
using Foundation;
using NfcSharp.Protocols;

namespace NfcSharp.Platform.iOS;

/// <summary>
/// CoreNFC MiFare transport. CoreNFC appends and validates the CRC for MiFare
/// commands, so the transport is <see cref="NfcCrcHandling.Transparent"/>.
/// </summary>
internal sealed class IosMiFareTransceiver : INfcTransceiver
{
    private readonly INFCMiFareTag _tag;

    public IosMiFareTransceiver(INFCMiFareTag tag) => _tag = tag;

    public NfcCrcHandling CrcHandling => NfcCrcHandling.Transparent;

    public async Task<byte[]> TransceiveAsync(
        ReadOnlyMemory<byte> frame,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var completion = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));

        _tag.SendMiFareCommand(NSData.FromArray(frame.ToArray()), (data, error) =>
        {
            try
            {
                if (error is not null)
                {
                    completion.TrySetException(IosNfcErrors.Translate(error));
                }
                else
                {
                    completion.TrySetResult(data?.ToArray() ?? []);
                }
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });

        return await completion.Task.ConfigureAwait(false);
    }
}

/// <summary>ISO-DEP transport for ISO 7816-4 APDUs.</summary>
internal sealed class IosIso7816Transceiver : INfcTransceiver
{
    private readonly INFCIso7816Tag _tag;

    public IosIso7816Transceiver(INFCIso7816Tag tag) => _tag = tag;

    public NfcCrcHandling CrcHandling => NfcCrcHandling.Transparent;

    public async Task<byte[]> TransceiveAsync(
        ReadOnlyMemory<byte> frame,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (frame.Length < 4)
        {
            throw new NfcProtocolException("ISO 7816 command APDU must be at least 4 bytes.");
        }

        NFCIso7816Apdu apdu;
        try
        {
            apdu = new NFCIso7816Apdu(NSData.FromArray(frame.ToArray()));
        }
        catch (Exception exception)
        {
            throw new NfcProtocolException("Invalid ISO 7816 command APDU.", exception);
        }

        if (apdu.Handle == IntPtr.Zero)
        {
            throw new NfcProtocolException("Invalid ISO 7816 command APDU.");
        }

        var completion = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));

        _tag.SendCommand(apdu, (data, sw1, sw2, error) =>
        {
            try
            {
                if (error is not null)
                {
                    completion.TrySetException(IosNfcErrors.Translate(error));
                    return;
                }

                var body = data?.ToArray() ?? [];
                var response = new byte[body.Length + 2];
                body.CopyTo(response, 0);
                response[^2] = sw1;
                response[^1] = sw2;
                completion.TrySetResult(response);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });

        return await completion.Task.ConfigureAwait(false);
    }
}

/// <summary>
/// ISO 15693 transport. CoreNFC exposes flags and command separately and handles the
/// CRC itself, so this adapter rebuilds a raw CRC framed pipe for the caller.
/// </summary>
[SupportedOSPlatform("ios14.0")]
[SupportedOSPlatform("maccatalyst14.0")]
internal sealed class IosIso15693Transceiver : INfcTransceiver
{
    private readonly INFCIso15693Tag _tag;

    public IosIso15693Transceiver(INFCIso15693Tag tag) => _tag = tag;

    public NfcCrcHandling CrcHandling => NfcCrcHandling.None;

    public async Task<byte[]> TransceiveAsync(
        ReadOnlyMemory<byte> frame,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!Crc16.TryStrip(frame.Span, out var body))
        {
            throw new NfcProtocolException("ISO 15693 request frame has an invalid CRC.");
        }

        if (body.Length < 2)
        {
            throw new NfcProtocolException("ISO 15693 frames must contain flags and a command byte.");
        }

        var flg = body[0];
        var command = body[1];
        var parameters = body[2..].ToArray();

        var completion = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));

        _tag.SendRequest(
            (IntPtr)flg,
            (IntPtr)command,
            NSData.FromArray(parameters),
            (responseFlag, response, error) =>
            {
                try
                {
                    if (error is not null)
                    {
                        completion.TrySetException(IosNfcErrors.Translate(error));
                        return;
                    }

                    var data = response?.ToArray() ?? [];
                    var framed = new byte[1 + data.Length];
                    framed[0] = (byte)responseFlag;
                    data.CopyTo(framed, 1);
                    completion.TrySetResult(Crc16.WithCrc(framed));
                }
                catch (Exception exception)
                {
                    completion.TrySetException(exception);
                }
            });

        return await completion.Task.ConfigureAwait(false);
    }
}
