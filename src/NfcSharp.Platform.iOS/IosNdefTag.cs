using CoreNFC;
using Foundation;
using NdefTagContract = NfcSharp.Ndef.INdefTag;
using NdefTagInfo = NfcSharp.Ndef.NdefTagInfo;
using NdefTagStatus = NfcSharp.Ndef.NdefTagStatus;
using NdefMessage = NfcSharp.Ndef.NdefMessage;
using NdefRecord = NfcSharp.Ndef.NdefRecord;
using NdefTnf = NfcSharp.Ndef.NdefTnf;

namespace NfcSharp.Platform.iOS;

/// <summary>CoreNFC NDEF capability (<see cref="INFCNdefTag"/>) adapted to <see cref="NdefTagContract"/>.</summary>
/// <remarks>
/// A tag obtained from <c>NFCTagReaderSession</c> is already connected, so the wrapper can be
/// used immediately. A tag delivered by <c>NFCNDEFReaderSession</c> must be connected first;
/// <see cref="IosNdefOnlyTag"/> takes care of that from the scanner.
/// </remarks>
public sealed class IosNdefTag : NdefTagContract
{
    private readonly INFCNdefTag _tag;

    internal IosNdefTag(INFCNdefTag tag) => _tag = tag;

    /// <summary>Returns the NDEF view of a raw CoreNFC tag, or <see langword="null"/>.</summary>
    internal static IosNdefTag? TryCreate(INFCTag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);

        INFCNdefTag? ndef = tag.Type switch
        {
            NFCTagType.MiFare => tag.AsNFCMiFareTag,
            NFCTagType.Iso7816Compatible => tag.AsNFCIso7816Tag,
            NFCTagType.Iso15693 => tag.AsNFCIso15693Tag,
            _ => null,
        };

        return ndef is null ? null : new IosNdefTag(ndef);
    }

    public async Task<NdefTagInfo> GetInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var completion = NewCompletion<(NFCNdefStatus Status, int Capacity)>();
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));

        _tag.QueryNdefStatus((status, capacity, error) =>
        {
            try
            {
                if (error is not null)
                {
                    completion.TrySetException(IosNfcErrors.Translate(error));
                    return;
                }

                var maxLength = status == NFCNdefStatus.NotSupported
                    ? 0
                    : capacity > (nuint)int.MaxValue
                        ? int.MaxValue
                        : (int)capacity;
                completion.TrySetResult((status, maxLength));
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });

        var (nativeStatus, maxLength) = await completion.Task.ConfigureAwait(false);

        var mapped = nativeStatus switch
        {
            NFCNdefStatus.ReadWrite => NdefTagStatus.ReadWrite,
            NFCNdefStatus.ReadOnly => NdefTagStatus.ReadOnly,
            _ => NdefTagStatus.Uninitialized,
        };

        return new NdefTagInfo(maxLength, mapped);
    }

    public async Task<NdefMessage?> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var completion = NewCompletion<NFCNdefMessage?>();
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));

        _tag.ReadNdef((message, error) =>
        {
            try
            {
                if (error is not null)
                {
                    if (IosNfcErrors.IsZeroLengthNdefError(error))
                    {
                        completion.TrySetResult(null);
                    }
                    else
                    {
                        completion.TrySetException(IosNfcErrors.Translate(error));
                    }

                    return;
                }

                completion.TrySetResult(message);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });

        var native = await completion.Task.ConfigureAwait(false);
        return native is null ? null : ToManaged(native);
    }

    public async Task WriteAsync(NdefMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();

        var native = new NFCNdefMessage(message.Records.Select(ToNative).ToArray());
        var completion = NewCompletion<bool>();
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));

        _tag.WriteNdef(native, error =>
        {
            try
            {
                if (error is not null)
                {
                    completion.TrySetException(IosNfcErrors.Translate(error));
                }
                else
                {
                    completion.TrySetResult(true);
                }
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });

        await completion.Task.ConfigureAwait(false);
    }

    public async Task MakeReadOnlyAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var completion = NewCompletion<bool>();
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));

        _tag.WriteLock(error =>
        {
            try
            {
                if (error is not null)
                {
                    completion.TrySetException(IosNfcErrors.Translate(error));
                }
                else
                {
                    completion.TrySetResult(true);
                }
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });

        await completion.Task.ConfigureAwait(false);
    }

    private static TaskCompletionSource<T> NewCompletion<T>()
        => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static NdefMessage? ToManaged(NFCNdefMessage message)
    {
        if (message.Records is null || message.Records.Length == 0)
        {
            return null;
        }

        var records = new List<NdefRecord>(message.Records.Length);
        foreach (var payload in message.Records)
        {
            records.Add(ToManaged(payload));
        }

        return new NdefMessage(records);
    }

    private static NdefRecord ToManaged(NFCNdefPayload payload)
    {
        var type = payload.Type?.ToArray() ?? [];
        var id = payload.Identifier?.ToArray() ?? [];
        var data = payload.Payload?.ToArray() ?? [];

        var tnf = (NdefTnf)(byte)payload.TypeNameFormat;
        if (tnf is NdefTnf.Reserved or NdefTnf.Unchanged
            || (tnf == NdefTnf.Empty && (type.Length > 0 || id.Length > 0 || data.Length > 0)))
        {
            // Records in these shapes cannot be represented by the strict NdefRecord ctor.
            tnf = NdefTnf.Unknown;
        }

        try
        {
            return new NdefRecord(tnf, type, data, id);
        }
        catch (ArgumentException exception)
        {
            throw new NfcProtocolException("CoreNFC returned a malformed NDEF record.", exception);
        }
    }

    private static NFCNdefPayload ToNative(NdefRecord record)
    {
        var format = record.Tnf switch
        {
            NdefTnf.Empty => NFCTypeNameFormat.Empty,
            NdefTnf.WellKnown => NFCTypeNameFormat.NFCWellKnown,
            NdefTnf.MediaType => NFCTypeNameFormat.Media,
            NdefTnf.AbsoluteUri => NFCTypeNameFormat.AbsoluteUri,
            NdefTnf.ExternalType => NFCTypeNameFormat.NFCExternal,
            NdefTnf.Unknown => NFCTypeNameFormat.Unknown,
            _ => NFCTypeNameFormat.Unknown,
        };

        return new NFCNdefPayload(
            format,
            NSData.FromArray(record.Type.ToArray()),
            NSData.FromArray(record.Id.ToArray()),
            NSData.FromArray(record.Payload.ToArray()));
    }
}
