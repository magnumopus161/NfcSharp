using System.Diagnostics.CodeAnalysis;
using CoreNFC;
using Foundation;
using NdefTagContract = NfcSharp.Ndef.INdefTag;

namespace NfcSharp.Platform.iOS;

/// <summary>CoreNFC <see cref="INFCTag"/> adapted to the platform-neutral tag model.</summary>
public sealed class IosNfcTag : INfcTag
{
    private readonly INFCTag _tag;
    private IosNdefTag? _ndefTag;
    private INfcTransceiver? _transceiver;

    public IosNfcTag(INFCTag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        _tag = tag;
        Uid = ReadUid(tag);
        Technologies = MapTechnologies(tag);
        PlatformTagType = tag.Type.ToString();
    }

    /// <summary>The underlying CoreNFC tag handle.</summary>
    public INFCTag Tag => _tag;

    public NfcUid Uid { get; }

    public NfcTechnology Technologies { get; }

    public string? PlatformTagType { get; }

    public bool TryGetCapability<T>([NotNullWhen(true)] out T? capability)
        where T : class
    {
        if (this is T self)
        {
            capability = self;
            return true;
        }

        if (typeof(T) == typeof(INfcTransceiver))
        {
            _transceiver ??= CreateTransceiver();
            capability = _transceiver as T;
            return capability is not null;
        }

        if (typeof(T) == typeof(NdefTagContract))
        {
            _ndefTag ??= IosNdefTag.TryCreate(_tag);
            capability = _ndefTag as T;
            return capability is not null;
        }

        capability = null;
        return false;
    }

    public object? GetCapability(Type capabilityType)
    {
        ArgumentNullException.ThrowIfNull(capabilityType);
        if (capabilityType.IsInstanceOfType(this))
        {
            return this;
        }

        if (capabilityType == typeof(INfcTransceiver))
        {
            _transceiver ??= CreateTransceiver();
            return _transceiver;
        }

        if (capabilityType == typeof(NdefTagContract))
        {
            _ndefTag ??= IosNdefTag.TryCreate(_tag);
            return _ndefTag;
        }

        return null;
    }

    private INfcTransceiver? CreateTransceiver()
    {
        if (!_tag.Available)
        {
            throw new NfcTagLostException("The tag is no longer available.");
        }

        return _tag.Type switch
        {
            NFCTagType.MiFare when _tag.AsNFCMiFareTag is { } mifare
                => new IosMiFareTransceiver(mifare),

            NFCTagType.Iso7816Compatible when _tag.AsNFCIso7816Tag is { } isoDep
                => new IosIso7816Transceiver(isoDep),

            NFCTagType.Iso15693 when _tag.AsNFCIso15693Tag is { } vicinity
                => new IosIso15693Transceiver(vicinity),

            _ => null,
        };
    }

    private static NfcTechnology MapTechnologies(INFCTag tag) => tag.Type switch
    {
        NFCTagType.MiFare => NfcTechnology.NfcA | NfcTechnology.MifareUltralight | NfcTechnology.Ndef,
        NFCTagType.Iso7816Compatible => NfcTechnology.IsoDep | NfcTechnology.Ndef,
        NFCTagType.Iso15693 => NfcTechnology.NfcV | NfcTechnology.Ndef,
        NFCTagType.FeliCa => NfcTechnology.NfcF,
        _ => NfcTechnology.None,
    };

    private static NfcUid ReadUid(INFCTag tag)
    {
        var identifier = tag.Type switch
        {
            NFCTagType.MiFare => tag.AsNFCMiFareTag?.Identifier,
            NFCTagType.Iso7816Compatible => tag.AsNFCIso7816Tag?.Identifier,
            NFCTagType.Iso15693 => tag.AsNFCIso15693Tag?.Identifier,
            _ => null,
        };

        return identifier is null ? NfcUid.Empty : new NfcUid(identifier.ToArray());
    }
}

/// <summary>
/// A tag discovered by <c>NFCNDEFReaderSession</c>, which only exposes
/// <see cref="INFCNdefTag"/> and therefore no raw transceiver.
/// </summary>
public sealed class IosNdefOnlyTag : INfcTag, NdefTagContract
{
    private readonly IosNdefTag _ndefTag;

    public IosNdefOnlyTag(INFCNdefTag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        _ndefTag = new IosNdefTag(tag);
    }

    public NfcUid Uid => NfcUid.Empty;

    public NfcTechnology Technologies => NfcTechnology.Ndef;

    public string? PlatformTagType => "NFCNdefTag";

    public bool TryGetCapability<T>([NotNullWhen(true)] out T? capability)
        where T : class
    {
        if (this is T self)
        {
            capability = self;
            return true;
        }

        capability = null;
        return false;
    }

    public object? GetCapability(Type capabilityType)
    {
        ArgumentNullException.ThrowIfNull(capabilityType);
        return capabilityType.IsInstanceOfType(this) ? this : null;
    }

    public Task<Ndef.NdefTagInfo> GetInfoAsync(CancellationToken cancellationToken = default)
        => _ndefTag.GetInfoAsync(cancellationToken);

    public Task<Ndef.NdefMessage?> ReadAsync(CancellationToken cancellationToken = default)
        => _ndefTag.ReadAsync(cancellationToken);

    public Task WriteAsync(Ndef.NdefMessage message, CancellationToken cancellationToken = default)
        => _ndefTag.WriteAsync(message, cancellationToken);

    public Task MakeReadOnlyAsync(CancellationToken cancellationToken = default)
        => _ndefTag.MakeReadOnlyAsync(cancellationToken);
}
