using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Threading.Channels;
using Android.App;
using Android.Content;
using Android.Nfc;
using Android.OS;

namespace NfcSharp.Platform.Android;

/// <summary>
/// Android scanner built on <see cref="NfcAdapter.EnableReaderMode"/>, which gives
/// raw tag access and reliable presence checking.
/// </summary>
/// <remarks>
/// Reader mode is bound to an <see cref="Activity"/>: call <see cref="ScanAsync"/> while
/// that activity is resumed, and dispose the scanner when it is destroyed.
/// </remarks>
[SupportedOSPlatform("android19.0")]
public sealed class AndroidNfcScanner : INfcScanner
{
    private const int PresenceCheckDelayMilliseconds = 500;

    private readonly Activity _activity;
    private readonly NfcAdapter? _adapter;
    private bool _readerModeEnabled;

    public AndroidNfcScanner(Activity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        _activity = activity;
        _adapter = NfcAdapter.GetDefaultAdapter(activity);
    }

    public NfcAvailability Availability => _adapter is null
        ? NfcAvailability.Unsupported
        : _adapter.IsEnabled ? NfcAvailability.Enabled : NfcAvailability.Disabled;

    public async Task<NfcTagSession> ScanAsync(
        NfcScanOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= NfcScanOptions.Default;
        EnsureAvailable();

        var completion = new TaskCompletionSource<INfcTag>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callback = new SingleShotCallback(tag => completion.TrySetResult(new AndroidNfcTag(tag)));

        EnableReaderMode(callback, options);

        try
        {
            using var registration = cancellationToken.Register(() =>
            {
                DisableReaderMode();
                completion.TrySetCanceled(cancellationToken);
            });

            INfcTag tag;
            if (options.Timeout == System.Threading.Timeout.InfiniteTimeSpan)
            {
                tag = await completion.Task.ConfigureAwait(false);
            }
            else
            {
                try
                {
                    tag = await completion.Task.WaitAsync(options.Timeout, cancellationToken).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    throw new NfcScanTimeoutException(
                        $"No NFC tag was discovered within {options.Timeout.TotalSeconds:0.#} second(s).");
                }
            }

            // Reader mode stays enabled until the caller disposes the session.
            return new NfcTagSession(tag, DisposeSessionAsync);
        }
        catch
        {
            DisableReaderMode();
            throw;
        }
    }

    public async IAsyncEnumerable<NfcTagSession> ScanContinuouslyAsync(
        NfcScanOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        options ??= NfcScanOptions.Default;
        EnsureAvailable();

        var channel = Channel.CreateUnbounded<INfcTag>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });

        var callback = new StreamingCallback(channel.Writer);
        EnableReaderMode(callback, options);

        try
        {
            await foreach (var tag in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                // The scanner owns reader mode; individual sessions are no-ops.
                yield return new NfcTagSession(tag);
            }
        }
        finally
        {
            DisableReaderMode();
            channel.Writer.TryComplete();
        }
    }

    public ValueTask DisposeAsync()
    {
        DisableReaderMode();
        return ValueTask.CompletedTask;
    }

    private ValueTask DisposeSessionAsync()
    {
        DisableReaderMode();
        return ValueTask.CompletedTask;
    }

    private void EnsureAvailable()
    {
        if (_adapter is null)
        {
            throw new NfcUnsupportedException("This device has no NFC adapter.");
        }

        if (!_adapter.IsEnabled)
        {
            throw new NfcDisabledException("NFC is disabled in the system settings.");
        }
    }

    private void EnableReaderMode(NfcAdapter.IReaderCallback callback, NfcScanOptions options)
    {
        if (_readerModeEnabled)
        {
            throw new InvalidOperationException("An NFC scan session is already running for this activity.");
        }

        var extras = new Bundle();
        extras.PutInt(NfcAdapter.ExtraReaderPresenceCheckDelay, PresenceCheckDelayMilliseconds);

        _adapter!.EnableReaderMode(_activity, callback, ToReaderFlags(options.Polling), extras);
        _readerModeEnabled = true;
    }

    private void DisableReaderMode()
    {        if (!_readerModeEnabled)
        {
            return;
        }

        _readerModeEnabled = false;
        try
        {
            _adapter?.DisableReaderMode(_activity);
        }
        catch (Java.Lang.Exception)
        {
            // The activity may already be gone; nothing useful to do here.
        }
    }

    private static NfcReaderFlags ToReaderFlags(NfcPollTechnology polling)
    {
        var flags = NfcReaderFlags.NoPlatformSounds | NfcReaderFlags.SkipNdefCheck;

        if (polling.HasFlag(NfcPollTechnology.Iso14443A))
        {
            // NFC-A also covers ISO-DEP, MIFARE Classic and MIFARE Ultralight tags.
            flags |= NfcReaderFlags.NfcA;
        }

        if (polling.HasFlag(NfcPollTechnology.Iso14443B))
        {
            flags |= NfcReaderFlags.NfcB;
        }

        if (polling.HasFlag(NfcPollTechnology.Iso15693))
        {
            flags |= NfcReaderFlags.NfcV;
        }

        if (polling.HasFlag(NfcPollTechnology.FeliCa))
        {
            flags |= NfcReaderFlags.NfcF;
        }

        return flags;
    }

    private sealed class SingleShotCallback : Java.Lang.Object, NfcAdapter.IReaderCallback
    {
        private readonly Action<Tag> _onTag;

        public SingleShotCallback(Action<Tag> onTag) => _onTag = onTag;

        public void OnTagDiscovered(Tag? tag)
        {
            if (tag is not null)
            {
                _onTag(tag);
            }
        }
    }

    private sealed class StreamingCallback : Java.Lang.Object, NfcAdapter.IReaderCallback
    {
        private readonly ChannelWriter<INfcTag> _writer;

        public StreamingCallback(ChannelWriter<INfcTag> writer) => _writer = writer;

        public void OnTagDiscovered(Tag? tag)
        {
            if (tag is not null)
            {
                _writer.TryWrite(new AndroidNfcTag(tag));
            }
        }
    }
}
