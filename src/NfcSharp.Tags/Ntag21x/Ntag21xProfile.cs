namespace NfcSharp.Tags.Ntag21x;

/// <summary>NTAG21x family members supported by this library.</summary>
public enum Ntag21xVariant
{
    Unknown = 0,
    Ntag213 = 1,
    Ntag215 = 2,
    Ntag216 = 3,
}

/// <summary>Physical memory layout of an NTAG21x variant.</summary>
public readonly record struct Ntag21xProfile(
    Ntag21xVariant Variant,
    int TotalPages,
    int UserMemorySize,
    int ConfigPage,
    int DynamicLockPage)
{
    /// <summary>User memory starts at page 4 (byte offset 16).</summary>
    public const int UserMemoryStartPage = 4;

    /// <summary>Capability container lives at page 3 (byte offset 12).</summary>
    public const int CapabilityContainerPage = 3;

    /// <summary>Byte offset of the first user data byte.</summary>
    public const int UserMemoryByteOffset = UserMemoryStartPage * 4;

    /// <summary>NDEF capacity in bytes (the user memory size).</summary>
    public int NdefCapacity => UserMemorySize;

    public static Ntag21xProfile For(Ntag21xVariant variant) => variant switch
    {
        Ntag21xVariant.Ntag213 => new(variant, TotalPages: 45, UserMemorySize: 144, ConfigPage: 41, DynamicLockPage: 40),
        Ntag21xVariant.Ntag215 => new(variant, TotalPages: 135, UserMemorySize: 504, ConfigPage: 131, DynamicLockPage: 130),
        Ntag21xVariant.Ntag216 => new(variant, TotalPages: 231, UserMemorySize: 888, ConfigPage: 227, DynamicLockPage: 226),
        _ => default,
    };
}
