namespace NfcSharp.Protocols;

/// <summary>
/// ISO/IEC 14443-3 Type A constants and SAK helpers.
/// </summary>
/// <remarks>
/// Raw anticollision is performed by the NFC controller on every supported platform,
/// so this type only exposes the pieces that user code actually needs.
/// </remarks>
public static class Iso14443A
{
    /// <summary>Cascade level 1 select command (<c>93</c>).</summary>
    public const byte Sel1 = 0x93;

    /// <summary>Cascade level 2 select command (<c>95</c>).</summary>
    public const byte Sel2 = 0x95;

    /// <summary>Cascade level 3 select command (<c>97</c>).</summary>
    public const byte Sel3 = 0x97;

    /// <summary>HALT command (<c>50 00</c>).</summary>
    public const byte Halt = 0x50;

    /// <summary>WUPA / wake-up command (<c>52</c>).</summary>
    public const byte WakeUpA = 0x52;

    /// <summary>Bit 6 of the SAK announces ISO/IEC 14443-4 (and therefore ISO 7816-4) support.</summary>
    public const byte SakIsoDepFlag = 0x20;

    /// <summary>True when the SAK reports ISO/IEC 14443-4 compliance.</summary>
    public static bool IsIsoDepCompliant(byte sak) => (sak & SakIsoDepFlag) != 0;

    /// <summary>True when the SAK reports ISO/IEC 18092 (NFC) compliance.</summary>
    public static bool IsNfcCompliant(byte sak) => (sak & 0x10) != 0;
}
