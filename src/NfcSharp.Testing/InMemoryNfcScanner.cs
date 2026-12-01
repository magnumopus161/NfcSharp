using System.Collections.Concurrent;

namespace NfcSharp.Testing;

/// <summary>
/// A scanner that returns pre-registered tags instead of driving hardware.
/// </summary>
public sealed class InMemoryNfcScanner : INfcScanner
{
    private readonly ConcurrentQueue<INfcTag> _tags = new();

    public InMemoryNfcScanner(params INfcTag[] tags)
    {
        foreach (var tag in tags)
        {
            _tags.Enqueue(tag);
        }
    }

    /// <summary>Defaults to <see cref="NfcAvailability.Enabled"/>; set to simulate missing hardware.</summary>
    public NfcAvailability Availability { get; set; } = NfcAvailability.Enabled;

    /// <summary>Number of tags still waiting to be returned.</summary>
    public int PendingCount => _tags.Count;

    /// <summary>Number of sessions that were disposed.</summary>
    public int DisposedSessions { get; private set; }

    /// <summary>Adds a tag to the end of the queue.</summary>
    public void Enqueue(INfcTag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        _tags.Enqueue(tag);
    }

    public Task<NfcTagSession> ScanAsync(NfcScanOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        switch (Availability)
        {
            case NfcAvailability.Unsupported:
                throw new NfcUnsupportedException("NFC is not supported on this device.");
            case NfcAvailability.Disabled:
                throw new NfcDisabledException("NFC is disabled.");
        }

        if (_tags.TryDequeue(out var tag))
        {
            return Task.FromResult(new NfcTagSession(tag, OnSessionDisposed));
        }

        throw new NfcScanTimeoutException("The in-memory scanner has no more tags queued.");
    }

    public async IAsyncEnumerable<NfcTagSession> ScanContinuouslyAsync(
        NfcScanOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested && _tags.TryDequeue(out var tag))
        {
            yield return new NfcTagSession(tag, OnSessionDisposed);
            await Task.Yield();
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private ValueTask OnSessionDisposed()
    {
        DisposedSessions++;
        return ValueTask.CompletedTask;
    }
}
