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

    [Fact]
    public void Text_parse_rejects_invalid_utf8_odd_utf16_rfu_and_non_ascii_language()
    {
        var invalidUtf8 = new NdefRecord(NdefTnf.WellKnown, Encoding.ASCII.GetBytes("T"), [0x02, (byte)'e', (byte)'n', 0xFF, 0xFE]);
        var oddUtf16 = new NdefRecord(NdefTnf.WellKnown, Encoding.ASCII.GetBytes("T"), [0x82, (byte)'e', (byte)'n', 0x00]);
        var rfuSet = new NdefRecord(NdefTnf.WellKnown, Encoding.ASCII.GetBytes("T"), [0x42, (byte)'e', (byte)'n', (byte)'x']);
        var nonAsciiLang = new NdefRecord(NdefTnf.WellKnown, Encoding.ASCII.GetBytes("T"), [0x02, 0x80, (byte)'n', (byte)'x']);

        Assert.False(TextRecord.TryParse(invalidUtf8, out _));
        Assert.False(TextRecord.TryParse(oddUtf16, out _));
        Assert.False(TextRecord.TryParse(rfuSet, out _));
        Assert.False(TextRecord.TryParse(nonAsciiLang, out _));
    }

    [Fact]
    public void Text_parse_handles_utf16_be_and_le_boms()
    {
        byte[] beWithBom = [0x82, (byte)'e', (byte)'n', 0xFE, 0xFF, 0x00, (byte)'A', 0x00, (byte)'B'];
        byte[] leWithBom = [0x82, (byte)'e', (byte)'n', 0xFF, 0xFE, (byte)'A', 0x00, (byte)'B', 0x00];

        Assert.True(TextRecord.TryParse(new NdefRecord(NdefTnf.WellKnown, Encoding.ASCII.GetBytes("T"), beWithBom), out var beText));
        Assert.True(TextRecord.TryParse(new NdefRecord(NdefTnf.WellKnown, Encoding.ASCII.GetBytes("T"), leWithBom), out var leText));

        Assert.Equal("AB", beText!.Text);
        Assert.Equal("AB", leText!.Text);
    }

    [Fact]
    public void Uri_parse_rejects_invalid_utf8()
    {
        var invalidUri = new NdefRecord(NdefTnf.WellKnown, Encoding.ASCII.GetBytes("U"), [0x04, 0xFF, 0xFE]);

        Assert.False(UriRecord.TryParse(invalidUri, out _));
    }

    [Fact]
    public void NdefRecord_validates_tnf_type_length_ascii_and_well_known_type()
    {
        Assert.Throws<ArgumentException>(() => new NdefRecord(NdefTnf.Unchanged));
        Assert.Throws<ArgumentException>(() => new NdefRecord((NdefTnf)0x80));
        Assert.Throws<ArgumentException>(() => new NdefRecord(NdefTnf.Unknown, new byte[256]));
        Assert.Throws<ArgumentException>(() => NdefRecord.CreateMime("text/plain\u00E9", []));
        Assert.Throws<ArgumentException>(() => NdefRecord.CreateExternal("com.ex\u00E9:thing", []));
        Assert.Throws<ArgumentException>(() => NdefRecord.CreateAbsoluteUri("https://ex\u00E9.com", []));

        var textRecord = NdefRecord.CreateText("hi");
        Assert.Throws<ArgumentNullException>(() => textRecord.IsWellKnownType(null!));
        Assert.False(textRecord.IsWellKnownType("\u0154"));
    }
}
