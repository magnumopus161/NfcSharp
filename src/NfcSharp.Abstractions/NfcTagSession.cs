namespace NfcSharp;

/// <summary>
/// A discovered tag together with the OS level session that keeps it reachable.
/// </summary>
/// <remarks>
/// Both Android reader mode and CoreNFC invalidate the tag as soon as their session
/// ends, so a tag must never outlive the session that produced it. Always dispose the
/// session (preferably with <c>await using</c>) once you have finished talking to the tag.
/// </remarks>
public sealed class NfcTagSession : IAsyncDisposable
{
    private Func<ValueTask>? _onDispose;

    public NfcTagSession(INfcTag tag, Func<ValueTask>? onDispose = null)
    {
        ArgumentNullException.ThrowIfNull(tag);
        Tag = tag;
        _onDispose = onDispose;
    }

    /// <summary>The tag handle. Only valid until the session is disposed.</summary>
    public INfcTag Tag { get; }

    public bool IsDisposed => _onDispose is null;

    /// <summary>Closes the underlying platform session. Safe to call more than once.</summary>
    public async ValueTask DisposeAsync()
    {
        var dispose = _onDispose;
        _onDispose = null;
        if (dispose is not null)
        {
            await dispose().ConfigureAwait(false);
        }
    }
}
