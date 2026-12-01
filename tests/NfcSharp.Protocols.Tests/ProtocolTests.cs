using System.Text;
using NfcSharp.Protocols;

namespace NfcSharp.Protocols.Tests;

public class Crc16Tests
{
    [Fact]
    public void Matches_the_crc16_x25_check_value()
    {
        var data = Encoding.ASCII.GetBytes("123456789");

        Assert.Equal(Crc16.CheckValue, Crc16.Compute(data));
    }

    [Fact]
    public void Append_writes_little_endian_crc_and_validates()
    {
        var data = new byte[] { 0x52, 0x00 };

        var frame = Crc16.WithCrc(data);

        Assert.Equal(4, frame.Length);
        Assert.True(Crc16.Validate(frame));
        Assert.True(Crc16.TryStrip(frame, out var payload));
        Assert.Equal(data, payload.ToArray());
    }

    [Fact]
    public void Validate_rejects_corrupted_frames()
    {
        var frame = Crc16.WithCrc(new byte[] { 0x30, 0x04 });
        frame[0] ^= 0xFF;

        Assert.False(Crc16.Validate(frame));
    }
}

public class ApduTests
{
    [Fact]
    public void Encodes_case_1()
    {
        var apdu = new ApduCommand(0x00, 0xA4, 0x04, 0x00);

        Assert.Equal(new byte[] { 0x00, 0xA4, 0x04, 0x00 }, apdu.ToByteArray());
    }

    [Fact]
    public void Encodes_case_2_with_256_as_zero()
    {
        var apdu = new ApduCommand(0x00, 0xB0, 0x00, 0x00, expectedLength: 256);

        Assert.Equal(new byte[] { 0x00, 0xB0, 0x00, 0x00, 0x00 }, apdu.ToByteArray());
    }

    [Fact]
    public void Encodes_case_3()
    {
        var apdu = new ApduCommand(0x00, 0xD6, 0x00, 0x00, new byte[] { 0x11, 0x22 });

        Assert.Equal(new byte[] { 0x00, 0xD6, 0x00, 0x00, 0x02, 0x11, 0x22 }, apdu.ToByteArray());
    }

    [Fact]
    public void Encodes_case_4()
    {
        var apdu = new ApduCommand(0x00, 0xD6, 0x00, 0x00, new byte[] { 0x11, 0x22 }, 4);

        Assert.Equal(new byte[] { 0x00, 0xD6, 0x00, 0x00, 0x02, 0x11, 0x22, 0x04 }, apdu.ToByteArray());
    }

    [Fact]
    public void Parses_response_and_status_word()
    {
        var response = ApduResponse.Parse(new byte[] { 0x01, 0x02, 0x90, 0x00 });

        Assert.True(response.IsSuccess);
        Assert.Equal(0x9000, response.StatusWord);
        Assert.Equal(new byte[] { 0x01, 0x02 }, response.Data.ToArray());
    }

    [Fact]
    public void Detects_61xx_more_data()
    {
        var response = ApduResponse.Parse(new byte[] { 0x61, 0x10 });

        Assert.True(response.HasMoreData);
        Assert.Equal(0x10, response.RemainingBytes);
        Assert.False(response.IsSuccess);
    }

    [Fact]
    public void ThrowIfFailed_reports_status_word()
    {
        var response = ApduResponse.Parse(new byte[] { 0x6A, 0x82 });

        var exception = Assert.Throws<NfcProtocolException>(() => response.ThrowIfFailed("SELECT"));
        Assert.Contains("6A82", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SELECT", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_short_response()
    {
        Assert.Throws<NfcProtocolException>(() => ApduResponse.Parse(new byte[] { 0x90 }));
    }
}
