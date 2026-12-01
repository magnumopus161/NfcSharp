using NfcSharp.Tags.Ntag21x;
using NfcSharp.Testing;

namespace NfcSharp.Tags.Tests;

public class ScannerTests
{
    [Fact]
    public async Task Returns_queued_tags_in_order()
    {
        var first = new FakeNtag21xTag(Ntag21xVariant.Ntag213);
        var second = new FakeNtag21xTag(Ntag21xVariant.Ntag216);
        await using var scanner = new InMemoryNfcScanner(first, second);

        await using var firstSession = await scanner.ScanAsync();
        await using var secondSession = await scanner.ScanAsync();

        Assert.Same(first, firstSession.Tag);
        Assert.Same(second, secondSession.Tag);
        Assert.Equal(0, scanner.PendingCount);
    }

    [Fact]
    public async Task Throws_scan_timeout_when_queue_is_empty()
    {
        await using var scanner = new InMemoryNfcScanner();

        await Assert.ThrowsAsync<NfcScanTimeoutException>(() => scanner.ScanAsync());
    }

    [Fact]
    public async Task TryScan_returns_null_when_nfc_is_unsupported()
    {
        await using var scanner = new InMemoryNfcScanner
        {
            Availability = NfcAvailability.Unsupported,
        };

        Assert.Null(await scanner.TryScanAsync());
    }

    [Fact]
    public async Task TryScan_returns_null_when_nfc_is_disabled()
    {
        await using var scanner = new InMemoryNfcScanner
        {
            Availability = NfcAvailability.Disabled,
        };

        Assert.Null(await scanner.TryScanAsync());
    }

    [Fact]
    public async Task ScanAsync_throws_when_hardware_is_missing()
    {
        await using var scanner = new InMemoryNfcScanner
        {
            Availability = NfcAvailability.Unsupported,
        };

        await Assert.ThrowsAsync<NfcUnsupportedException>(() => scanner.ScanAsync());
    }

    [Fact]
    public async Task Continuous_scan_yields_every_tag()
    {
        var tags = new[]
        {
            new FakeNtag21xTag(),
            new FakeNtag21xTag(Ntag21xVariant.Ntag215),
            new FakeNtag21xTag(Ntag21xVariant.Ntag216),
        };
        await using var scanner = new InMemoryNfcScanner(tags);

        var seen = new List<INfcTag>();
        await foreach (var session in scanner.ScanContinuouslyAsync())
        {
            seen.Add(session.Tag);
        }

        Assert.Equal(tags.Length, seen.Count);
        Assert.Equal(tags, seen);
    }

    [Fact]
    public void Scan_options_reject_empty_polling_mask()
    {
        var options = new NfcScanOptions { Polling = NfcPollTechnology.None };

        Assert.Throws<ArgumentException>(options.Validate);
    }

    [Fact]
    public void Scan_options_are_immutable_and_support_with_expressions()
    {
        var options = NfcScanOptions.Default with
        {
            Polling = NfcPollTechnology.Iso14443A,
            Timeout = TimeSpan.FromSeconds(5),
        };

        Assert.NotSame(NfcScanOptions.Default, options);
        Assert.Equal(NfcPollTechnology.All, NfcScanOptions.Default.Polling);
        Assert.Equal(TimeSpan.FromSeconds(60), NfcScanOptions.Default.Timeout);
        Assert.Equal(NfcPollTechnology.Iso14443A, options.Polling);
        Assert.Equal(TimeSpan.FromSeconds(5), options.Timeout);
    }

    [Fact]
    public void Scan_options_map_to_technology_mask()
    {
        var options = new NfcScanOptions
        {
            Polling = NfcPollTechnology.Iso14443A | NfcPollTechnology.Iso15693,
        };

        var mask = options.ToTechnologyMask();

        Assert.True(mask.HasFlag(NfcTechnology.NfcA));
        Assert.True(mask.HasFlag(NfcTechnology.NfcV));
        Assert.False(mask.HasFlag(NfcTechnology.NfcB));
    }
}
