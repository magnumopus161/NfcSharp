namespace NfcSharp.Protocols;

/// <summary>Well known ISO/IEC 7816-4 status words and their descriptions.</summary>
public static class Iso7816Status
{
    public const ushort Success = 0x9000;
    public const ushort WrongLength = 0x6700;
    public const ushort SecurityStatusNotSatisfied = 0x6982;
    public const ushort ConditionsNotSatisfied = 0x6985;
    public const ushort FileNotFound = 0x6A82;
    public const ushort RecordNotFound = 0x6A83;
    public const ushort IncorrectParameters = 0x6A86;
    public const ushort DataNotFound = 0x6A88;
    public const ushort InstructionNotSupported = 0x6D00;
    public const ushort ClassNotSupported = 0x6E00;
    public const ushort AuthenticationFailed = 0x6300;

    /// <summary>Human readable description for a status word (best effort).</summary>
    public static string Describe(ushort statusWord) => statusWord switch
    {
        Success => "success",
        0x6282 => "end of file reached before reading Le bytes",
        AuthenticationFailed => "authentication failed",
        WrongLength => "wrong length",
        ConditionsNotSatisfied => "conditions of use not satisfied",
        SecurityStatusNotSatisfied => "security status not satisfied",
        FileNotFound => "file or application not found",
        RecordNotFound => "record not found",
        IncorrectParameters => "incorrect P1/P2",
        DataNotFound => "referenced data not found",
        InstructionNotSupported => "instruction not supported",
        ClassNotSupported => "class not supported",
        >= 0x6100 and <= 0x61FF => "more data available",
        _ => "unknown status",
    };
}
