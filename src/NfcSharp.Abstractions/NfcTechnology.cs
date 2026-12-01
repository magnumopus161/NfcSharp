namespace NfcSharp;

/// <summary>
/// Contactless technologies a tag may support. Mirrors the Android <c>TagTechnology</c>
/// set and the CoreNFC tag kinds, so platform adapters can map one-to-one.
/// </summary>
[Flags]
public enum NfcTechnology
{
    None = 0,

    /// <summary>ISO/IEC 14443-3A (NFC-A). NTAG, MIFARE Ultralight, MIFARE Classic.</summary>
    NfcA = 1 << 0,

    /// <summary>ISO/IEC 14443-3B (NFC-B).</summary>
    NfcB = 1 << 1,

    /// <summary>ISO/IEC 18092 (NFC-F / FeliCa).</summary>
    NfcF = 1 << 2,

    /// <summary>ISO/IEC 15693 (NFC-V / vicinity). Android calls this <c>NfcV</c>.</summary>
    NfcV = 1 << 3,

    /// <summary>ISO/IEC 7816-4 APDUs over ISO/IEC 14443-4.</summary>
    IsoDep = 1 << 4,

    MifareClassic = 1 << 5,

    MifareUltralight = 1 << 6,

    /// <summary>The tag exposes a standardized NDEF container.</summary>
    Ndef = 1 << 7,

    /// <summary>The tag can be made NDEF formatted by the platform.</summary>
    NdefFormatable = 1 << 8,
}
