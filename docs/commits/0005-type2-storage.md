# 0005 — Type 2 NDEF storage: capability container, TLV and `NdefTag`

> Commit: `feat(ndef): add Type 2 storage with capability container and TLV codec`
> Scope: `INdefMemory`, `INdefTag`, `NdefCapabilityContainer`, `NdefTlvCodec`,
> `NdefTag`.

## The problem this commit solves

The previous two commits turn records into NDEF bytes in memory. A tag does not
store raw NDEF bytes at offset zero: NFC Forum Type 2 tags reserve a four-byte
capability container (CC), then store the message inside a TLV wrapper, padded with
NULL bytes. This commit adds that storage layer without any hardware dependency.

## `INdefMemory`: the byte-oriented seam

[`INdefMemory`](../../src/NfcSharp.Ndef/INdefTag.cs) is a four-method interface:

```
Size
ReadAsync(offset, count)
WriteAsync(offset, data)
MakeReadOnlyAsync()
```

Offset `0` is the first byte of the capability container, so the NDEF TLV data starts
at offset `NdefCapabilityContainer.Size` (4). The implementation translates byte
offsets into pages or blocks; the NDEF logic never sees that granularity. That is
why the same `NdefTag` code can drive NTAG21x (4-byte pages) or any future Type 2
chip, and why the tests can use a plain byte array.

## The capability container

[`NdefCapabilityContainer`](../../src/NfcSharp.Ndef/NdefCapabilityContainer.cs) is a
`readonly record struct` for the four CC bytes:

| Byte | Field | Value |
| --- | --- | --- |
| 0 | magic | `0xE1` |
| 1 | mapping version | `0x10` for version 1.0 |
| 2 | size / 8 | capacity in bytes divided by 8 |
| 3 | access | `0x00` read/write, `0x0F` read-only |

`Create(capacity, writable)` validates that the capacity is a positive multiple of 8
below 2048 bytes, because the size field is one byte. `TryParse` requires the magic
byte and returns `false` for anything else. `ToByteArray` writes the access byte as
`0x00` or `0x0F`.

## The NDEF TLV

[`NdefTlvCodec`](../../src/NfcSharp.Ndef/NdefTlvCodec.cs) reads and writes the TLV
that wraps the message:

```
tag      0x03 (NDEF)
length   1 byte when <= 254, otherwise 0xFF + 2 bytes big-endian
value    the NDEF message bytes
...
0xFE     terminator (optional)
0x00     NULL padding to the end of the container
```

`TryRead` scans the region from the first byte after the CC:

- `0x00` (NULL) is skipped, so padding before the message is legal;
- `0xFE` (terminator) stops the scan;
- `0x01` (Lock Control), `0x02` (Memory Control) and `0xFD` (Proprietary) TLVs are
  skipped by their length;
- `0x03` (NDEF) is decoded with `NdefMessageCodec.Decode`; a zero-length value means
  "empty container" and yields `null`;
- a truncated length or value stops the scan and returns `false`.

`Encode(message, capacity)` produces exactly `capacity` bytes: tag, length, message,
terminator when there is room, then zero padding. It throws `NfcProtocolException`
when the TLV cannot fit, so a caller never writes a truncated message.

## `NdefTag`

[`NdefTag`](../../src/NfcSharp.Ndef/NdefTag.cs) composes the two:

- `GetInfoAsync` reads four bytes, parses the CC and caches
  `NdefTagInfo(capacity, status)`. `InvalidateCache` exists for a tag changed by
  another writer.
- `ReadAsync` reads `capacity` bytes starting at offset 4 and returns the decoded
  message, or `null` for an empty container.
- `WriteAsync` refuses a read-only container, encodes the TLV to `capacity` and
  writes it in one call.
- `MakeReadOnlyAsync` delegates to the memory and updates the cached status.

`NdefTag` performs no I/O of its own, which is what makes it testable and reusable.

## Tests

[`NdefTlvTests.cs`](../../tests/NfcSharp.Ndef.Tests/NdefTlvTests.cs) covers:

- a short message plus terminator and zero padding;
- reading back an encoded URI message and the reported message offset;
- the three-byte extended length for a message larger than 254 bytes;
- an empty container round-tripping as `null`;
- a capacity that is too small;
- skipping NULL and proprietary TLVs;
- returning `false` when no NDEF TLV exists;
- the capability container round-trip, read-only access byte and bad magic.

## References

| Reference | Used for |
| --- | --- |
| [NFC Forum, Type 2 Tag Operation 1.1](https://nfc-forum.org/build/specifications) | CC layout, TLV tags and lengths, NULL padding |
| [NXP, NTAG213/215/216 data sheet](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf) | page layout used as the concrete Type 2 example |
| [NFC Forum, NDEF 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf) | the message bytes inside the TLV |

> Type 2 is an NFC Forum document distributed from the specification page above.
> The NTAG21x data sheet is public.

## How to review it

1. Confirm the CC size byte is `capacity / 8`, not `capacity`.
2. Confirm the TLV length switches to the three-byte form only above 254.
3. Confirm `Encode` always returns exactly `capacity` bytes.
4. Run `dotnet test tests/NfcSharp.Ndef.Tests --filter FullyQualifiedName~NdefTlvTests`.

The next commit leaves the pure NDEF layer and defines the tag, transceiver and
scanner contracts that platform backends implement.
