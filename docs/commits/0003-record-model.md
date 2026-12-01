# 0003 — The NDEF record model, Text and URI records

> Commit: `feat(ndef): add the record model with text and URI well-known records`
> Scope: `NdefTnf`, `NdefRecord`, `TextRecord`, `UriRecord`, and their tests.

## The shape of an NDEF record

An NDEF message is a list of records. Every record has four fields:

| Field | Meaning | Constraint |
| --- | --- | --- |
| TNF | Type Name Format, 3 bits | `0x07` is reserved and rejected |
| Type | type name, meaning depends on TNF | required for TNF 1–4 |
| Id | optional record identifier | at most 255 bytes |
| Payload | opaque bytes | any length |

[`NdefTnf.cs`](../../src/NfcSharp.Ndef/NdefTnf.cs) mirrors the eight TNF values from the
NDEF specification: `Empty` (0), `WellKnown` (1), `MediaType` (2), `AbsoluteUri` (3),
`ExternalType` (4), `Unknown` (5), `Unchanged` (6) and the reserved `7`.

## `NdefRecord`

[`NdefRecord.cs`](../../src/NfcSharp.Ndef/NdefRecord.cs) is a sealed class with
`ReadOnlyMemory<byte>` views over private byte arrays. The constructor copies its
inputs (`[.. type]`, `[.. payload]`, `[.. id]`), so callers cannot mutate a record
after construction. That is the immutability rule the whole library follows.

The constructor also enforces the invariants that would otherwise corrupt an encoded
message:

- TNF `Reserved` cannot be represented.
- An `Empty` record must have no type, id or payload.
- A `WellKnown`, `MediaType`, `AbsoluteUri` or `ExternalType` record must have a type.
- The id is capped at [`MaxIdLength`](../../src/NfcSharp.Ndef/NdefRecord.cs) = 255,
  because the on-wire id-length field is one byte.

`IsWellKnownType(string)` compares the type bytes to an ASCII string, which is how the
Text and URI parsers recognise `T` and `U` without string allocations.

Static factories keep call sites short: `CreateText`, `CreateUri`, `CreateMime`,
`CreateMimeText`, `CreateExternal`, `CreateAbsoluteUri`, `CreateUnknown` and `Empty`.
`CreateExternal` validates the `domain:type` form required by the External RTD.
Equality is structural over all four fields, which makes round-trip tests read as
`Assert.Equal(original, parsed)`.

## Text record (`T`)

[`TextRecord.cs`](../../src/NfcSharp.Ndef/TextRecord.cs) builds the payload defined by
the Text RTD:

```
byte 0        status:  bit 7 = UTF-16 flag, bits 5..0 = language length
byte 1..n     language code, ASCII, RFC 5646 (for example "en", "vi")
byte n+1..    text, UTF-8 when bit 7 is 0, UTF-16 big-endian when it is 1
```

The status byte is a single byte, so the language length is masked with `0x3F`
(63). The constructor rejects non-ASCII language codes and codes longer than 63
characters; both would be truncated by the encoder. `TryParse` validates the type,
the status byte and the language length before decoding, and returns `false` on a
malformed payload; `Parse` turns that into `NfcProtocolException`.

UTF-16 is big-endian because the NDEF Text RTD specifies UTF-16BE, not the
little-endian form used by some platforms.

## URI record (`U`)

[`UriRecord.cs`](../../src/NfcSharp.Ndef/UriRecord.cs) implements the identifier-code
compression table:

```
byte 0        identifier code 0x00..0x23
byte 1..      the rest of the URI as UTF-8
```

Code `0x00` means "no compression". Codes `0x01..0x23` map to the 36 prefixes defined
by the URI RTD (`http://www.`, `https://`, `tel:`, `mailto:`, `urn:nfc:`, …). When
encoding, the constructor requires an absolute URI (`Uri.TryCreate(..., UriKind.Absolute)`),
then the encoder picks the **longest** matching prefix. Longest match matters:
`https://www.example.com` must use `0x02` (`https://www.`), not `0x04`
(`https://`), because that produces the shortest payload. When decoding, a code
outside the table or a result that is not an absolute URI is rejected.

## Tests

[`WellKnownRecordTests.cs`](../../tests/NfcSharp.Ndef.Tests/WellKnownRecordTests.cs)
pins the observable behaviour:

- the Text status byte carries the language length;
- language codes longer than 63 bytes are rejected;
- a URI record with a known prefix stores code `0x02` and only the suffix;
- `geo:` falls back to code `0x00`;
- several URI schemes round-trip;
- relative URIs are rejected;
- MIME keeps its media type and external types require `domain:type`.

The tests do not require an `NdefMessage` yet, so this commit is self-contained.

## References

| Reference | Used for |
| --- | --- |
| [NFC Forum, NDEF 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf) | TNF values, record fields, reserved TNF |
| [NFC Forum, Text RTD 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_Text_1.0.pdf) | status byte, UTF-8/UTF-16BE, language length |
| [NFC Forum, URI RTD 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_URI_1.0.pdf) | identifier-code prefix table |
| [NFC Forum, RTD 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_1.0.pdf) | well-known type names `T` and `U` |
| [NFC Forum specifications](https://nfc-forum.org/build/specifications) | official index (member download) |
| [RFC 2046](https://datatracker.ietf.org/doc/html/rfc2046) | media type syntax used by `CreateMime` |
| [RFC 3986](https://datatracker.ietf.org/doc/html/rfc3986) | absolute URI syntax |
| [RFC 5646](https://datatracker.ietf.org/doc/html/rfc5646) | language tags |

> The PDF links are mirrors of the NFC Forum documents; the official copies are
> distributed from the NFC Forum specification page above.

## How to review it

1. Check the constructor invariants against the NDEF record table.
2. Confirm `UriRecord` chooses the longest prefix, not the first match.
3. Confirm `TextRecord` writes UTF-16 big-endian and masks the language length.
4. Run `dotnet test tests/NfcSharp.Ndef.Tests --filter FullyQualifiedName~WellKnownRecordTests`.

The next commit adds `NdefMessage`, the binary encoder/decoder and the fluent builders.
