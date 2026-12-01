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

    [Theory]
    [InlineData("313233343536373839", Crc16.CheckValueA)]
    [InlineData("0000", (ushort)0x1EA0)]
    [InlineData("1234", (ushort)0xCF26)]
    [InlineData("3000", (ushort)0xA802)]
    public void Computes_iso14443a_crc_a_vectors(string hex, ushort expected)
    {
        Assert.Equal(expected, Crc16.ComputeA(Hex.Decode(hex)));
    }

    [Fact]
    public void WithCrcA_and_TryStripA_roundtrip_and_reject_corruption()
    {
        var data = new byte[] { 0x30, 0x00 };

        var frame = Crc16.WithCrcA(data);

        Assert.Equal(4, frame.Length);
        Assert.True(Crc16.ValidateA(frame));
        Assert.True(Crc16.TryStripA(frame, out var payload));
        Assert.Equal(data, payload.ToArray());

        frame[1] ^= 0x01;
        Assert.False(Crc16.ValidateA(frame));
        Assert.False(Crc16.TryStripA(frame, out _));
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

    [Fact]
    public void Rejects_zero_expected_length()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ApduCommand(0x00, 0xA4, 0x04, 0x00, expectedLength: 0));
    }

    [Fact]
    public void Describes_61xx_more_data_and_unknown_0061()
    {
        Assert.Equal("more data available", Iso7816Status.Describe(0x6110));
        Assert.Equal("unknown status", Iso7816Status.Describe(0x0061));
    }
}

public class Iso14443ATests
{
    [Theory]
    [InlineData(0x40, false, true)]
    [InlineData(0x60, true, true)]
    [InlineData(0x20, true, false)]
    [InlineData(0x18, false, false)]
    [InlineData(0x10, false, false)]
    [InlineData(0x24, false, false)]
    [InlineData(0x44, false, false)]
    public void Checks_sak_compliance_bits_and_cascade_bit(byte sak, bool expectedIsoDep, bool expectedNfcDep)
    {
        Assert.Equal(expectedIsoDep, Iso14443A.IsIsoDepCompliant(sak));
        Assert.Equal(expectedNfcDep, Iso14443A.IsNfcCompliant(sak));
    }
}

public class Iso15693Tests
{
    [Fact]
    public void Builds_frame_with_crc()
    {
        var frame = Iso15693Frame.Build(Iso15693RequestFlags.HighDataRate, Iso15693Commands.GetSystemInformation);

        Assert.Equal(4, frame.Length);
        Assert.Equal(0x02, frame[0]); // high data rate, per ISO/IEC 15693-3
        Assert.Equal(0x2B, frame[1]);
        Assert.True(Crc16.Validate(frame));
    }

    [Fact]
    public void Builds_addressed_frame_without_uid_crc8()
    {
        var uid = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08 };

        var frame = Iso15693Frame.BuildAddressed(
            Iso15693RequestFlags.HighDataRate, Iso15693Commands.ReadSingleBlock, uid, new byte[] { 0x04 });

        Assert.Equal(13, frame.Length);
        Assert.Equal((byte)(Iso15693RequestFlags.HighDataRate | Iso15693RequestFlags.Addressed), frame[0]);
        Assert.Equal(uid, frame.AsSpan(2, 8).ToArray());
        Assert.Equal(0x04, frame[10]);
        Assert.True(Crc16.Validate(frame));
    }

    [Fact]
    public void Parses_system_information()
    {
        var payload = new List<byte>
        {
            0x00,                   // response flags
            0x07,                   // DSFID + AFI + memory size
            0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, // UID
            0x00,                   // DSFID
            0x00,                   // AFI
            0x23,                   // block count - 1 => 36 blocks
            0xE3,                   // RFU upper 3 bits + (block size - 1) => 4 bytes
        };

        var frame = Crc16.WithCrc(payload.ToArray());

        var info = Iso15693SystemInformation.Parse(frame);

        Assert.Equal(4, info.BlockSize);
        Assert.Equal(36, info.BlockCount);
        Assert.Equal(144, info.MemorySize);
        Assert.Equal(new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08 }, info.Uid.Span.ToArray());
    }

    [Fact]
    public void Parses_system_information_error_response_with_error_code()
    {
        var frame = Crc16.WithCrc(new byte[] { 0x01, 0x0F });

        var exception = Assert.Throws<NfcProtocolException>(() => Iso15693SystemInformation.Parse(frame));
        Assert.Contains("0F", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_response_with_error_flag()
    {
        var payload = new byte[] { 0x01, 0x0F };
        var frame = Crc16.WithCrc(payload);

        var exception = Assert.Throws<NfcProtocolException>(
            () => Iso15693Frame.ReadResponseFlags(payload, out _));
        Assert.Contains("0F", exception.Message, StringComparison.OrdinalIgnoreCase);

        Assert.True(Crc16.Validate(frame));
    }

    [Fact]
    public void Rejects_corrupted_response()
    {
        var frame = Crc16.WithCrc(new byte[] { 0x00, 0x07, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x23, 0x03 });
        frame[^1] ^= 0x01;

        Assert.Throws<NfcProtocolException>(() => Iso15693SystemInformation.Parse(frame));
    }
}
