using NfcSharp.Ndef;
using NfcSharp.Tags.Ntag21x;
using NfcSharp.Testing;

namespace NfcSharp.Tags.Tests;

public class NdefOnTagTests
{
    [Fact]
    public async Task Writes_and_reads_a_text_ndef_message()
    {
        var fake = new FakeNtag21xTag(Ntag21xVariant.Ntag213);
        var ndef = await fake.Driver.GetNdefTagAsync();

        await ndef.WriteAsync(NdefMessage.FromText("Xin chào NfcSharp"));
        var message = await ndef.ReadAsync();

        Assert.NotNull(message);
        Assert.Single(message!.Records);
        Assert.Equal("Xin chào NfcSharp", TextRecord.Parse(message.Records[0]).Text);
    }

    [Fact]
    public async Task Formats_an_unformatted_tag_on_first_use()
    {
        var fake = new FakeNtag21xTag(Ntag21xVariant.Ntag215, formatNdef: false);
        var ndef = await fake.Driver.GetNdefTagAsync();

        var info = await ndef.GetInfoAsync();

        Assert.Equal(NdefTagStatus.ReadWrite, info.Status);
        Assert.Equal(504, info.MaxMessageLength);

        await ndef.WriteAsync(NdefMessage.FromUri("https://example.com"));
        var message = await ndef.ReadAsync();
        Assert.Equal("https://example.com", UriRecord.Parse(message!.Records[0]).Uri);
    }

    [Fact]
    public async Task MakeReadOnly_blocks_subsequent_writes()
    {
        var fake = new FakeNtag21xTag();
        var ndef = await fake.Driver.GetNdefTagAsync();
        await ndef.WriteAsync(NdefMessage.FromText("permanent"));

        await ndef.MakeReadOnlyAsync();
        var info = await ndef.GetInfoAsync();

        Assert.Equal(NdefTagStatus.ReadOnly, info.Status);
        await Assert.ThrowsAsync<NfcProtocolException>(
            () => ndef.WriteAsync(NdefMessage.FromText("nope")));
        Assert.Equal("permanent", TextRecord.Parse((await ndef.ReadAsync())!.Records[0]).Text);
    }

    [Fact]
    public async Task Read_only_state_survives_a_new_ndef_view()
    {
        var fake = new FakeNtag21xTag();
        await fake.Driver.MakeReadOnlyAsync();

        var fresh = new NdefTag(new Ntag21xNdefMemory(fake.Driver));
        var info = await fresh.GetInfoAsync();

        Assert.Equal(NdefTagStatus.ReadOnly, info.Status);
    }

    [Fact]
    public async Task Rejects_messages_that_do_not_fit()
    {
        var fake = new FakeNtag21xTag(Ntag21xVariant.Ntag213);
        var ndef = await fake.Driver.GetNdefTagAsync();

        var tooLong = NdefMessage.FromText(new string('x', 400));

        await Assert.ThrowsAsync<NfcProtocolException>(() => ndef.WriteAsync(tooLong));
    }

    [Fact]
    public async Task Empty_container_reads_as_null()
    {
        var fake = new FakeNtag21xTag(formatNdef: true);
        var ndef = await fake.Driver.GetNdefTagAsync();

        Assert.Null(await ndef.ReadAsync());
    }

    [Fact]
    public async Task Tag_exposes_ndef_as_a_capability()
    {
        var fake = new FakeNtag21xTag();
        var ndef = fake.RequireCapability<INdefTag>();

        await ndef.WriteAsync(NdefMessage.FromText("hello"));

        Assert.True(fake.TryGetCapability<INdefTag>(out var again));
        Assert.Same(ndef, again);
    }

    [Fact]
    public async Task Preserves_multiple_records()
    {
        var fake = new FakeNtag21xTag(Ntag21xVariant.Ntag216);
        var ndef = await fake.Driver.GetNdefTagAsync();
        var message = new NdefMessage(
            NdefRecord.CreateText("first", "en"),
            NdefRecord.CreateUri("https://example.com"),
            NdefRecord.CreateMimeText("{\"n\":1}", "application/json"));

        await ndef.WriteAsync(message);
        var read = await ndef.ReadAsync();

        Assert.Equal(message, read);
    }

    [Fact]
    public async Task MakeReadOnly_before_GetInfo_preserves_capacity_and_reads_message()
    {
        var fake = new FakeNtag21xTag();
        var writer = await fake.Driver.GetNdefTagAsync();
        await writer.WriteAsync(NdefMessage.FromText("locked"));

        var fresh = new NdefTag(new Ntag21xNdefMemory(fake.Driver));
        await fresh.MakeReadOnlyAsync();

        var info = await fresh.GetInfoAsync();
        Assert.Equal(fake.Profile.NdefCapacity, info.MaxMessageLength);
        Assert.Equal(NdefTagStatus.ReadOnly, info.Status);
        Assert.Equal("locked", TextRecord.Parse((await fresh.ReadAsync())!.Records[0]).Text);
    }

    [Fact]
    public async Task Rejects_capability_container_exceeding_memory_size()
    {
        var fake = new FakeNtag21xTag(Ntag21xVariant.Ntag213);
        fake.PatchMemory(Ntag21xProfile.CapabilityContainerPage * 4, NdefCapabilityContainer.Create(504).ToByteArray());
        var ndef = new NdefTag(new Ntag21xNdefMemory(fake.Driver));

        await Assert.ThrowsAsync<NfcProtocolException>(() => ndef.GetInfoAsync());
    }
}
