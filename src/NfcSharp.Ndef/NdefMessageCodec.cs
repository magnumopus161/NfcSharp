using System.Buffers;
using System.Buffers.Binary;

namespace NfcSharp.Ndef;

/// <summary>
/// Encoder/decoder for the NFC Forum NDEF binary format (chunking included).
/// </summary>
public static class NdefMessageCodec
{
    private const byte FlagMessageBegin = 0x80;
    private const byte FlagMessageEnd = 0x40;
    private const byte FlagChunk = 0x20;
    private const byte FlagShortRecord = 0x10;
    private const byte FlagIdLength = 0x08;
    private const byte FlagTnfMask = 0x07;

    /// <summary>Serializes a message into a single, unchunked NDEF message.</summary>
    public static byte[] Encode(NdefMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var writer = new ArrayBufferWriter<byte>(EstimateSize(message));
        for (int i = 0; i < message.Records.Count; i++)
        {
            EncodeRecord(
                message.Records[i],
                messageBegin: i == 0,
                messageEnd: i == message.Records.Count - 1,
                writer);
        }

        return writer.WrittenSpan.ToArray();
    }

    /// <summary>Parses an NDEF message, reassembling chunked records.</summary>
    /// <exception cref="NfcProtocolException">The data is not a valid NDEF message.</exception>
    public static NdefMessage Decode(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            throw new NfcProtocolException("NDEF message payload is empty.");
        }

        var records = new List<NdefRecord>();
        int offset = 0;
        bool sawMessageEnd = false;

        // State for a record split across several chunks.
        bool chunkActive = false;
        var chunkTnf = NdefTnf.Unknown;
        byte[] chunkType = [];
        byte[] chunkId = [];
        var chunkPayload = new MemoryStream();

        while (offset < data.Length && !sawMessageEnd)
        {
            byte flags = data[offset++];
            var tnf = (NdefTnf)(flags & FlagTnfMask);
            bool isShort = (flags & FlagShortRecord) != 0;
            bool hasId = (flags & FlagIdLength) != 0;
            bool isChunked = (flags & FlagChunk) != 0;

            if (tnf == NdefTnf.Reserved)
            {
                throw new NfcProtocolException("NDEF record uses reserved TNF 0x07.");
            }

            if (offset >= data.Length)
            {
                throw new NfcProtocolException("Truncated NDEF record header.");
            }

            byte typeLength = data[offset++];

            int payloadLength;
            if (isShort)
            {
                if (offset >= data.Length)
                {
                    throw new NfcProtocolException("Truncated NDEF short record length.");
                }

                payloadLength = data[offset++];
            }
            else
            {
                if (offset + 4 > data.Length)
                {
                    throw new NfcProtocolException("Truncated NDEF record length.");
                }

                uint raw = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
                offset += 4;
                if (raw > int.MaxValue)
                {
                    throw new NfcProtocolException("NDEF payload length does not fit in memory.");
                }

                payloadLength = (int)raw;
            }

            int idLength = 0;
            if (hasId)
            {
                if (offset >= data.Length)
                {
                    throw new NfcProtocolException("Truncated NDEF record id length.");
                }

                idLength = data[offset++];
            }

            var required = typeLength + idLength + payloadLength;
            if (required > data.Length - offset)
            {
                throw new NfcProtocolException(
                    $"NDEF record claims {required} bytes but only {data.Length - offset} remain.");
            }

            var type = data.Slice(offset, typeLength);
            offset += typeLength;
            var id = hasId ? data.Slice(offset, idLength) : default;
            offset += idLength;
            var payload = data.Slice(offset, payloadLength);
            offset += payloadLength;

            if (isChunked)
            {
                if (!chunkActive)
                {
                    chunkActive = true;
                    chunkTnf = tnf;
                    chunkType = type.ToArray();
                    chunkId = id.ToArray();
                    chunkPayload = new MemoryStream();
                }
                else if (tnf != NdefTnf.Unchanged)
                {
                    throw new NfcProtocolException("Continuation chunk must use TNF Unchanged.");
                }

                chunkPayload.Write(payload);
            }
            else if (chunkActive)
            {
                if (tnf != NdefTnf.Unchanged)
                {
                    throw new NfcProtocolException("Final chunk must use TNF Unchanged.");
                }

                chunkPayload.Write(payload);
                records.Add(new NdefRecord(
                    chunkTnf,
                    chunkType,
                    chunkPayload.ToArray(),
                    chunkId));
                chunkActive = false;
                chunkPayload.Dispose();
            }
            else
            {
                if (tnf == NdefTnf.Unchanged)
                {
                    throw new NfcProtocolException("TNF Unchanged outside a chunked record.");
                }

                records.Add(new NdefRecord(tnf, type.ToArray(), payload.ToArray(), id.ToArray()));
            }

            sawMessageEnd = (flags & FlagMessageEnd) != 0;

            if (sawMessageEnd && isChunked)
            {
                throw new NfcProtocolException("NDEF message ends inside a chunked record.");
            }
        }

        if (chunkActive)
        {
            throw new NfcProtocolException("NDEF message ends before the chunked record is complete.");
        }

        if (!sawMessageEnd)
        {
            throw new NfcProtocolException("NDEF message is missing the message-end flag.");
        }

        if (offset != data.Length)
        {
            throw new NfcProtocolException($"{data.Length - offset} trailing byte(s) after the NDEF message end.");
        }

        if (records.Count == 0)
        {
            throw new NfcProtocolException("NDEF message contains no records.");
        }

        return new NdefMessage(records);
    }

    private static void EncodeRecord(
        NdefRecord record,
        bool messageBegin,
        bool messageEnd,
        ArrayBufferWriter<byte> writer)
    {
        var payload = record.Payload.Span;
        var type = record.Type.Span;
        var id = record.Id.Span;

        if (type.Length > byte.MaxValue)
        {
            throw new NfcProtocolException("NDEF record type exceeds 255 bytes.");
        }

        if (id.Length > NdefRecord.MaxIdLength)
        {
            throw new NfcProtocolException("NDEF record id exceeds 255 bytes.");
        }

        var isShort = payload.Length <= byte.MaxValue;
        var hasId = id.Length > 0;

        var flags = (byte)record.Tnf;
        if (messageBegin)
        {
            flags |= FlagMessageBegin;
        }

        if (messageEnd)
        {
            flags |= FlagMessageEnd;
        }

        if (isShort)
        {
            flags |= FlagShortRecord;
        }

        if (hasId)
        {
            flags |= FlagIdLength;
        }

        var headerSize = 1 + 1 + (isShort ? 1 : 4) + (hasId ? 1 : 0);
        var span = writer.GetSpan(headerSize + type.Length + id.Length + payload.Length);
        var position = 0;

        span[position++] = flags;
        span[position++] = (byte)type.Length;
        if (isShort)
        {
            span[position++] = (byte)payload.Length;
        }
        else
        {
            BinaryPrimitives.WriteUInt32BigEndian(span[position..], (uint)payload.Length);
            position += 4;
        }

        if (hasId)
        {
            span[position++] = (byte)id.Length;
        }

        type.CopyTo(span[position..]);
        position += type.Length;
        id.CopyTo(span[position..]);
        position += id.Length;
        payload.CopyTo(span[position..]);
        position += payload.Length;

        writer.Advance(position);
    }

    private static int EstimateSize(NdefMessage message)
    {
        int size = 0;
        foreach (var record in message.Records)
        {
            size += 3 + record.Type.Length + record.Id.Length + record.Payload.Length + 3;
        }

        return size;
    }
}
