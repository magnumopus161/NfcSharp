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

    /// <summary>Serializes a message into an unchunked NDEF message.</summary>
    public static byte[] Encode(NdefMessage message) => EncodeCore(message, maxChunkPayloadSize: null);

    /// <summary>Serializes a message, splitting payloads larger than <paramref name="maxChunkPayloadSize"/>.</summary>
    /// <param name="message">The message to serialize.</param>
    /// <param name="maxChunkPayloadSize">Maximum payload bytes in each chunk; must be positive.</param>
    public static byte[] Encode(NdefMessage message, int maxChunkPayloadSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxChunkPayloadSize);
        return EncodeCore(message, maxChunkPayloadSize);
    }

    private static byte[] EncodeCore(NdefMessage message, int? maxChunkPayloadSize)
    {
        ArgumentNullException.ThrowIfNull(message);

        var writer = new ArrayBufferWriter<byte>(EstimateSize(message));
        for (int i = 0; i < message.Records.Count; i++)
        {
            var record = message.Records[i];
            if (maxChunkPayloadSize is not int chunkSize || record.Payload.Length <= chunkSize)
            {
                EncodeRecord(record, i == 0, i == message.Records.Count - 1, writer);
                continue;
            }

            var payload = record.Payload.Span;
            int offset = 0;
            bool firstChunk = true;
            while (offset < payload.Length)
            {
                int length = Math.Min(chunkSize, payload.Length - offset);
                bool finalChunk = offset + length == payload.Length;
                EncodeChunk(
                    record,
                    payload.Slice(offset, length),
                    firstChunk,
                    finalChunk,
                    messageBegin: i == 0 && firstChunk,
                    messageEnd: i == message.Records.Count - 1 && finalChunk,
                    writer);
                offset += length;
                firstChunk = false;
            }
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
        MemoryStream? chunkPayload = null;

        try
        {
            while (offset < data.Length && !sawMessageEnd)
            {
                byte flags = data[offset++];
                var tnf = (NdefTnf)(flags & FlagTnfMask);
                bool isShort = (flags & FlagShortRecord) != 0;
                bool hasId = (flags & FlagIdLength) != 0;
                bool isChunked = (flags & FlagChunk) != 0;
                bool isMessageBegin = (flags & FlagMessageBegin) != 0;
                bool isMessageEnd = (flags & FlagMessageEnd) != 0;

                if (isMessageBegin != (records.Count == 0 && !chunkActive))
                {
                    throw new NfcProtocolException("NDEF message-begin flag is invalid for this record.");
                }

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

                long required = (long)typeLength + idLength + payloadLength;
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

                if (chunkActive)
                {
                    if (tnf != NdefTnf.Unchanged || typeLength != 0 || hasId || isMessageBegin)
                    {
                        throw new NfcProtocolException(
                            "Continuation chunks must use TNF Unchanged and omit type, id, and message-begin.");
                    }

                    chunkPayload!.Write(payload);
                    if (!isChunked)
                    {
                        CompleteChunkedRecord(records, chunkTnf, chunkType, chunkId, chunkPayload);
                        chunkPayload = null;
                        chunkActive = false;
                    }
                }
                else if (isChunked)
                {
                    if (tnf == NdefTnf.Unchanged)
                    {
                        throw new NfcProtocolException("The first chunk cannot use TNF Unchanged.");
                    }

                    if (tnf == NdefTnf.Empty)
                    {
                        throw new NfcProtocolException("Empty NDEF records cannot be chunked.");
                    }

                    if (tnf is NdefTnf.WellKnown or NdefTnf.MediaType or NdefTnf.AbsoluteUri or NdefTnf.ExternalType
                        && typeLength == 0)
                    {
                        throw new NfcProtocolException($"TNF {tnf} requires a non-empty type.");
                    }

                    chunkActive = true;
                    chunkTnf = tnf;
                    chunkType = type.ToArray();
                    chunkId = id.ToArray();
                    chunkPayload = new MemoryStream();
                    chunkPayload.Write(payload);
                }
                else
                {
                    if (tnf == NdefTnf.Unchanged)
                    {
                        throw new NfcProtocolException("TNF Unchanged outside a chunked record.");
                    }

                    if (tnf == NdefTnf.Empty && hasId)
                    {
                        throw new NfcProtocolException("An empty NDEF record cannot carry an id flag.");
                    }

                    records.Add(CreateDecodedRecord(tnf, type.ToArray(), payload.ToArray(), id.ToArray()));
                }

                if (isMessageEnd && (isChunked || chunkActive))
                {
                    throw new NfcProtocolException("NDEF message ends inside a chunked record.");
                }

                sawMessageEnd = isMessageEnd;
            }
        }
        finally
        {
            chunkPayload?.Dispose();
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

    private static void CompleteChunkedRecord(
        List<NdefRecord> records,
        NdefTnf tnf,
        byte[] type,
        byte[] id,
        MemoryStream payload)
    {
        records.Add(CreateDecodedRecord(tnf, type, payload.ToArray(), id));
        payload.Dispose();
    }

    private static NdefRecord CreateDecodedRecord(
        NdefTnf tnf,
        byte[] type,
        byte[] payload,
        byte[] id)
    {
        try
        {
            return new NdefRecord(tnf, type, payload, id);
        }
        catch (ArgumentException exception)
        {
            throw new NfcProtocolException(exception.Message, exception);
        }
    }

    private static void EncodeChunk(
        NdefRecord record,
        ReadOnlySpan<byte> payload,
        bool firstChunk,
        bool finalChunk,
        bool messageBegin,
        bool messageEnd,
        ArrayBufferWriter<byte> writer)
    {
        var type = firstChunk ? record.Type.Span : ReadOnlySpan<byte>.Empty;
        var id = firstChunk ? record.Id.Span : ReadOnlySpan<byte>.Empty;
        var tnf = firstChunk ? record.Tnf : NdefTnf.Unchanged;
        WriteRecord(tnf, type, id, payload, messageBegin, messageEnd, chunked: !finalChunk, writer);
    }

    private static void EncodeRecord(
        NdefRecord record,
        bool messageBegin,
        bool messageEnd,
        ArrayBufferWriter<byte> writer)
    {
        WriteRecord(record.Tnf, record.Type.Span, record.Id.Span, record.Payload.Span,
            messageBegin, messageEnd, chunked: false, writer);
    }

    private static void WriteRecord(
        NdefTnf tnf,
        ReadOnlySpan<byte> type,
        ReadOnlySpan<byte> id,
        ReadOnlySpan<byte> payload,
        bool messageBegin,
        bool messageEnd,
        bool chunked,
        ArrayBufferWriter<byte> writer)
    {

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

        var flags = (byte)tnf;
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

        if (chunked)
        {
            flags |= FlagChunk;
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
            var payloadLength = record.Payload.Length;
            var headerSize = 2 + (payloadLength <= byte.MaxValue ? 1 : 4);
            if (!record.Id.IsEmpty)
            {
                headerSize++;
            }

            size += headerSize + record.Type.Length + record.Id.Length + payloadLength;
        }

        return size;
    }
}
