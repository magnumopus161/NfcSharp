# 0004 — Messages, the binary codec and fluent builders

> Commit: `feat(ndef): add messages, the binary codec and fluent builders`
> Scope: `NdefMessage`, `NdefMessageCodec`, `NdefMessageBuilder`, `NdefRecordBuilder`.

## `NdefMessage`

[`NdefMessage.cs`](../../src/NfcSharp.Ndef/NdefMessage.cs) is an immutable, ordered
list of records. The constructor copies the sequence into a private `NdefRecord[]`
and rejects an empty or null-containing list: the NDEF format does not define a
zero-record message. `Records` exposes only `IReadOnlyList<NdefRecord>`.

Convenience factories (`FromText`, `FromUri`) and the codec entry points
(`ToByteArray`, `Parse`, `TryParse`) keep the common cases to one line. `TryParse`
returns `false` for any `NfcException` instead of throwing, which is what callers
want when the bytes came from an unknown tag. Equality compares records in order.

## The binary format

NDEF 1.0 wraps every record in a header:

```
bit    7     6     5     4     3     2..0
      MB    ME    CF    SR    IL    TNF
```

| Flag | Mask | Meaning |
| --- | --- | --- |
| MB (message begin) | `0x80` | first record of the message |
| ME (message end) | `0x40` | last record of the message |
| CF (chunk flag) | `0x20` | more chunks follow |
| SR (short record) | `0x10` | payload length is one byte, not four |
| IL (id length) | `0x08` | an id-length byte is present |
| TNF | `0x07` | type name format |

After the flags: `TYPE_LENGTH` (1 byte), `PAYLOAD_LENGTH` (1 byte when SR, otherwise
4 bytes big-endian), an optional `ID_LENGTH` (1 byte), then the type, id and payload.

## Encoding

[`NdefMessageCodec.Encode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs) walks the
records and asks `EncodeRecord` to write each one into an `ArrayBufferWriter<byte>`:

- MB is set on the first record, ME on the last;
- SR is set when the payload is at most 255 bytes;
- IL is set only when the id is non-empty;
- the type and id lengths are checked against the one-byte fields first, so an
  unencodable record fails with `NfcProtocolException` instead of being truncated.

For the single text record `"hello"` in English the result is:

```
D1 01 08 54 02 65 6E 68 65 6C 6C 6F
│  │  │  │  │  └── "en"
│  │  │  │  └───── language length 2
│  │  │  └──────── type "T"
│  │  └─────────── payload length 8
│  └────────────── type length 1
└───────────────── MB|ME|SR|TNF=1
```

An empty record is `D0 00 00`.

## Decoding and chunking

`Decode` is intentionally strict, because malformed NDEF bytes usually mean a bad
tag or a bad writer, not a recoverable condition. It rejects:

- an empty buffer, a truncated header, length or id field;
- a payload/type/id combination that claims more bytes than remain;
- TNF `Reserved` (`0x07`);
- TNF `Unchanged` outside a chunk;
- a message that ends before the chunked record is complete;
- a missing ME flag, or trailing bytes after ME;
- a message with no records.

Chunking is reassembled in one pass. The first chunk carries the real TNF, type and
id and appends its payload to a buffer. Continuation chunks must use TNF `Unchanged`;
the final continuation has CF clear, at which point the accumulated payload becomes
one `NdefRecord`. A message cannot end inside a chunked record.

## Fluent builders

[`NdefBuilders.cs`](../../src/NfcSharp.Ndef/NdefBuilders.cs) adds two builders:

- `NdefMessageBuilder` accumulates records and returns `this` from every `Add…`
  method. `Build()` passes the list to `NdefMessage`, which takes a snapshot, so a
  builder can be reused without changing messages already produced.
- `NdefRecordBuilder` sets TNF, type, id and payload incrementally, then delegates
  validation to the `NdefRecord` constructor in `Build()`.

Validation happens where the value is introduced, not at `Build()`: `AddText` calls
`NdefRecord.CreateText` immediately, so a 64-character language code throws at that
line and never enters the accumulator. `Records` returns a copy, so a caller cannot
mutate the builder through a read-only view.

## Tests

[`NdefMessageCodecTests.cs`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs)
pins the canonical bytes above, UTF-8 and UTF-16 text round-trips, long records
(4-byte length), ids, empty records, chunk reassembly and the rejection paths.
[`NdefBuilderTests.cs`](../../tests/NfcSharp.Ndef.Tests/NdefBuilderTests.cs) covers
ordering, equivalence with the factories, snapshotting, builder reuse, early
validation and immutability of the buffers.

## References

| Reference | Used for |
| --- | --- |
| [NFC Forum, NDEF 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf) | header flags, lengths, chunking rules |
| [NFC Forum specifications](https://nfc-forum.org/build/specifications) | official index (member download) |
| [`ArrayBufferWriter<T>`](https://learn.microsoft.com/dotnet/api/system.buffers.arraybufferwriter-1) | single-allocation encoding |
| [`BinaryPrimitives`](https://learn.microsoft.com/dotnet/api/system.buffers.binary.binaryprimitives) | big-endian length fields |

## How to review it

1. Compare the flag masks with the NDEF header diagram.
2. Confirm SR/IL are derived from the payload and id, never stored.
3. Confirm chunk reassembly rejects `Unchanged` outside a chunk.
4. Run `dotnet test tests/NfcSharp.Ndef.Tests`.

The next commit moves from bytes in memory to bytes on a tag: the Type 2 capability
container and NDEF TLV.
