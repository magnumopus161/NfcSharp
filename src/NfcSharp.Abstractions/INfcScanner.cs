namespace NfcSharp;

/// <summary>
/// Opens an OS level NFC session and delivers discovered tags.
/// </summary>
/// <remarks>
/// <para>
/// The interface is deliberately UI-agnostic. Each platform owns its presentation
/// requirements internally:
/// </para>
/// <list type="bullet">
///   <item>iOS presents its own system sheet, so scanning needs no view reference.</item>
///   <item>Android attaches reader mode to the <c>Activity</c> supplied at construction.</item>
/// </list>
/// <para>
/// Returned <see cref="NfcTagSession"/> instances own the platform session: dispose them
/// when you are done with the tag, otherwise readers stay open.
/// </para>
/// </remarks>
public interface INfcScanner : IAsyncDisposable
{
    /// <summary>Current hardware/OS availability.</summary>
    NfcAvailability Availability { get; }

    /// <summary>
    /// Waits for a single tag. The returned session keeps the tag reachable until it is
    /// disposed; the platform UI stays visible until then.
    /// </summary>
    /// <exception cref="NfcUnsupportedException">NFC hardware is missing.</exception>
    /// <exception cref="NfcDisabledException">NFC is turned off.</exception>
    /// <exception cref="NfcScanTimeoutException">No tag was discovered in time.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled.</exception>
    Task<NfcTagSession> ScanAsync(NfcScanOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>Discovers tags until the caller stops enumerating.</summary>
    IAsyncEnumerable<NfcTagSession> ScanContinuouslyAsync(
        NfcScanOptions? options = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Helpers for common scanner flows.</summary>
public static class NfcScannerExtensions
{
    /// <summary>Scans and returns <see langword="null"/> when the device cannot scan.</summary>
    public static async Task<NfcTagSession?> TryScanAsync(
        this INfcScanner scanner,
        NfcScanOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scanner);

        if (scanner.Availability is NfcAvailability.Unsupported or NfcAvailability.Disabled)
        {
            return null;
        }

        try
        {
            return await scanner.ScanAsync(options, cancellationToken).ConfigureAwait(false);
        }
        catch (NfcUnsupportedException)
        {
            return null;
        }
        catch (NfcDisabledException)
        {
            return null;
        }
    }
}
