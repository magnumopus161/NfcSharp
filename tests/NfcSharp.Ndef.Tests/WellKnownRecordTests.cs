using System.Text;
using NfcSharp.Ndef;

namespace NfcSharp.Ndef.Tests;

public class WellKnownRecordTests
{
    [Fact]
    public void Text_record_uses_language_length_in_status_byte()
    {
        var record = new TextRecord("hello", "en").ToNdefRecord();

        Assert.Equal(0x02, record.Payload.Span[0]);
        Assert.Equal("en", Encoding.ASCII.GetString(record.Payload.Span.Slice(1, 2)));
    }

    [Fact]
    public void Text_record_limits_language_to_63_bytes()
    {
        var language = new string('a', 64);

        Assert.Throws<ArgumentException>(() => new TextRecord("x", language));
    }

    [Fact]
    public void Text_parse_rejects_non_text_record()
    {
        var record = NdefRecord.CreateUri("https://example.com");

        Assert.False(TextRecord.TryParse(record, out _));
        Assert.Throws<NfcProtocolException>(() => TextRecord.Parse(record));
    }

    [Fact]
    public void Uri_record_compresses_known_prefix()
    {
        var record = new UriRecord("https://www.example.com/path").ToNdefRecord();

        Assert.Equal(0x02, record.Payload.Span[0]);
        Assert.Equal("example.com/path", Encoding.UTF8.GetString(record.Payload.Span[1..]));
    }

    [Fact]
    public void Uri_record_falls_back_to_full_string()
    {
        var record = new UriRecord("geo:48.8584,2.2945").ToNdefRecord();

        Assert.Equal(0x00, record.Payload.Span[0]);
        Assert.Equal("geo:48.8584,2.2945", Encoding.UTF8.GetString(record.Payload.Span[1..]));
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("https://example.com")]
    [InlineData("tel:+84901234567")]
    [InlineData("mailto:someone@example.com")]
    [InlineData("urn:nfc:ext:example.com:thing")]
    public void Uri_record_roundtrips(string uri)
    {
        var record = new UriRecord(uri).ToNdefRecord();

        Assert.True(UriRecord.TryParse(record, out var parsed));
        Assert.Equal(uri, parsed!.Uri);
    }

    [Fact]
    public void Uri_record_rejects_relative_uri()
    {
        Assert.Throws<ArgumentException>(() => new UriRecord("/relative"));
    }

    [Fact]
    public void Mime_record_keeps_media_type()
    {
        var record = NdefRecord.CreateMimeText("{\"a\":1}", "application/json");

        Assert.Equal(NdefTnf.MediaType, record.Tnf);
        Assert.Equal("application/json", Encoding.ASCII.GetString(record.Type.Span));
        Assert.Equal("{\"a\":1}", Encoding.UTF8.GetString(record.Payload.Span));
    }

    [Fact]
    public void External_record_requires_domain_prefix()
    {
        Assert.Throws<ArgumentException>(
            () => NdefRecord.CreateExternal("nodomain", new byte[] { 1 }));

        var record = NdefRecord.CreateExternal("com.example:thing", new byte[] { 1 });
        Assert.Equal(NdefTnf.ExternalType, record.Tnf);
    }
}
