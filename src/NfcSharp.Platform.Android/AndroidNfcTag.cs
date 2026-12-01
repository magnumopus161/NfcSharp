using System.Diagnostics.CodeAnalysis;
using Android.Nfc;
using Android.Nfc.Tech;

namespace NfcSharp.Platform.Android;

/// <summary>Android <see cref="INfcTag"/> backed by <see cref="Tag"/>.</summary>
public sealed class AndroidNfcTag : INfcTag
{
    private readonly Tag _tag;
    private INfcTransceiver? _transceiver;
    private global::NfcSharp.Ndef.INdefTag? _ndefTag;

    public AndroidNfcTag(Tag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        _tag = tag;
        var id = tag.GetId();
        Uid = new NfcUid(id ?? []);
        Technologies = MapTechnologies(tag);
        PlatformTagType = string.Join(",", tag.GetTechList() ?? []);
    }

    /// <summary>The underlying Android tag handle.</summary>
    public Tag Tag => _tag;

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

        if (typeof(T) == typeof(global::NfcSharp.Ndef.INdefTag))
        {
            _ndefTag ??= AndroidNdefTag.TryCreate(_tag);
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

        if (capabilityType == typeof(global::NfcSharp.Ndef.INdefTag))
        {
            _ndefTag ??= AndroidNdefTag.TryCreate(_tag);
            return _ndefTag;
        }

        return null;
    }

    private INfcTransceiver? CreateTransceiver()
    {
        try
        {
            if (Technologies.HasFlag(NfcTechnology.IsoDep) && IsoDep.Get(_tag) is { } isoDep)
            {
                return new AndroidIsoDepTransceiver(isoDep);
            }

            if (Technologies.HasFlag(NfcTechnology.NfcA) && NfcA.Get(_tag) is { } nfcA)
            {
                return new AndroidNfcATransceiver(nfcA);
            }

            if (Technologies.HasFlag(NfcTechnology.NfcV) && NfcV.Get(_tag) is { } nfcV)
            {
                return new AndroidNfcVTransceiver(nfcV);
            }

            if (Technologies.HasFlag(NfcTechnology.NfcB) && NfcB.Get(_tag) is { } nfcB)
            {
                return new AndroidNfcBTransceiver(nfcB);
            }

            if (Technologies.HasFlag(NfcTechnology.NfcF) && NfcF.Get(_tag) is { } nfcF)
            {
                return new AndroidNfcFTransceiver(nfcF);
            }

            if (Technologies.HasFlag(NfcTechnology.MifareUltralight) && MifareUltralight.Get(_tag) is { } ultralight)
            {
                return new AndroidMifareUltralightTransceiver(ultralight);
            }
        }
        catch (Java.IO.IOException)
        {
            throw new NfcTagLostException("The tag disappeared while connecting.");
        }

        return null;
    }

    private static NfcTechnology MapTechnologies(Tag tag)
    {
        var result = NfcTechnology.None;
        foreach (var name in tag.GetTechList() ?? [])
        {
            result |= name switch
            {
                "android.nfc.tech.NfcA" => NfcTechnology.NfcA,
                "android.nfc.tech.NfcB" => NfcTechnology.NfcB,
                "android.nfc.tech.NfcF" => NfcTechnology.NfcF,
                "android.nfc.tech.NfcV" => NfcTechnology.NfcV,
                "android.nfc.tech.IsoDep" => NfcTechnology.IsoDep,
                "android.nfc.tech.MifareClassic" => NfcTechnology.MifareClassic,
                "android.nfc.tech.MifareUltralight" => NfcTechnology.MifareUltralight,
                "android.nfc.tech.Ndef" => NfcTechnology.Ndef,
                "android.nfc.tech.NdefFormatable" => NfcTechnology.NdefFormatable,
                _ => NfcTechnology.None,
            };
        }

        return result;
    }
}
