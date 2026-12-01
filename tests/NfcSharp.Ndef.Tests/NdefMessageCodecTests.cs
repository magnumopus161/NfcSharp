using System.Buffers.Binary;
using System.Text;
using NfcSharp.Ndef;

namespace NfcSharp.Ndef.Tests;

public class NdefMessageCodecTests
{
    [Fact]
    public void Encodes_text_record_to_known_bytes()
    {
        var message = NdefMessage.FromText("hello");

        Assert.Equal(Hex.Decode("D101085402656E68656C6C6F"), message.ToByteArray());
    }

    [Fact]
    public void Roundtrips_text_record()
    {
        var message = new NdefMessage(NdefRecord.CreateText("Xin chào", "vi"));

        var parsed = NdefMessage.Parse(message.ToByteArray());

        Assert.Single(parsed.Records);
        var text = TextRecord.Parse(parsed.Records[0]);
        Assert.Equal("Xin chào", text.Text);
        Assert.Equal("vi", text.Language);
        Assert.False(text.IsUtf16);
    }

    [Fact]
    public void Roundtrips_utf16_text_record()
    {
        var message = new NdefMessage(NdefRecord.CreateText("中文", "zh", utf16: true));

        var parsed = NdefMessage.Parse(message.ToByteArray());

        var text = TextRecord.Parse(parsed.Records[0]);
        Assert.Equal("中文", text.Text);
        Assert.True(text.IsUtf16);
    }

    [Fact]
    public void Uses_long_record_for_payload_over_255_bytes()
    {
        var payload = Enumerable.Repeat((byte)0xAB, 300).ToArray();
        var record = NdefRecord.CreateUnknown([0x58], payload);

        var bytes = new NdefMessage(record).ToByteArray();

        Assert.Equal(0x05, bytes[0] & 0x07);
        Assert.Equal(0, bytes[0] & 0x10);
        Assert.Equal(300u, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(2)));
        Assert.Equal(record, NdefMessage.Parse(bytes).Records[0]);
    }

    [Fact]
    public void Roundtrips_record_id()
    {
        var record = new NdefRecord(
            NdefTnf.ExternalType,
            Encoding.ASCII.GetBytes("com.example:thing"),
            new byte[] { 1, 2, 3 },
            new byte[] { 9, 9 });

        var bytes = new NdefMessage(record).ToByteArray();

        Assert.Equal(0x08, bytes[0] & 0x08);
        Assert.Equal(record, NdefMessage.Parse(bytes).Records[0]);
    }

    [Fact]
    public void Roundtrips_empty_record()
    {
        var message = new NdefMessage(NdefRecord.Empty());

        var bytes = message.ToByteArray();

        Assert.Equal(Hex.Decode("D00000"), bytes);
        Assert.True(NdefMessage.Parse(bytes).Records[0].IsEmpty);
    }

    [Fact]
    public void Reassembles_chunked_records()
    {
        // Unknown type "X" whose payload is split across three chunks.
        byte[] chunked =
        [
            0xB5, 0x01, 0x03, 0x58, 0x01, 0x02, 0x03,
            0x36, 0x00, 0x03, 0x04, 0x05, 0x06,
            0x56, 0x00, 0x02, 0x07, 0x08,
        ];

        var message = NdefMessage.Parse(chunked);

        Assert.Single(message.Records);
        var record = message.Records[0];
        Assert.Equal(NdefTnf.Unknown, record.Tnf);
        Assert.Equal(Encoding.ASCII.GetBytes("X"), record.Type.ToArray());
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, record.Payload.ToArray());
    }

    [Fact]
    public void Rejects_trailing_bytes()
    {
        var bytes = NdefMessage.FromText("hi").ToByteArray().Concat(new byte[] { 0x00 }).ToArray();

        Assert.Throws<NfcProtocolException>(() => NdefMessage.Parse(bytes));
    }

    [Fact]
    public void Rejects_missing_message_end()
    {
        var bytes = NdefMessage.FromText("hi").ToByteArray();
        bytes[0] &= 0xBF;

        Assert.Throws<NfcProtocolException>(() => NdefMessage.Parse(bytes));
    }

    [Theory]
    [InlineData("")]
    [InlineData("80")]
    [InlineData("FFFFFFFF")]
    [InlineData("D101FF54")]
    public void TryParse_returns_false_for_malformed_input(string hex)
    {
        Assert.False(NdefMessage.TryParse(Hex.Decode(hex), out var message));
        Assert.Null(message);
    }

    [Fact]
    public void Encode_rejects_empty_message()
    {
        Assert.Throws<ArgumentException>(() => new NdefMessage([]));
    }

    [Fact]
    public void Message_equality_is_structural()
    {
        var left = NdefMessage.FromUri("https://example.com/a");
        var right = NdefMessage.Parse(left.ToByteArray());

        Assert.Equal(left, right);
    }

    [Fact]
    public void Encodes_and_decodes_chunked_single_record()
    {
        var payload = Enumerable.Range(0, 10).Select(i => (byte)i).ToArray();
        var record = new NdefRecord(
            NdefTnf.ExternalType,
            Encoding.ASCII.GetBytes("com.example:chunk"),
            payload,
            new byte[] { 0x42 });
        var message = new NdefMessage(record);

        var encoded = NdefMessageCodec.Encode(message, maxChunkPayloadSize: 4);

        // First chunk: MB=1, ME=0, CF=1, SR=1, IL=1, TNF=ExternalType (0x04) => 0xBC
        Assert.Equal(0xBC, encoded[0]);
        // Final message parses back to the exact original message
        Assert.Equal(message, NdefMessage.Parse(encoded));
    }

    [Fact]
    public void Encodes_and_decodes_chunked_multi_record_message_with_short_and_long_chunks()
    {
        var first = NdefRecord.CreateText("hello");
        var middlePayload = Enumerable.Range(0, 600).Select(i => (byte)(i & 0xFF)).ToArray();
        var middle = new NdefRecord(NdefTnf.MediaType, Encoding.ASCII.GetBytes("application/octet-stream"), middlePayload, new byte[] { 1, 2 });
        var last = NdefRecord.CreateUri("https://example.com");
        var message = new NdefMessage(first, middle, last);

        var shortChunkEncoded = NdefMessageCodec.Encode(message, maxChunkPayloadSize: 128);
        var longChunkEncoded = NdefMessageCodec.Encode(message, maxChunkPayloadSize: 300);

        Assert.Equal(message, NdefMessage.Parse(shortChunkEncoded));
        Assert.Equal(message, NdefMessage.Parse(longChunkEncoded));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Encode_with_non_positive_chunk_size_throws(int maxChunkPayloadSize)
    {
        var message = NdefMessage.FromText("hello");

        Assert.Throws<ArgumentOutOfRangeException>(() => NdefMessageCodec.Encode(message, maxChunkPayloadSize));
    }

    [Theory]
    [InlineData("B501015801B6000102")] // Continuation chunk has MB set
    [InlineData("B50101580155000102")] // Continuation chunk uses TNF Unknown instead of Unchanged
    [InlineData("B5010158015601015902")] // Continuation chunk carries non-empty Type
    [InlineData("B5010158015E0001010902")] // Continuation chunk carries IL flag and ID
    [InlineData("F501015801")] // ME set on initial chunk (CF=1)
    [InlineData("B50101580176000102")] // ME set on middle chunk with CF=1
    [InlineData("B00000560000")] // Chunked Empty record
    [InlineData("C1017FFFFFFF54")] // Integer overflow in required length calculation
    [InlineData("D10000")] // WellKnown with empty Type
    [InlineData("D0010054")] // Empty with Type
    [InlineData("D0000141")] // Empty with Payload
    [InlineData("D8000000")] // Empty with IL flag
    public void Rejects_malformed_or_overflowing_records_cleanly(string hex)
    {
        var bytes = Hex.Decode(hex);

        Assert.False(NdefMessage.TryParse(bytes, out var parsed));
        Assert.Null(parsed);
        Assert.Throws<NfcProtocolException>(() => NdefMessage.Parse(bytes));
    }
}
