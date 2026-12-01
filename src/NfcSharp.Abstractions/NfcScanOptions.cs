namespace NfcSharp;

/// <summary>Whether NFC is present and usable on this device.</summary>
public enum NfcAvailability
{
    /// <summary>Not determined yet (for example before the platform context is attached).</summary>
    Unknown = 0,

    /// <summary>The device has no NFC hardware.</summary>
    Unsupported = 1,

    /// <summary>The device has NFC hardware but the user disabled it.</summary>
    Disabled = 2,

    /// <summary>NFC is present and enabled.</summary>
    Enabled = 3,
}

/// <summary>Contactless technologies to poll for.</summary>
[Flags]
public enum NfcPollTechnology
{
    None = 0,
    Iso14443A = 1 << 0,
    Iso14443B = 1 << 1,
    Iso15693 = 1 << 2,
    FeliCa = 1 << 3,
    All = Iso14443A | Iso14443B | Iso15693 | FeliCa,
}

/// <summary>Options controlling a single scan session.</summary>
/// <remarks>
/// Options are immutable: derive a modified copy with a <c>with</c> expression instead
/// of mutating an existing instance, for example
/// <c>NfcScanOptions.Default with { Timeout = TimeSpan.FromSeconds(10) }</c>.
/// </remarks>
public sealed record NfcScanOptions
{
    /// <summary>Default options: poll everything, invalidate the session after one tag.</summary>
    public static NfcScanOptions Default { get; } = new();

    /// <summary>User facing prompt shown by the OS (iOS sheet / Android sound).</summary>
    public string? AlertMessage { get; init; }

    /// <summary>Technologies to poll for.</summary>
    public NfcPollTechnology Polling { get; init; } = NfcPollTechnology.All;

    /// <summary>
    /// Prefer the NDEF reader session when the tag carries NDEF.
    /// On iOS this selects <c>NFCNDEFReaderSession</c> instead of <c>NFCTagReaderSession</c>;
    /// NDEF sessions cannot send raw commands. Defaults to <see langword="false"/> so that
    /// raw access stays available.
    /// </summary>
    public bool PreferNdefSession { get; init; }

    /// <summary>
    /// Keep the session open and return every discovered tag instead of one.
    /// Only honoured by <see cref="INfcScanner.ScanContinuouslyAsync"/>.
    /// </summary>
    public bool KeepSessionOpen { get; init; }

    /// <summary>Maximum time to wait for a tag before throwing <see cref="NfcScanTimeoutException"/>.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Validates and normalizes the options.</summary>
    public NfcScanOptions Validate()
    {
        if (Polling == NfcPollTechnology.None)
        {
            throw new ArgumentException("At least one polling technology must be selected.", nameof(Polling));
        }

        if (Timeout <= TimeSpan.Zero && Timeout != System.Threading.Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(nameof(Timeout), Timeout, "Timeout must be positive or infinite.");
        }

        return this;
    }

    /// <summary>Maps polling flags to the technology bitmap reported on tags.</summary>
    public NfcTechnology ToTechnologyMask()
    {
        var mask = NfcTechnology.None;
        if (Polling.HasFlag(NfcPollTechnology.Iso14443A))
        {
            mask |= NfcTechnology.NfcA;
        }

        if (Polling.HasFlag(NfcPollTechnology.Iso14443B))
        {
            mask |= NfcTechnology.NfcB;
        }

        if (Polling.HasFlag(NfcPollTechnology.FeliCa))
        {
            mask |= NfcTechnology.NfcF;
        }

        if (Polling.HasFlag(NfcPollTechnology.Iso15693))
        {
            mask |= NfcTechnology.NfcV;
        }

        return mask;
    }
}
