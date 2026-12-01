# 0017 — Link every specification, and why most records are factories

> Commit: `docs: link the specifications the docs refer to`
> Scope: [`README.md`](../../README.md), [`docs/`](../), and the XML doc comments on
> [`NdefRecord.cs`](../../src/NfcSharp.Ndef/NdefRecord.cs),
> [`NdefTnf.cs`](../../src/NfcSharp.Ndef/NdefTnf.cs),
> [`TextRecord.cs`](../../src/NfcSharp.Ndef/TextRecord.cs) and
> [`UriRecord.cs`](../../src/NfcSharp.Ndef/UriRecord.cs). No behavioural change.

## What changed

Every page that named a specification by number now links to it, and the NDEF and
protocols pages gained a reference table that says which clause each document governs:

| Referenced from | Points at |
| --- | --- |
| `docs/ndef.md`, `README.md` | [NFC Forum NDEF 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf), [Text RTD](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_Text_1.0.pdf), [URI RTD](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_URI_1.0.pdf), [RTD 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-RTD_1.0.pdf) |
| `docs/ndef.md`, `NdefTnf.cs`, `NdefRecord.cs` | [RFC 2046](https://datatracker.ietf.org/doc/html/rfc2046) (media types), [RFC 3986](https://datatracker.ietf.org/doc/html/rfc3986) (URIs) |
| `docs/ndef.md`, `TextRecord.cs` | [RFC 5646](https://datatracker.ietf.org/doc/html/rfc5646) (language tags) |
| `docs/protocols.md`, `architecture.md`, `testing.md` | [ISO/IEC 13239](https://www.iso.org/standard/37010.html), [14443-3](https://www.iso.org/standard/73598.html), [14443-4](https://www.iso.org/standard/73599.html), [15693-2](https://www.iso.org/standard/90285.html), [15693-3](https://www.iso.org/standard/90286.html), [7816-4](https://www.iso.org/standard/77180.html), [18092](https://www.iso.org/standard/71016.html) |
| `docs/tags-ntag21x.md` | [NXP NTAG213/215/216 data sheet](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf), Type 2 Tag Operation |

Two rule sets were applied while doing it:

- **ISO/IEC numbers link to the ISO catalogue page**, not to a PDF: ISO does not
  publish free copies, and the catalogue page is stable.
- **NFC Forum PDFs link to a mirror** ([`haldean/ndef`](https://github.com/haldean/ndef/tree/master/docs)),
  because the official downloads require a member login. The reference tables say so
  explicitly so nobody mistakes a mirror for the authoritative copy.

The link target for the RFCs is `datatracker.ietf.org`, which redirects to the
canonical `rfc-editor.org` text and keeps the section anchors working.

## Why `TextRecord` and `UriRecord` are classes but the rest are factories

`NdefRecord` is four values and nothing else:

```
TNF (3 bits) │ type (≤ 255 bytes) │ id (≤ 255 bytes, optional) │ payload (opaque)
```

The constructor in [`NdefRecord.cs`](../../src/NfcSharp.Ndef/NdefRecord.cs) owns every
invariant the format has: TNF `0x07` is reserved, `Empty` carries no type/id/payload,
the four "typed" TNFs require a non-empty type, ids stop at 255 bytes. Because that is
centralised, *any* factory gets the same validation for free.

`TextRecord` and `UriRecord` are separate classes because their **payload has structure
defined by a specification**:

| Class | Payload layout | Needs |
| --- | --- | --- |
| `TextRecord` | status byte (encoding flag + language length) → language code → UTF-8 or UTF-16BE text | parse and serialize, language validation |
| `UriRecord` | identifier code (0–35) → URI suffix | parse and serialize, longest-prefix match against the 36-entry table |

That structure is where the bugs live, so it deserves a type with a constructor, a
`TryParse` and round-trip tests.

`CreateMime`, `CreateMimeText`, `CreateExternal` and `CreateAbsoluteUri` are different:
the **type** is specified, but the **payload is opaque**. The library never interprets
an `application/json` body, a `com.example:product` body or an `https://…` type record's
body — it hands the bytes back to the caller. A dedicated class would store exactly the
same four fields as `NdefRecord`, then immediately convert to `NdefRecord` for the
codec, and add a second place where the TNF/type invariants could drift.

The rule the library follows:

> Write a record class when a specification defines the **payload** layout.
> Keep a static factory when only the **TNF and type** are specified.
> When a new RTD appears (Signature, Handover, Smart Poster, vCard), it gets a class.

The factories still do the cheap checks that belong to their type — non-empty media
type, `domain:type` shape for external types, non-empty absolute URI — and answer with
`T`/`U` through `IsWellKnownType` rather than through a parallel type hierarchy.

## Known gap, left for a follow-up

`NdefRecord` validates the id length in its constructor but the **type** length only in
`NdefMessageCodec.Encode` (`NfcProtocolException`). A 300-byte media type therefore
constructs and only fails at encode time. Tightening it means moving the existing
`MaxIdLength` check next to a new `MaxTypeLength = 255` in the constructor, and is worth
its own commit because it turns a late protocol error into an early argument error.

## How to review it

1. `Select-String -Path docs\*.md -Pattern "RFC \d"` — every hit is inside a link or a
   code block that shows a byte layout.
2. Open each PDF/ISO page in the new tables and confirm it is the document named in the
   row.
3. Confirm no source file changed behaviour: the only `.cs` edits are `<see href>`
   additions inside `<summary>` comments.
4. `dotnet build NfcSharp.slnx` — still 0 warnings, 0 errors.
