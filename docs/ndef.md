# NDEF

`NfcSharp.Ndef` implements the [NFC Forum NDEF 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf)
message format, the [Text](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_Text_1.0.pdf)
and [URI](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_URI_1.0.pdf)
well-known records, and the [Type 2](https://nfc-forum.org/specification/) storage
container (capability container + NDEF TLV).

Everything on this page is pure computation: no scanner, no permissions, no hardware.

## Object model

```
NdefMessage   ordered, non-empty list of records; value equality
└─ NdefRecord  TNF + type + optional id + opaque payload
   ├─ TextRecord  well-known "T" helper (parse/create)
   └─ UriRecord   well-known "U" helper (parse/create, prefix compression)
```

`NdefMessage` rejects empty collections and `null` elements. `NdefRecord` validates
the TNF/type combinations up front, so an invalid message cannot be constructed:

| TNF | Requires a type | Notes |
| --- | --- | --- |
| `Empty` (0x00) | must have no type, id or payload | `NdefRecord.Empty()` |
| `WellKnown` (0x01) | yes | `T`, `U`, `Sp`, … |
| `MediaType` (0x02) | yes | [RFC 2046](https://datatracker.ietf.org/doc/html/rfc2046), e.g. `application/json` |
| `AbsoluteUri` (0x03) | yes | [RFC 3986](https://datatracker.ietf.org/doc/html/rfc3986) |
| `ExternalType` (0x04) | yes, `domain:type` | e.g. `com.example:product` |
| `Unknown` (0x05) | optional | payload kept opaque |
| `Unchanged` (0x06) | — | only valid inside a chunked record |
| `Reserved` (0x07) | — | rejected |

## Creating messages

```csharp
using NfcSharp.Ndef;

// Convenience factories
NdefMessage text = NdefMessage.FromText("Xin chào", "vi");
NdefMessage uri  = NdefMessage.FromUri("https://example.com/nfc");

// Arbitrary records
var message = new NdefMessage(
    NdefRecord.CreateText("first", "en"),
    NdefRecord.CreateUri("https://example.com"),
    NdefRecord.CreateMimeText("""{"n":1}""", "application/json"),
    NdefRecord.CreateMime("application/octet-stream", new byte[] { 1, 2, 3 }),
    NdefRecord.CreateExternal("com.example:product", new byte[] { 0x01 }),
    NdefRecord.CreateAbsoluteUri("https://example.com/type", new byte[] { 0x02 }),
    NdefRecord.CreateUnknown(new byte[] { 0x58 }, new byte[] { 0xAA }));

byte[] bytes = message.ToByteArray();
```

Record types (`NdefRecord.MaxTypeLength`) and record ids (`NdefRecord.MaxIdLength`) are
both validated in the `NdefRecord` constructor and limited to 255 bytes.

### Fluent construction

`NdefMessageBuilder` accumulates records and produces an immutable message:

```csharp
NdefMessage message = new NdefMessageBuilder()
    .AddText("Xin chào", "vi")
    .AddUri("https://example.com/nfc")
    .AddMimeText("""{"n":1}""", "application/json")
    .Add(NdefRecord.Empty())
    .Build();
```

Every `Add…` call returns the same builder, so calls chain. The builder is a mutable
accumulator; `Build()` creates a message that later builder changes cannot affect.
Invalid records throw at the step that adds them, not at `Build()`.

For records whose TNF, type, id and payload are discovered incrementally, use
`NdefRecordBuilder`:

```csharp
NdefRecord record = new NdefRecordBuilder()
    .WithTnf(NdefTnf.ExternalType)
    .WithType("com.example:product")
    .WithId(new byte[] { 0x01 })
    .WithPayload(payload)
    .Build();
```

### Immutability

`NdefRecord` and `NdefMessage` are immutable after construction:

- `Type`, `Id` and `Payload` are `ReadOnlyMemory<byte>`; `NdefMessage.Records` is an
  `IReadOnlyList<NdefRecord>`.
- Constructors copy the buffers you pass, so mutating your array afterwards does not
  change the record.
- Equality is structural, which makes round-trips easy to assert.

Prefer `NdefMessage.FromText`/`FromUri` for one-record messages, factories or
`NdefRecordBuilder` for a single record, and `NdefMessageBuilder` when several records
are assembled step by step.

## Encoding

`NdefMessageCodec.Encode` writes one unchunked record per `NdefRecord`, in order:

| Field | Size | Rule |
| --- | --- | --- |
| Flags | 1 | `MB` 0x80, `ME` 0x40, `CF` 0x20, `SR` 0x10, `IL` 0x08, TNF in the low 3 bits |
| Type length | 1 | ≤ 255 (`NdefRecord.MaxTypeLength`) |
| Payload length | 1 or 4 | 1 byte with `SR` when payload ≤ 255, else 4-byte big-endian |
| Id length | 0 or 1 | present only with `IL` |
| Type, Id, Payload | as declared | — |

The encoder always chooses the compact form when it fits. Call
`NdefMessageCodec.Encode(message)` for unchunked encoding, or
`NdefMessageCodec.Encode(message, maxChunkPayloadSize)` to split payloads larger than
`maxChunkPayloadSize` across continuation chunks.

A text record for `"hello"` in `en` therefore encodes as:

```
D1 01 08 54 02 65 6E 68 65 6C 6C 6F
│  │  │  │  │  └── "en" + "hello"
│  │  │  │  └───── status: UTF-8, 2 language bytes
│  │  │  └──────── type "T"
│  │  └─────────── payload length 8
│  └────────────── type length 1
└───────────────── MB|ME|SR|TNF=WellKnown
```

## Decoding

```csharp
NdefMessage message = NdefMessage.Parse(bytes);            // throws on malformed input
bool ok = NdefMessage.TryParse(bytes, out var maybe);      // false instead of throwing
```

`NdefMessageCodec.Decode` is strict. It throws `NfcProtocolException` when:

- the input is empty, or a header/length field is truncated;
- the declared lengths exceed the remaining bytes, or the payload length exceeds
  `int.MaxValue`;
- TNF `Reserved` appears;
- a continuation chunk is not `TNF Unchanged`, or `Unchanged` appears outside a chunk;
- the message ends inside a chunked record, or the `ME` flag is missing;
- bytes remain after the record carrying `ME`;
- the message contains zero records.

**Pass exactly the message bytes.** When you read raw tag memory, the NDEF TLV length
tells you where the message ends — use `NdefTlvCodec.TryRead` (below), not
`NdefMessage.Parse` over the whole memory image, or trailing padding will be rejected
as "trailing bytes".

### Chunk reassembly

Records split with `CF` are concatenated until the final chunk (same TNF, no `CF`);
the resulting record keeps the TNF, type and id of the first chunk. The number of
chunks is unlimited but the reassembled payload must fit in memory.

## Well-known records

### Text (`T`)

```csharp
var record = NdefRecord.CreateText("Xin chào", "vi");       // UTF-8
var utf16  = NdefRecord.CreateText("中文", "zh", utf16: true);

TextRecord text = TextRecord.Parse(record);
// text.Text == "中文", text.Language == "zh", text.IsUtf16 == true
```

Payload layout: one status byte (bit 7 = UTF-16, bit 6 = RFU 0, bits 5..0 = language length),
the ASCII language tag ([RFC 5646](https://datatracker.ietf.org/doc/html/rfc5646), at most
63 characters), then the text. `ToNdefRecord` emits UTF-16 big-endian without a BOM; `TryParse`
accepts UTF-16BE (with or without `FE FF` BOM) as well as UTF-16LE with `FF FE` BOM, and
validates UTF-8 / UTF-16 / ASCII language bytes strictly.

`TryParse` returns `false` for a non-text record, a truncated payload or invalid text
bytes; `Parse` throws `NfcProtocolException` in those cases.

### URI (`U`)

```csharp
var record = NdefRecord.CreateUri("https://www.example.com/path");

UriRecord uri = UriRecord.Parse(record);
// uri.Uri == "https://www.example.com/path"
```

The first payload byte is an identifier code into the 36 entry prefix table from the
[URI RTD](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_URI_1.0.pdf)
(index 0 = no compression). The encoder picks the *longest* matching prefix, so
`https://www.example.com/path` becomes code `0x02` (`https://www.`) plus
`example.com/path`, not code `0x04` (`https://`) plus the full host. The decoder
rejects out-of-range codes and anything that does not form an absolute URI.

`UriRecord` requires an absolute URI at construction time; relative strings throw
`ArgumentException`.

### MIME, external, absolute URI, unknown

```csharp
NdefRecord.CreateMime("text/vcard", utf8Bytes);
NdefRecord.CreateMimeText("plain text");                 // text/plain
NdefRecord.CreateExternal("com.example:product", payload); // must be "domain:type"
NdefRecord.CreateAbsoluteUri("https://example.com/type", payload);
NdefRecord.CreateUnknown(typeBytes, payload);
```

Inspect records you did not create with `record.Tnf`, `record.Type` (memory),
`record.Id` and `record.Payload` (memory), or `record.IsWellKnownType("T")`.

## Type 2 storage

Type 2 tags expose plain memory. NfcSharp uses two pieces to turn that into an NDEF
container.

### Capability container (`NdefCapabilityContainer`)

The first 4 bytes of the NDEF region:

| Byte | Meaning |
| --- | --- |
| 0 | magic `0xE1` |
| 1 | mapping version, `0x10` for 1.0 |
| 2 | capacity in 8-byte units |
| 3 | access: `0x00` read/write, `0x0F` read-only |

```csharp
var cc = NdefCapabilityContainer.Create(144);      // 144 = NTAG213 user memory
byte[] bytes = cc.ToByteArray();                   // E1 10 12 00
NdefCapabilityContainer.TryParse(bytes, out var parsed);
```

`Create` requires a positive multiple of 8 that fits in a byte after division
(≤ 2040 bytes).

### NDEF TLV (`NdefTlvCodec`)

The container holds TLVs; only the NDEF TLV (`0x03`) carries the message.

| Tag | Constant | Meaning |
| --- | --- | --- |
| `0x00` | `NdefTlv.Null` | padding |
| `0x01` | `NdefTlv.LockControl` | lock control TLV (skipped) |
| `0x02` | `NdefTlv.MemoryControl` | memory control TLV (skipped) |
| `0x03` | `NdefTlv.Ndef` | the NDEF message |
| `0xFD` | `NdefTlv.Proprietary` | proprietary TLV (skipped) |
| `0xFE` | `NdefTlv.Terminator` | end of TLVs |

Length is one byte for values ≤ 254, otherwise `0xFF` followed by a two-byte
big-endian length up to `NdefTlvCodec.MaxMessageLength` (`0xFFFE`; `0xFFFF` is reserved).

```csharp
// Reading: memory starts after the 4 CC bytes
bool found = NdefTlvCodec.TryRead(region, out var message, out var info);
// found == false  → no NDEF TLV at all
// message == null → NDEF TLV present but empty (length 0)
// info            → MessageOffset, MessageLength, HasTerminator

// Writing: pad to a known capacity
byte[] container = NdefTlvCodec.Encode(message, capacity);
```

`Encode` writes the TLV, then `0xFE` if a byte is left, then zero padding. It throws
`NfcProtocolException` when the message exceeds `MaxMessageLength` or does not fit in
`capacity`. `TryRead` throws `NfcProtocolException` if an NDEF TLV (`0x03`) has a
truncated length, uses reserved length `0xFFFF`, or declares more bytes than remain in
the buffer.

### `NdefTag`

`NdefTag` combines both and performs no I/O itself:

```csharp
var ndef = new NdefTag(memory);          // INdefMemory, offset 0 = CC byte 0

NdefTagInfo info = await ndef.GetInfoAsync();   // MaxMessageLength + Status (cached)
NdefMessage? message = await ndef.ReadAsync();  // null when the container is empty
await ndef.WriteAsync(NdefMessage.FromText("hi"));
await ndef.MakeReadOnlyAsync();                 // irreversible

ndef.InvalidateCache();                          // after another writer touched the tag
```

`WriteAsync` refuses to write when the container is read-only (`NfcProtocolException`).
`MakeReadOnlyAsync` flips the CC access byte through `INdefMemory.MakeReadOnlyAsync`;
whether that means "NDEF read-only" or "permanently locked" is up to the memory
implementation (see [tags-ntag21x.md](tags-ntag21x.md)).

## Interop checklist

- Use `ToByteArray()` when a platform API already expects NDEF bytes (Android
  `NdefMessage(byte[])`, CoreNFC `NFCNdefPayload`).
- Use `NdefTlvCodec` only for Type 2 raw memory; platform NDEF APIs return the bare
  message.
- Empty NDEF containers are normal: `ReadAsync` returns `null`, not an exception.
- Payloads are raw bytes. Use `Encoding.UTF8.GetString(record.Payload.Span)` for text
  in an `Unknown` or `MediaType` record.

## References

| Specification | Used for |
| --- | --- |
| [NFC Forum, NDEF 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf) ([implementation map](specs/NFCForum-TS-NDEF_1.0.md)) | TNF values, record header, chunking |
| [NFC Forum, Text RTD 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_Text_1.0.pdf) | status byte, UTF-8/UTF-16BE, language length |
| [NFC Forum, URI RTD 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_URI_1.0.pdf) | identifier-code prefix table |
| [NFC Forum, RTD 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_1.0.pdf) | well-known type names `T`, `U` and external types |
| [NFC Forum, Type 2 Tag Operation 1.1](https://nfc-forum.org/specification/) | capability container, NDEF TLV, NULL padding |
| [RFC 2046](https://datatracker.ietf.org/doc/html/rfc2046) | media type syntax for `CreateMime` |
| [RFC 3986](https://datatracker.ietf.org/doc/html/rfc3986) | absolute URI syntax |
| [RFC 5646](https://datatracker.ietf.org/doc/html/rfc5646) | language tags in `TextRecord` |
| [NFC Forum specifications](https://nfc-forum.org/build/specifications) | official index (member download) |

> The PDF links are mirrors; the official copies are distributed from the NFC Forum
> specification page.
