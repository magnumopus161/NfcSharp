using System.Diagnostics.CodeAnalysis;

namespace NfcSharp.Testing;

/// <summary>
/// A scanner that returns pre-registered tags instead of driving hardware.
/// </summary>
public sealed class InMemoryNfcScanner : INfcScanner
{
    private readonly List<INfcTag> _tags = [];
    private readonly object _gate = new();
    private int _disposedSessions;

    public InMemoryNfcScanner(params INfcTag[] tags)
    {
        ArgumentNullException.ThrowIfNull(tags);
        foreach (var tag in tags)
        {
            ArgumentNullException.ThrowIfNull(tag);
            _tags.Add(tag);
        }
    }

    /// <summary>Defaults to <see cref="NfcAvailability.Enabled"/>; set to simulate missing hardware.</summary>
    public NfcAvailability Availability { get; set; } = NfcAvailability.Enabled;

    /// <summary>Number of tags still waiting to be returned.</summary>
    public int PendingCount
    {
        get
        {
            lock (_gate)
            {
                return _tags.Count;
            }
        }
    }

    /// <summary>Number of sessions that were disposed.</summary>
    public int DisposedSessions => Volatile.Read(ref _disposedSessions);

    /// <summary>Adds a tag to the end of the queue.</summary>
    public void Enqueue(INfcTag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        lock (_gate)
        {
            _tags.Add(tag);
        }
    }

    public Task<NfcTagSession> ScanAsync(NfcScanOptions? options = null, CancellationToken cancellationToken = default)
    {
        options = (options ?? NfcScanOptions.Default).Validate();
        cancellationToken.ThrowIfCancellationRequested();
        EnsureAvailable();

        if (TryDequeueMatching(options, out var tag))
        {
            return Task.FromResult(new NfcTagSession(tag, OnSessionDisposed));
        }

        throw new NfcScanTimeoutException("The in-memory scanner has no matching tags queued.");
    }

    public async IAsyncEnumerable<NfcTagSession> ScanContinuouslyAsync(
        NfcScanOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        options = (options ?? NfcScanOptions.Default).Validate();
        cancellationToken.ThrowIfCancellationRequested();
        EnsureAvailable();

        while (!cancellationToken.IsCancellationRequested && TryDequeueMatching(options, out var tag))
        {
            yield return new NfcTagSession(tag, OnSessionDisposed);
            await Task.Yield();
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private void EnsureAvailable()
    {
        switch (Availability)
        {
            case NfcAvailability.Unsupported:
                throw new NfcUnsupportedException("NFC is not supported on this device.");
            case NfcAvailability.Disabled:
                throw new NfcDisabledException("NFC is disabled.");
        }
    }

    private bool TryDequeueMatching(NfcScanOptions options, [NotNullWhen(true)] out INfcTag? tag)
    {
        var mask = options.ToTechnologyMask();
        lock (_gate)
        {
            for (var i = 0; i < _tags.Count; i++)
            {
                var candidate = _tags[i];
                if (options.Polling == NfcPollTechnology.All || (candidate.Technologies & mask) != 0)
                {
                    _tags.RemoveAt(i);
                    tag = candidate;
                    return true;
                }
            }
        }

        tag = null;
        return false;
    }

    private ValueTask OnSessionDisposed()
    {
        Interlocked.Increment(ref _disposedSessions);
        return ValueTask.CompletedTask;
    }
}
