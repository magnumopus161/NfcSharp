using NfcSharp.Protocols;
using NfcSharp.Tags.Ntag21x;
using NfcSharp.Testing;

namespace NfcSharp.Tags.Tests;

public class Ntag21xTests
{
    [Theory]
    [InlineData(Ntag21xVariant.Ntag213, 144)]
    [InlineData(Ntag21xVariant.Ntag215, 504)]
    [InlineData(Ntag21xVariant.Ntag216, 888)]
    public async Task Detects_variant_through_get_version(Ntag21xVariant variant, int expectedUserBytes)
    {
        var fake = new FakeNtag21xTag(variant);

        var tag = await Ntag21xTag.ConnectAsync(fake);

        Assert.Equal(variant, tag.Variant);
        Assert.Equal(expectedUserBytes, tag.Profile.UserMemorySize);
        Assert.Equal(fake.Uid, tag.Uid);
    }

    [Fact]
    public async Task Reads_manufacturer_pages_via_read_command()
    {
        var fake = new FakeNtag21xTag(Ntag21xVariant.Ntag213);

        var pages = await fake.Driver.ReadPagesAsync(0, 2);

        Assert.Equal(8, pages.Length);
        Assert.Equal(fake.Uid.Span[..3].ToArray(), pages[..3]);
        Assert.Equal((byte)(0x88 ^ pages[0] ^ pages[1] ^ pages[2]), pages[3]);
    }

    [Fact]
    public async Task Writes_and_reads_a_page()
    {
        var fake = new FakeNtag21xTag();
        var data = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF };

        await fake.Driver.WritePageAsync(4, data);
        var read = await fake.Driver.ReadPagesAsync(4, 1);

        Assert.Equal(data, read[..4]);
    }

    [Fact]
    public async Task Writes_user_memory_with_partial_page_offsets()
    {
        var fake = new FakeNtag21xTag();
        var payload = new byte[] { 1, 2, 3, 4, 5, 6 };

        await fake.Driver.WriteUserMemoryAsync(2, payload);
        var read = await fake.Driver.ReadUserMemoryAsync(2, payload.Length);

        Assert.Equal(payload, read);
    }

    [Theory]
    [InlineData(-1, 4)]
    [InlineData(140, 8)]
    [InlineData(0, 145)]
    public async Task Rejects_user_memory_access_outside_the_profile(int offset, int count)
    {
        var fake = new FakeNtag21xTag(Ntag21xVariant.Ntag213);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => fake.Driver.ReadUserMemoryAsync(offset, count));
    }

    [Fact]
    public async Task Authenticates_with_the_configured_password()
    {
        var password = Hex.Decode("11223344");
        var fake = new FakeNtag21xTag(password: password, pack: 0xABCD);

        var success = await fake.Driver.AuthenticateAsync(password);
        var failure = await fake.Driver.AuthenticateAsync(Hex.Decode("00000000"));

        Assert.True(success.Success);
        Assert.Equal(0xABCD, success.Pack);
        Assert.False(failure.Success);
        Assert.True(fake.Authenticated);
    }

    [Fact]
    public async Task Reads_a_counter()
    {
        var fake = new FakeNtag21xTag();
        fake.SetCounter(0x02, 1234);

        var value = await fake.Driver.ReadCounterAsync(0x02);

        Assert.Equal(1234u, value);
    }

    [Fact]
    public async Task Reads_the_ecc_signature()
    {
        var fake = new FakeNtag21xTag();

        var signature = await fake.Driver.ReadSignatureAsync();

        Assert.Equal(32, signature.Length);
        Assert.Equal(Enumerable.Range(0, 32).Select(i => (byte)i), signature);
    }

    [Fact]
    public async Task Works_when_the_transport_handles_crc_transparently()
    {
        var fake = new FakeNtag21xTag { CrcHandling = NfcCrcHandling.Transparent };
        var data = new byte[] { 9, 8, 7, 6 };

        await fake.Driver.WritePageAsync(5, data);
        var read = await fake.Driver.ReadPagesAsync(5, 1);

        Assert.Equal(data, read[..4]);
    }

    [Fact]
    public async Task Fails_fast_for_unknown_tags()
    {
        var fake = new FakeNfcTag(
            new NfcUid(new byte[] { 1, 2, 3, 4 }),
            NfcTechnology.NfcA,
            _ => new byte[] { 0x00 });

        var connected = await Ntag21xTag.TryConnectAsync(fake);

        Assert.Null(connected);
        await Assert.ThrowsAnyAsync<NfcException>(() => Ntag21xTag.ConnectAsync(fake));
    }

    [Fact]
    public void Profiles_are_page_aligned_and_consistent()
    {
        foreach (var variant in new[]
                 {
                     Ntag21xVariant.Ntag213, Ntag21xVariant.Ntag215, Ntag21xVariant.Ntag216,
                 })
        {
            var profile = Ntag21xProfile.For(variant);
            Assert.Equal(0, profile.UserMemorySize % 4);
            Assert.True(profile.ConfigPage < profile.TotalPages);
            Assert.True(profile.DynamicLockPage < profile.ConfigPage);
        }
    }
}
