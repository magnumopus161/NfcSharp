using NfcSharp.Ndef;

namespace NfcSharp.Ndef.Tests;

public class NdefTlvTests
{
    [Fact]
    public void Encodes_short_message_with_terminator_and_padding()
    {
        var encoded = NdefTlvCodec.Encode(NdefMessage.FromText("hello"), 64);

        Assert.Equal(64, encoded.Length);
        Assert.Equal(NdefTlv.Ndef, encoded[0]);
        Assert.Equal(12, encoded[1]);
        Assert.Equal(NdefTlv.Terminator, encoded[14]);
        Assert.All(encoded[15..], b => Assert.Equal(0x00, b));
    }

    [Fact]
    public void Reads_back_encoded_message()
    {
        var message = NdefMessage.FromUri("https://www.example.com/nfc");

        var encoded = NdefTlvCodec.Encode(message, 128);

        Assert.True(NdefTlvCodec.TryRead(encoded, out var parsed, out var info));
        Assert.Equal(message, parsed);
        Assert.Equal(2, info.MessageOffset);
        Assert.True(info.HasTerminator);
    }

    [Fact]
    public void Uses_three_byte_length_for_large_messages()
    {
        var payload = Enumerable.Repeat((byte)0x11, 300).ToArray();
        var message = new NdefMessage(NdefRecord.CreateUnknown(new byte[] { 0x58 }, payload));

        var encoded = NdefTlvCodec.Encode(message, 400);

        Assert.Equal(NdefTlv.Ndef, encoded[0]);
        Assert.Equal(0xFF, encoded[1]);
        Assert.Equal((message.ToByteArray().Length >> 8) & 0xFF, encoded[2]);
        Assert.Equal(message.ToByteArray().Length & 0xFF, encoded[3]);
    }

    [Fact]
    public void Empty_container_roundtrips_as_null_message()
    {
        var encoded = NdefTlvCodec.Encode(null, 16);

        Assert.True(NdefTlvCodec.TryRead(encoded, out var message, out var info));
        Assert.Null(message);
        Assert.Equal(0, info.MessageLength);
    }

    [Fact]
    public void Throws_when_capacity_is_too_small()
    {
        var message = NdefMessage.FromText(new string('x', 200));

        Assert.Throws<NfcProtocolException>(() => NdefTlvCodec.Encode(message, 32));
    }

    [Fact]
    public void Skips_null_and_proprietary_tlvs()
    {
        byte[] memory =
        [
            0x00, 0x00,
            0xFD, 0x02, 0xAA, 0xBB,
            0x03, 0x03, 0xD0, 0x00, 0x00,
            0xFE,
        ];

        Assert.True(NdefTlvCodec.TryRead(memory, out var message, out _));
        Assert.NotNull(message);
        Assert.True(message!.Records[0].IsEmpty);
    }

    [Fact]
    public void Returns_false_when_no_ndef_tlv_exists()
    {
        byte[] memory = [0x00, 0xFD, 0x01, 0x42, 0xFE];

        Assert.False(NdefTlvCodec.TryRead(memory, out var message, out _));
        Assert.Null(message);
    }

    [Fact]
    public void Capability_container_roundtrips()
    {
        var container = NdefCapabilityContainer.Create(144);

        var bytes = container.ToByteArray();

        Assert.Equal(new byte[] { 0xE1, 0x10, 0x12, 0x00 }, bytes);
        Assert.True(NdefCapabilityContainer.TryParse(bytes, out var parsed));
        Assert.Equal(144, parsed.Capacity);
        Assert.True(parsed.IsWritable);
    }

    [Fact]
    public void Capability_container_detects_read_only()
    {
        var bytes = NdefCapabilityContainer.Create(888, writable: false).ToByteArray();

        Assert.Equal(0x0F, bytes[3]);
        Assert.True(NdefCapabilityContainer.TryParse(bytes, out var parsed));
        Assert.False(parsed.IsWritable);
        Assert.Equal(888, parsed.Capacity);
    }

    [Fact]
    public void Capability_container_rejects_bad_magic()
    {
        Assert.False(NdefCapabilityContainer.TryParse(new byte[] { 0x00, 0x10, 0x12, 0x00 }, out _));
    }

    [Fact]
    public void Encode_rejects_messages_over_tlv_limit()
    {
        var payload = new byte[NdefTlvCodec.MaxMessageLength + 1];
        var message = new NdefMessage(NdefRecord.CreateUnknown([0x58], payload));

        Assert.Throws<NfcProtocolException>(() => NdefTlvCodec.Encode(message, 70000));
    }

    [Theory]
    [InlineData("03")]
    [InlineData("03FF00")]
    [InlineData("03FFFF")]
    [InlineData("03100102")]
    public void TryRead_throws_on_truncated_or_invalid_ndef_tlv(string hex)
    {
        var bytes = Hex.Decode(hex);

        Assert.Throws<NfcProtocolException>(() => NdefTlvCodec.TryRead(bytes, out _, out _));
    }

    [Fact]
    public void Capability_container_checks_low_nibble_and_validates_capacity_multiple_of_8()
    {
        Assert.True(NdefCapabilityContainer.TryParse([0xE1, 0x10, 0x12, 0x80], out var writable));
        Assert.True(writable.IsWritable);

        Assert.True(NdefCapabilityContainer.TryParse([0xE1, 0x10, 0x12, 0x8F], out var readOnly));
        Assert.False(readOnly.IsWritable);

        var invalid = new NdefCapabilityContainer { Version = 0x10, Capacity = 100, IsWritable = true };
        Assert.Throws<InvalidOperationException>(() => invalid.ToByteArray());
    }
}
