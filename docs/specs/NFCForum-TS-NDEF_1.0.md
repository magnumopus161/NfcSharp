# NFC Data Exchange Format (NDEF) 1.0 — Technical Reference & Implementation Map

- **Specification ID:** `NFCForum-TS-NDEF_1.0` (Final, 2006-07-24)
- **Source PDF:** [NFCForum-TS-NDEF_1.0.pdf](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf) (mirror) · [NFC Forum Specifications](https://nfc-forum.org/build/specifications) (official)
- **Scope:** Original-wording technical reference aligned to every section, data structure, field definition, and test requirement of NDEF 1.0, paired with direct links to NfcSharp's implementation and tests. *(This document summarizes and cross-references the technical rules rather than reproducing the copyrighted NFC Forum specification text verbatim.)*

## Table of Contents

- [Implementation & Conformance Summary](#implementation--conformance-summary)
- [1 Overview](#1-overview)
  - [1.1 Objectives](#11-objectives)
  - [1.2 References](#12-references)
  - [1.3–1.6 Administration, Normative Keywords, Branding & IP](#1316-administration-normative-keywords-branding--ip)
  - [1.7 Glossary](#17-glossary)
- [2 NDEF Mechanisms](#2-ndef-mechanisms)
  - [2.1 Introduction](#21-introduction)
  - [2.2 Intended Usage](#22-intended-usage)
  - [2.3 NDEF Encapsulation Constructs](#23-ndef-encapsulation-constructs)
  - [2.4 NDEF Payload Description](#24-ndef-payload-description)
  - [2.5 NDEF Mechanisms Conformance Checklist](#25-ndef-mechanisms-conformance-checklist)
- [3 The NDEF Specification](#3-the-ndef-specification)
  - [3.1 Data Transmission Order](#31-data-transmission-order)
  - [3.2 Record Layout](#32-record-layout)
  - [3.3 Record Format Conformance Checklist](#33-record-format-conformance-checklist)
- [4 Special Considerations](#4-special-considerations)
  - [4.1 Internationalization](#41-internationalization)
  - [4.2 Security](#42-security)
  - [4.3 Maximum Field Sizes](#43-maximum-field-sizes)
  - [4.4 Use of URIs in NDEF](#44-use-of-uris-in-ndef)
  - [4.5 Special Considerations Conformance Checklist](#45-special-considerations-conformance-checklist)
- [Appendix A — Revision History](#appendix-a--revision-history)

## Implementation & Conformance Summary

| Spec Area | NfcSharp Implementation | Tests | Key Notes / Deviations |
| --- | --- | --- | --- |
| Message & Record model | [`NdefMessage`](../../src/NfcSharp.Ndef/NdefMessage.cs#L4-L92), [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L6-L195) | [`NdefBuilderTests`](../../tests/NfcSharp.Ndef.Tests/NdefBuilderTests.cs#L6-L168) | Immutable value types; fluent assembly via [`NdefBuilders`](../../src/NfcSharp.Ndef/NdefBuilders.cs#L27-L161). |
| Binary wire codec | [`NdefMessageCodec`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L9-L410) | [`NdefMessageCodecTests`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L7-L212) | Strict validation on decode; malformed input throws [`NfcProtocolException`](../../src/NfcSharp.Abstractions/NfcExceptions.cs#L58-L69) or returns `false` in [`TryParse`](../../src/NfcSharp.Ndef/NdefMessage.cs#L46-L58). |
| Chunked payloads | [`Encode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L24-L65), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L80-L269) | [`NdefMessageCodecTests`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L83-L211) | `Encode(message, maxChunkPayloadSize)` produces valid chunks, though it still returns a complete `byte[]` rather than streaming. |
| TNF values | [`NdefTnf`](../../src/NfcSharp.Ndef/NdefTnf.cs#L6-L31) | [`WellKnownRecordTests`](../../tests/NfcSharp.Ndef.Tests/WellKnownRecordTests.cs#L127-L140) | **Deviation:** spec requires `TYPE_LENGTH == 0` for `TNF=0x05` (`Unknown`), whereas [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L44-L48) allows optional `Type` bytes on `Unknown`. `TNF=0x07` (`Reserved`) is strictly rejected on parse/construction; [`IosNdefTag`](../../src/NfcSharp.Platform.iOS/IosNdefTag.cs#L204-L210) maps native `Reserved`/`Unchanged` to `Unknown`. |
| Length limits | [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L8-L37), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L133-L140) | [`NdefMessageCodecTests`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L199-L211) | `TYPE` and `ID` capped at 255 bytes. Decoder caps `PAYLOAD_LENGTH` at `int.MaxValue` (~2 GiB, permitted by §4.3); Type 2 storage adds [`NdefTlvCodec.MaxMessageLength`](../../src/NfcSharp.Ndef/NdefTlvCodec.cs#L28) (`0xFFFE`). |
| Payload IDs | [`NdefRecord.Id`](../../src/NfcSharp.Ndef/NdefRecord.cs#L63) | [`Roundtrips_record_id`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L57-L70) | Stored as opaque bytes (`<= 255`); RFC 3986 URI syntax is not parsed or validated on `Id`. |
| Well-known RTDs | [`TextRecord`](../../src/NfcSharp.Ndef/TextRecord.cs#L9-L152), [`UriRecord`](../../src/NfcSharp.Ndef/UriRecord.cs#L10-L152) | [`WellKnownRecordTests`](../../tests/NfcSharp.Ndef.Tests/WellKnownRecordTests.cs#L6-L140) | Separate specifications (`RTD Text 1.0`, `RTD URI 1.0`), linked here wherever §2.4.2 / §4.1 intersect. |
| Tag & platform I/O | [`INdefTag`](../../src/NfcSharp.Ndef/INdefTag.cs#L50-L63), [`NdefTag`](../../src/NfcSharp.Ndef/NdefTag.cs#L11-L98) | [`NdefOnTagTests`](../../tests/NfcSharp.Tags.Tests/NdefOnTagTests.cs) | Transport-neutral core; wrapped by [`NdefTlvCodec`](../../src/NfcSharp.Ndef/NdefTlvCodec.cs#L23-L186), [`AndroidNdefTag`](../../src/NfcSharp.Platform.Android/AndroidNdefTag.cs#L16-L218), and [`IosNdefTag`](../../src/NfcSharp.Platform.iOS/IosNdefTag.cs#L18-L241). |

---

## 1 Overview

NDEF defines a compact, binary encapsulation format for exchanging application payloads between two NFC Forum Devices (e.g., over LLCP/ISO 18092) or between an NFC Forum Device and an NFC Forum Tag. Each message bundles one or more typed, length-prefixed payloads with an optional identifier, independent of the underlying RF transport.

**Implementation:**

- [`NfcSharp.Ndef`](../../src/NfcSharp.Ndef/NfcSharp.Ndef.csproj) is completely pure and hardware-free so the exact same [`NdefMessage`](../../src/NfcSharp.Ndef/NdefMessage.cs#L4-L92) and [`NdefMessageCodec`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L9-L410) work across Type 2 raw memory ([`NdefTag`](../../src/NfcSharp.Ndef/NdefTag.cs#L11-L98)), Android [`Ndef`](../../src/NfcSharp.Platform.Android/AndroidNdefTag.cs#L16-L218), and Apple CoreNFC [`INFCNdefTag`](../../src/NfcSharp.Platform.iOS/IosNdefTag.cs#L18-L241).

### 1.1 Objectives

The specification establishes:

1. Structural rules for assembling an unbroken sequence of records into a valid NDEF message.
2. Standardized mechanisms (`TNF` + `TYPE`) to identify the schema of each encapsulated payload.
3. Strict separation between the envelope format (NDEF) and specific record payload formats (defined in NFC Forum RTD documents) or link-layer transport protocols (ISO/IEC 18092, LLCP, tag operation specs).

**Implementation:**

- Message/record invariants live in [`NdefMessage`](../../src/NfcSharp.Ndef/NdefMessage.cs#L13-L26) and [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L14-L54).
- Payload-specific parsing lives in dedicated RTD classes ([`TextRecord`](../../src/NfcSharp.Ndef/TextRecord.cs#L9-L152), [`UriRecord`](../../src/NfcSharp.Ndef/UriRecord.cs#L10-L152)), while opaque typed records use factories on [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L85-L125).
- Tag I/O and raw transceive contracts stay isolated in [`INdefTag`](../../src/NfcSharp.Ndef/INdefTag.cs#L50-L63) and [`INfcTransceiver`](../../src/NfcSharp.Abstractions/INfcTransceiver.cs#L30-L49).

#### 1.1.1 Design Goals

NDEF is designed to:

1. Encapsulate arbitrary entities (XML, encrypted blobs, images, binary payloads).
2. Carry dynamically generated or unknown-length content by splitting it into sequential chunks.
3. Aggregate logically related items (such as a primary document plus cross-referenced attachments) into one message.
4. Keep small payloads compact without complicating parser logic.

**Implementation:**

- Opaque payloads (`ReadOnlyMemory<byte>`): [`NdefRecord.Payload`](../../src/NfcSharp.Ndef/NdefRecord.cs#L64)
- Chunking: [`NdefMessageCodec.Encode(NdefMessage, int)`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L24-L65) and [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L80-L269)
- Multi-record aggregation & IDs: [`NdefMessageBuilder`](../../src/NfcSharp.Ndef/NdefBuilders.cs#L27-L95), [`NdefRecord.Id`](../../src/NfcSharp.Ndef/NdefRecord.cs#L63)
- Compact short records: [`FlagShortRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L14), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L333)

#### 1.1.2 Anti-Goals

Outside the scope of NDEF:

1. Interpreting application payload semantics or defining message exchange patterns.
2. Providing connection, session, or virtual-circuit semantics.
3. Solving stream-level head-of-line blocking issues.

**Implementation:**

- Session lifetime and discovery are handled separately in [`NfcTagSession`](../../src/NfcSharp.Abstractions/NfcTagSession.cs#L11-L42) and [`INfcScanner`](../../src/NfcSharp.Abstractions/INfcScanner.cs).

### 1.2 References

| Citation | Document | Relevance to NDEF 1.0 |
| --- | --- | --- |
| `[ISO/IEC 18092]` | ISO/IEC 18092 — NFCIP-1 | Underlying RF interface and protocol |
| `[NFC RTD]` | NFC Forum Record Type Definition (RTD) | Well-known (`0x01`) and external (`0x04`) type naming rules |
| `[RFC 1700]` | Assigned Numbers (STD 2) | Legacy IANA registry background |
| `[RFC 1900]` | Renumbering Needs Work | Avoiding literal IP addresses in URIs (§4.4) |
| `[RFC 2046]` | MIME Part Two: Media Types | Syntax and semantics for `TNF=0x02` (`TYPE`) |
| `[RFC 2047]` | MIME Part Three: Non-ASCII Headers | Internationalization background for MIME headers (§4.1) |
| `[RFC 2048]` | MIME Part Four: Registration Procedures | Media-type registration and security notes (§2.4.2, §4.2) |
| `[RFC 2119]` | Key words for RFC Requirement Levels | Normative keyword interpretation |
| `[RFC 2616]` | HTTP/1.1 | Chunking analogy (§2.3.3) and `message/http` media type example |
| `[RFC 2717]` | Registration Procedures for URL Scheme Names | URI scheme registration |
| `[RFC 2718]` | Guidelines for New URL Schemes | URI internationalization guidance (§4.1) |
| `[RFC 2732]` | Format for Literal IPv6 Addresses in URLs | IPv6 bracketed literal format (§4.4) |
| `[RFC 3023]` | XML Media Types | `application/xml` media type example (§2.4.2) |
| `[RFC 3986]` | Uniform Resource Identifiers (URI): Generic Syntax | Syntax for `TNF=0x03` (`TYPE`) and `ID` field |
| `[URI SCHEME]` | IANA URI Schemes Registry | Recommended registered URI schemes |

### 1.3–1.6 Administration, Normative Keywords, Branding & IP

- **Administration (§1.3):** Maintained by the NFC Forum Devices technical working group (copyright © 2005–2006 NFC Forum, Inc.; see the [source PDF](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf) page 2 for full license terms).
- **Special Word Usage (§1.4):** `MUST`, `MUST NOT`, `REQUIRED`, `SHALL`, `SHALL NOT`, `SHOULD`, `SHOULD NOT`, `RECOMMENDED`, `MAY`, and `OPTIONAL` carry RFC 2119 normative meaning.
- **Branding & IP (§1.5–§1.6):** Covers NFC Forum logo/trademark usage rules and NFC Forum Intellectual Property Rights Policy compliance.

### 1.7 Glossary

| Term | Spec Summary | NfcSharp Equivalent |
| --- | --- | --- |
| NDEF application / user application | Higher-layer consumer/producer using NDEF to exchange data. | Application code consuming [`NdefMessage`](../../src/NfcSharp.Ndef/NdefMessage.cs#L4) & [`INdefTag`](../../src/NfcSharp.Ndef/INdefTag.cs#L50-L63) |
| NDEF message | Ordered sequence of one or more NDEF records (§2.3.1). | [`NdefMessage`](../../src/NfcSharp.Ndef/NdefMessage.cs#L4-L92) |
| NDEF record | Envelope pairing a payload with its type, length, and optional ID (§2.3.2). | [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L6-L195) |
| NDEF short record | Compact record layout (`SR=1`) with a 1-octet payload length (`0..255` bytes) (§3.2.4). | Handled automatically in [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L333) & [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L117-L125) |
| NDEF record chunk | Record carrying part of a chunked payload; `CF=1` on all chunks except the terminator (§2.3.3). | [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L287-L300) & [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L168-L208) |
| NDEF payload | Opaque application octets carried by a record. | [`NdefRecord.Payload`](../../src/NfcSharp.Ndef/NdefRecord.cs#L64) |
| NDEF chunked payload | Single logical payload split across initial (`CF=1`), zero or more middle (`CF=1`), and terminating (`CF=0`) chunks (§2.3.3). | [`Encode(message, maxChunkPayloadSize)`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L24-L65) & [`CompleteChunkedRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L260-L269) |
| NDEF payload length | Octet count of the payload inside a single record (§2.4.1). | `payloadLength` in [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L116-L141) & [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L368-L376) |
| NDEF payload type | Identifier (`TNF` + `TYPE`) describing the payload format (URI, MIME, or NFC RTD) (§2.4.2). | [`NdefTnf`](../../src/NfcSharp.Ndef/NdefTnf.cs#L6-L31) & [`NdefRecord.Type`](../../src/NfcSharp.Ndef/NdefRecord.cs#L62) |
| NDEF payload identifier | Optional URI reference identifying a payload for cross-referencing (§2.4.3). | [`NdefRecord.Id`](../../src/NfcSharp.Ndef/NdefRecord.cs#L63) |
| NDEF generator | Component that serializes application payloads into NDEF messages. | [`NdefMessageCodec.Encode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L19-L65), [`NdefMessageBuilder`](../../src/NfcSharp.Ndef/NdefBuilders.cs#L27-L95) |
| NDEF parser | Component that parses NDEF wire bytes and delivers records to an application. | [`NdefMessageCodec.Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L69-L258), [`NdefMessage.TryParse`](../../src/NfcSharp.Ndef/NdefMessage.cs#L46-L58) |

---

## 2 NDEF Mechanisms

### 2.1 Introduction

NDEF encapsulates one or more application payloads into a binary message. Each unchunked record can carry up to `2^32 - 1` octets (and chunks allow chaining beyond that). Every record carries three descriptive attributes within its first few header bytes so boundaries can be scanned rapidly:

- **Payload length:** Octet length of that record's payload (`PAYLOAD_LENGTH`).
- **Payload type:** Type identifier (`TNF` + `TYPE`) enabling dispatch to the right handler.
- **Payload identifier (optional):** Relative or absolute URI (`ID`) enabling cross-references between payloads.

**Implementation:**

- Header parsing and record-boundary calculation: [`NdefMessageCodec.Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L91-L166)
- Record attributes: [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L48-L65)

### 2.2 Intended Usage

An NDEF generator wraps one or more payloads into NDEF records (or chunks) to form one complete message, which is then transferred whole over an NFC link or written to/read from an NFC Forum Tag. The binary message format stays identical across links and tag technologies.

NDEF parsers do not need to understand or inspect payload schemas in order to split a message into records. NDEF also defines no built-in error recovery or QoS: handling malformed frames or oversized fields is left to the parser and higher layers.

**Implementation:**

- Generating and parsing whole messages: [`NdefMessage.ToByteArray`](../../src/NfcSharp.Ndef/NdefMessage.cs#L40), [`NdefMessage.Parse`](../../src/NfcSharp.Ndef/NdefMessage.cs#L43), [`NdefMessage.TryParse`](../../src/NfcSharp.Ndef/NdefMessage.cs#L46-L58)
- Tag read/write across platforms: [`NdefTag`](../../src/NfcSharp.Ndef/NdefTag.cs#L59-L84), [`NdefTlvCodec`](../../src/NfcSharp.Ndef/NdefTlvCodec.cs#L23-L186), [`AndroidNdefTag`](../../src/NfcSharp.Platform.Android/AndroidNdefTag.cs#L72-L149), [`IosNdefTag`](../../src/NfcSharp.Platform.iOS/IosNdefTag.cs#L82-L148)
- Malformed message handling: [`NfcProtocolException`](../../src/NfcSharp.Abstractions/NfcExceptions.cs#L58-L69)

### 2.3 NDEF Encapsulation Constructs

#### 2.3.1 Message

An NDEF message is an ordered, non-empty list of NDEF records. The first record sets `MB=1`, the last sets `ME=1`, and a single-record message sets both `MB=1` and `ME=1` on that lone record (note that a chunked payload always spans at least two record chunks). The number of records in a message is unbounded.

Messages must not overlap (nesting via `MB`/`ME` inside an outer record stream is invalid); instead, an inner message may be carried inside a record's opaque payload. Records carry no explicit index field—logical order is determined strictly by serialization order.

```text
NDEF Message
┌──────────┬─────┬──────────┬─────┬──────────┬─────┬──────────┐
│ R1       │ ... │ Rr       │ ... │ Rs       │ ... │ Rt       │
│ MB = 1   │     │          │     │          │     │ ME = 1   │
└──────────┴─────┴──────────┴─────┴──────────┴─────┴──────────┘
  (1 < r < s < t; t = 1 => MB = 1 and ME = 1 on R1)
```
*Figure 1 — Logical structure of an NDEF message (`NFCForum-TS-NDEF_1.0` §2.3.1).*

**Implementation:**

- Non-empty, ordered container: [`NdefMessage`](../../src/NfcSharp.Ndef/NdefMessage.cs#L6-L30) (rejects empty lists at `#L17-L20` and `null` elements at `#L22-L25`), [`NdefMessageBuilder`](../../src/NfcSharp.Ndef/NdefBuilders.cs#L27-L95)
- `MB`/`ME` encoding: [`EncodeCore`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L35-L62) (`i == 0` / `i == message.Records.Count - 1`)
- Rejecting overlapping/nested `MB`, missing `ME`, or trailing bytes: [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L99-L102), [`#L242-L255`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L242-L255)
- Nested NDEF messages as payload bytes: [`NdefMessage.ToByteArray`](../../src/NfcSharp.Ndef/NdefMessage.cs#L40) passed into [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L14-L54)
- Tests: [`Rejects_trailing_bytes`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L103-L109), [`Rejects_missing_message_end`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L111-L118), [`Encode_rejects_empty_message`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L131-L135)

#### 2.3.2 Record

A record is the fundamental unit holding a single payload and its metadata (`TNF`, `TYPE`, optional `ID`, and `PAYLOAD`).

**Implementation:**

- [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L6-L66) (immutable copy-on-construction buffers), [`NdefRecordBuilder`](../../src/NfcSharp.Ndef/NdefBuilders.cs#L115-L161)
- Immutability and builder tests: [`NdefBuilderTests`](../../tests/NfcSharp.Ndef.Tests/NdefBuilderTests.cs#L94-L168)

#### 2.3.3 Record Chunks

A payload can be partitioned into an initial chunk, zero or more middle chunks, and a terminating chunk within the same NDEF message. Chunking exists to reduce outbound buffering for large or dynamically sized entities—not for multiplexing or arbitrary streaming.

Rules across the three chunk roles:

- **Initial chunk:** `CF=1`. Carries the `TNF` and `TYPE` (even if `PAYLOAD_LENGTH == 0`) and optional `ID` for the whole logical record. `PAYLOAD_LENGTH` measures only this initial chunk. Cannot have `ME=1`.
- **Middle chunks (0 or more):** `CF=1`, `TNF=0x06` (`Unchanged`), `TYPE_LENGTH=0`, `IL=0` (and no `ID`). `PAYLOAD_LENGTH` measures only this chunk. Cannot have `ME=1`.
- **Terminating chunk:** `CF=0`, `TNF=0x06` (`Unchanged`), `TYPE_LENGTH=0`, `IL=0` (and no `ID`). `PAYLOAD_LENGTH` measures only this final chunk. May carry `ME=1` if it ends the message.

A chunked payload cannot span across multiple NDEF messages.

**Implementation:**

- Encoding: [`NdefMessageCodec.Encode(NdefMessage, int)`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L24-L65) and [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L287-L300). *(Note: the public method returns a single `byte[]`, so chunking conforms on the wire without reducing total outbound buffer allocation.)*
- Decoding & reassembly: state machine in [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L80-L85), [`#L168-L208`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L168-L208), [`#L224-L227`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L224-L227), [`#L237-L240`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L237-L240), and [`CompleteChunkedRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L260-L269).
- Tests: [`Reassembles_chunked_records`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L83-L101), [`Encodes_and_decodes_chunked_single_record`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L146-L163), [`Encodes_and_decodes_chunked_multi_record_message_with_short_and_long_chunks`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L165-L179), [`Rejects_malformed_or_overflowing_records_cleanly`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L191-L211).

### 2.4 NDEF Payload Description

#### 2.4.1 Payload Length

`PAYLOAD_LENGTH` always specifies the octet count of the payload inside that individual record (or record chunk). It is 1 octet in short records (`SR=1`) and 4 octets in normal records (`SR=0`). A length of `0` is valid.

**Implementation:**

- [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L116-L141) and [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L333), [`#L368-L376`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L368-L376)
- Zero-length payloads allowed on non-empty records: [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L21); empty & long-record tests: [`Uses_long_record_for_payload_over_255_bytes`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L43-L55), [`Roundtrips_empty_record`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L72-L81).

#### 2.4.2 Payload Type

`TNF` defines how to interpret `TYPE`:

- NFC Forum well-known types and external types follow `[NFC RTD]`.
- Absolute URIs follow `[RFC 3986]` (non-ASCII URI encoding is left to the application; parsers must not assume an encoding).
- Media types follow `[RFC 2046]` and indicate the format of the payload itself (not an outer MIME wrapper).

By convention, the first record's type often sets the primary processing context for the message, though NDEF mandates no single dispatch model.

**Implementation:**

- [`NdefTnf`](../../src/NfcSharp.Ndef/NdefTnf.cs#L6-L31)
- Record type factories and matching: [`CreateText`](../../src/NfcSharp.Ndef/NdefRecord.cs#L72-L73), [`CreateUri`](../../src/NfcSharp.Ndef/NdefRecord.cs#L76-L83), [`CreateMime`](../../src/NfcSharp.Ndef/NdefRecord.cs#L86-L97), [`CreateExternal`](../../src/NfcSharp.Ndef/NdefRecord.cs#L103-L114), [`CreateAbsoluteUri`](../../src/NfcSharp.Ndef/NdefRecord.cs#L117-L121), [`CreateUnknown`](../../src/NfcSharp.Ndef/NdefRecord.cs#L124-L125), [`IsWellKnownType`](../../src/NfcSharp.Ndef/NdefRecord.cs#L128-L146)
- Well-known RTD codecs: [`TextRecord`](../../src/NfcSharp.Ndef/TextRecord.cs#L9-L152) and [`UriRecord`](../../src/NfcSharp.Ndef/UriRecord.cs#L10-L152)
- Tests: [`WellKnownRecordTests`](../../tests/NfcSharp.Ndef.Tests/WellKnownRecordTests.cs#L6-L140)

#### 2.4.3 Payload Identification

`ID` provides an optional URI reference (`RFC 3986`) for linking between records. Repackaging intermediaries should preserve `ID` values.

**Implementation:**

- [`NdefRecord.Id`](../../src/NfcSharp.Ndef/NdefRecord.cs#L63), constructor check at [`#L34-L37`](../../src/NfcSharp.Ndef/NdefRecord.cs#L34-L37), and [`NdefRecordBuilder.WithId`](../../src/NfcSharp.Ndef/NdefBuilders.cs#L152-L156).
- `ID` bytes are preserved verbatim through chunking ([`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L205), [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L297)) and round-trips ([`Roundtrips_record_id`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L57-L70)), without validating URI syntax.

### 2.5 NDEF Mechanisms Conformance Checklist

Maps all testable clauses from `NFCForum-TS-NDEF_1.0` §2.5 (Test Requirements 1):

| Group | Requirement | Status | Implementation & Tests |
| --- | --- | --- | --- |
| Message | Messages are exchanged as complete units. | Supported | [`NdefMessageCodec.Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L69-L258), [`NdefTag`](../../src/NfcSharp.Ndef/NdefTag.cs#L59-L84) |
| Message | First record sets `MB=1`. | Supported | [`EncodeCore`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L40), [`#L56`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L56); [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L99-L102) |
| Message | Last record sets `ME=1`. | Supported | [`EncodeCore`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L40), [`#L57`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L57); [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L242-L245); [`Rejects_missing_message_end`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L111-L118) |
| Message | Messages must not overlap (`MB`/`ME` cannot nest messages directly). | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L99-L102), [`#L247-L250`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L247-L250); [`Rejects_trailing_bytes`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L103-L109) |
| Chunks | Chunked payload = 1 initial + 0+ middle + 1 terminating chunk. | Supported | [`EncodeCore`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L44-L61), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L168-L208), [`Reassembles_chunked_records`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L83-L101) |
| Chunks | Initial chunk sets `CF=1`. | Supported | [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L299), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L184) |
| Chunks | Initial chunk sets `TYPE` for the whole payload. | Supported | [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L296), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L196-L204) |
| Chunks | Initial chunk `PAYLOAD_LENGTH` covers only the initial chunk. | Supported | [`EncodeCore`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L49-L58), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L165-L207) |
| Chunks | Each middle chunk sets `CF=1`. | Supported | [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L299), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L177) |
| Chunks | Middle chunks have `TYPE_LENGTH=0` and `IL=0`. | Supported | [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L296-L297), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L170-L174); [`Rejects_malformed_or_overflowing_records_cleanly`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L194-L195) |
| Chunks | Middle chunks use `TNF=0x06` (`Unchanged`). | Supported | [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L298), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L170-L174); [`Rejects_malformed_or_overflowing_records_cleanly`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L193) |
| Chunks | Middle chunk `PAYLOAD_LENGTH` covers only that single chunk. | Supported | [`EncodeCore`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L49-L58), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L176) |
| Chunks | Terminating chunk clears `CF=0`. | Supported | [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L299), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L177-L182) |
| Chunks | Terminating chunk has `TYPE_LENGTH=0` and `IL=0`. | Supported | [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L296-L297), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L170-L174) |
| Chunks | Terminating chunk uses `TNF=0x06` (`Unchanged`). | Supported | [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L298), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L170-L174) |
| Chunks | Terminating chunk `PAYLOAD_LENGTH` covers only that single chunk. | Supported | [`EncodeCore`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L49-L58), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L176) |
| Chunks | Chunked payload stays wholly inside one message; initial and middle chunks must not set `ME=1`. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L224-L227), [`#L237-L240`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L237-L240); [`Rejects_malformed_or_overflowing_records_cleanly`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L196-L197) |
| Payload | Normal `PAYLOAD_LENGTH` is 4 octets (`0..2^32 - 1`); short `SR=1` `PAYLOAD_LENGTH` is 1 octet (`0..255`). | Supported (≤ 2 GiB on decode) | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L116-L141), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L333), [`#L368-L376`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L368-L376); [`Uses_long_record_for_payload_over_255_bytes`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L43-L55) |

---

## 3 The NDEF Specification

### 3.1 Data Transmission Order

Octets serialize left-to-right, then top-to-bottom. Bit 7 is the most significant bit inside each octet, and multi-octet integers (`PAYLOAD_LENGTH` when `SR=0`) serialize big-endian (most significant octet first).

```text
 7   6   5   4   3   2   1   0
+---+---+---+---+---+---+---+---+
|            Octet 1            |
+---+---+---+---+---+---+---+---+---+---+---+---+---+---+---+---+
|            Octet 2            |            Octet 3            |
+---+---+---+---+---+---+---+---+---+---+---+---+---+---+---+---+
|            Octet 4            |
+---+---+---+---+---+---+---+---+
|            Octet 5            |
+---+---+---+---+---+---+---+---+
```
*Figure 2 — Octet transmission order (`NFCForum-TS-NDEF_1.0` §3.1).*

**Implementation:**

- Header bit masks (bit 7 down to bits 2..0): [`FlagMessageBegin` .. `FlagTnfMask`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L11-L16)
- Big-endian `uint` length I/O: [`BinaryPrimitives.ReadUInt32BigEndian`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L133), [`BinaryPrimitives.WriteUInt32BigEndian`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L374)

### 3.2 Record Layout

Normal NDEF record layout (`SR=0`):

```text
  7     6     5     4     3     2     1     0
+-----+-----+-----+-----+-----+-----+-----+-----+
| MB  | ME  | CF  | SR  | IL  |       TNF       |
+-----+-----+-----+-----+-----+-----+-----+-----+
|                  TYPE_LENGTH                  |
+-----------------------------------------------+
|               PAYLOAD_LENGTH 3                |
+-----------------------------------------------+
|               PAYLOAD_LENGTH 2                |
+-----------------------------------------------+
|               PAYLOAD_LENGTH 1                |
+-----------------------------------------------+
|               PAYLOAD_LENGTH 0                |
+-----------------------------------------------+
|                   ID_LENGTH                   |  (present only if IL = 1)
+-----------------------------------------------+
|                     TYPE                      |  (TYPE_LENGTH octets)
+-----------------------------------------------+
|                      ID                       |  (ID_LENGTH octets, if IL = 1)
+-----------------------------------------------+
|                    PAYLOAD                    |  (PAYLOAD_LENGTH octets)
+-----------------------------------------------+
```
*Figure 3 — Normal NDEF record layout (`NFCForum-TS-NDEF_1.0` §3.2).*

**Implementation:**

- Wire reader: [`NdefMessageCodec.Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L91-L166)
- Wire writer: [`NdefMessageCodec.WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L312-L391)

#### 3.2.1 MB (Message Begin)

Bit 7 (`0x80`). Set on the first record of an NDEF message.

- **Encode:** [`EncodeCore`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L40), [`#L56`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L56); [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L337-L340)
- **Decode:** [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L96), [`#L99-L102`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L99-L102), [`#L170`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L170)

#### 3.2.2 ME (Message End)

Bit 6 (`0x40`). Set on the last record of an NDEF message; for a chunked record at the end of a message, set only on the terminating chunk.

- **Encode:** [`EncodeCore`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L40), [`#L57`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L57); [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L342-L345)
- **Decode:** [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L97), [`#L224-L229`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L224-L229), [`#L242-L250`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L242-L250)

#### 3.2.3 CF (Chunk Flag)

Bit 5 (`0x20`). Set on the initial and every middle chunk of a chunked payload; cleared on unchunked records and terminating chunks.

- **Encode:** [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L299), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L357-L360)
- **Decode:** [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L95), [`#L168-L208`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L168-L208), [`#L224-L227`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L224-L227)

#### 3.2.4 SR (Short Record)

Bit 4 (`0x10`). When `1`, `PAYLOAD_LENGTH` shrinks from 4 octets to 1 octet (`0..255`). Parsers must accept both short and normal layouts, and messages may mix both.

```text
  7     6     5     4     3     2     1     0
+-----+-----+-----+-----+-----+-----+-----+-----+
| MB  | ME  | CF  |  1  | IL  |       TNF       |
+-----+-----+-----+-----+-----+-----+-----+-----+
|                  TYPE_LENGTH                  |
+-----------------------------------------------+
|                PAYLOAD_LENGTH                 |  (1 octet: 0..255)
+-----------------------------------------------+
|                   ID_LENGTH                   |  (present only if IL = 1)
+-----------------------------------------------+
|                     TYPE                      |  (TYPE_LENGTH octets)
+-----------------------------------------------+
|                      ID                       |  (ID_LENGTH octets, if IL = 1)
+-----------------------------------------------+
|                    PAYLOAD                    |  (PAYLOAD_LENGTH octets)
+-----------------------------------------------+
```
*Figure 4 — Short NDEF record layout (`SR=1`, `NFCForum-TS-NDEF_1.0` §3.2.4).*

- **Encode:** Automatically selects `SR=1` when `payload.Length <= 255` in [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L333), [`#L347-L350`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L347-L350), [`#L368-L376`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L368-L376)
- **Decode:** Accepts both `SR=1` and `SR=0` unconditionally in [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L93), [`#L116-L141`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L116-L141)
- **Tests:** [`Encodes_text_record_to_known_bytes`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L9-L15), [`Uses_long_record_for_payload_over_255_bytes`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L43-L55), [`Encodes_and_decodes_chunked_multi_record_message_with_short_and_long_chunks`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L165-L179)

#### 3.2.5 IL (ID_LENGTH Present)

Bit 3 (`0x08`). When `1`, `ID_LENGTH` appears as 1 octet (and `ID` follows `TYPE` if `ID_LENGTH > 0`). When `0`, both `ID_LENGTH` and `ID` are omitted.

- **Encode:** [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L334), [`#L352-L355`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L352-L355), [`#L378-L381`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L378-L381)
- **Decode:** [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L94), [`#L143-L152`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L143-L152), [`#L163`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L163), [`#L170`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L170), [`#L216-L219`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L216-L219)

#### 3.2.6 TNF (Type Name Format)

Bits 2..0 (`0x07`). There is no default TNF value.

| Value | Spec Name | Spec Rules | NfcSharp Enum & Implementation |
| --- | --- | --- | --- |
| `0x00` | Empty | No type, id, or payload (`TYPE_LENGTH=0`, `IL=0`/`ID_LENGTH=0`, `PAYLOAD_LENGTH=0`). Used e.g. as an empty terminating placeholder. | [`NdefTnf.Empty`](../../src/NfcSharp.Ndef/NdefTnf.cs#L9), [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L39-L42), [`Empty()`](../../src/NfcSharp.Ndef/NdefRecord.cs#L69), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L191-L194), [`#L216-L219`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L216-L219) |
| `0x01` | NFC Forum well-known type | `TYPE` follows `[NFC RTD]` well-known naming (`T`, `U`, etc.). | [`NdefTnf.WellKnown`](../../src/NfcSharp.Ndef/NdefTnf.cs#L12), [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L44-L48), [`CreateText`](../../src/NfcSharp.Ndef/NdefRecord.cs#L72-L73), [`CreateUri`](../../src/NfcSharp.Ndef/NdefRecord.cs#L76-L83), [`TextRecord`](../../src/NfcSharp.Ndef/TextRecord.cs#L9-L152), [`UriRecord`](../../src/NfcSharp.Ndef/UriRecord.cs#L10-L152) |
| `0x02` | Media-type | `TYPE` follows `[RFC 2046]` media-type syntax. | [`NdefTnf.MediaType`](../../src/NfcSharp.Ndef/NdefTnf.cs#L15), [`CreateMime`](../../src/NfcSharp.Ndef/NdefRecord.cs#L86-L90), [`CreateMimeText`](../../src/NfcSharp.Ndef/NdefRecord.cs#L93-L97) |
| `0x03` | Absolute URI | `TYPE` follows `[RFC 3986]` absolute-URI BNF. | [`NdefTnf.AbsoluteUri`](../../src/NfcSharp.Ndef/NdefTnf.cs#L18), [`CreateAbsoluteUri`](../../src/NfcSharp.Ndef/NdefRecord.cs#L117-L121) |
| `0x04` | NFC Forum external type | `TYPE` follows `[NFC RTD]` external naming (`domain:type`). | [`NdefTnf.ExternalType`](../../src/NfcSharp.Ndef/NdefTnf.cs#L21), [`CreateExternal`](../../src/NfcSharp.Ndef/NdefRecord.cs#L103-L114) |
| `0x05` | Unknown | Spec requires `TYPE_LENGTH=0` (and no `TYPE` field). Parsers encountering unknown TNF/TYPE are advised to store without executing. | [`NdefTnf.Unknown`](../../src/NfcSharp.Ndef/NdefTnf.cs#L24), [`CreateUnknown`](../../src/NfcSharp.Ndef/NdefRecord.cs#L124-L125). **Deviation:** [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L44-L48) permits non-empty `Type` bytes on `Unknown`. |
| `0x06` | Unchanged | Mandatory in middle and terminating chunks (`TYPE_LENGTH=0`, `IL=0`); forbidden elsewhere. | [`NdefTnf.Unchanged`](../../src/NfcSharp.Ndef/NdefTnf.cs#L27); rejected in standalone [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L24-L27); enforced in [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L170-L214) & [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L298) |
| `0x07` | Reserved | Reserved for future specification use; must not be sent. Spec suggests parsers treat unknown/unsupported TNF as `0x05` (`Unknown`). | [`NdefTnf.Reserved`](../../src/NfcSharp.Ndef/NdefTnf.cs#L30); strictly rejected in [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L24-L27) and [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L104-L107). CoreNFC bridge maps `Reserved`/`Unchanged` to `Unknown` in [`IosNdefTag.ToManaged`](../../src/NfcSharp.Platform.iOS/IosNdefTag.cs#L204-L210) (`ToNative` at `#L222-L240`). |

*Table 1 — TNF field values (`NFCForum-TS-NDEF_1.0` §3.2.6).*

#### 3.2.7 TYPE_LENGTH

Unsigned 8-bit integer giving the octet length of `TYPE` (`0..255`). Must be `0` for `Empty`, `Unknown`, and `Unchanged`.

- **Model & Codec:** [`NdefRecord.MaxTypeLength`](../../src/NfcSharp.Ndef/NdefRecord.cs#L9), [`#L29-L32`](../../src/NfcSharp.Ndef/NdefRecord.cs#L29-L32), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L114), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L323-L326), [`#L367`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L367).

#### 3.2.8 ID_LENGTH

Unsigned 8-bit integer present only when `IL=1`. An `ID_LENGTH` of `0` is legal and omits the `ID` field.

- **Model & Codec:** [`NdefRecord.MaxIdLength`](../../src/NfcSharp.Ndef/NdefRecord.cs#L12), [`#L34-L37`](../../src/NfcSharp.Ndef/NdefRecord.cs#L34-L37), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L143-L152), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L328-L331), [`#L378-L381`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L378-L381).

#### 3.2.9 PAYLOAD_LENGTH

Unsigned integer giving the octet length of `PAYLOAD` (1 octet if `SR=1`, 4 octets big-endian if `SR=0`). Length `0` omits `PAYLOAD`. Payloads larger than `2^32 - 1` octets use chunking.

- **Codec:** [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L116-L141), [`#L154-L159`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L154-L159), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L368-L376). *(NfcSharp enforces `raw <= int.MaxValue` due to .NET `Span`/`byte[]` indexing limits, allowed under §4.3.)*

#### 3.2.10 TYPE

Type identifier of `TYPE_LENGTH` octets matching the rules implied by `TNF`. Should be globally unique and stable over time.

- **Model & Codec:** [`NdefRecord.Type`](../../src/NfcSharp.Ndef/NdefRecord.cs#L62), [`EncodeAscii`](../../src/NfcSharp.Ndef/NdefRecord.cs#L148-L156), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L161-L162), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L383-L384).

#### 3.2.11 ID

Optional URI reference (`RFC 3986`) of `ID_LENGTH` octets. Generators are responsible for uniqueness; relative URIs require an application-provided base URI. Forbidden on middle and terminating chunks.

- **Model & Codec:** [`NdefRecord.Id`](../../src/NfcSharp.Ndef/NdefRecord.cs#L63), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L163-L164), [`#L170`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L170), [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L297), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L385-L386).

#### 3.2.12 PAYLOAD

Opaque application payload octets of length `PAYLOAD_LENGTH`.

- **Model & Codec:** [`NdefRecord.Payload`](../../src/NfcSharp.Ndef/NdefRecord.cs#L64), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L165-L166), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L387-L388).

### 3.3 Record Format Conformance Checklist

Maps all testable clauses from `NFCForum-TS-NDEF_1.0` §3.3 (Test Requirements 2):

| Group | Requirement | Status | Implementation & Tests |
| --- | --- | --- | --- |
| Order | Multi-octet integers serialize big-endian (MSB first). | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L133), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L374); [`Uses_long_record_for_payload_over_255_bytes`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L43-L55) |
| Layout | Parsers accept both normal (`SR=0`) and short (`SR=1`) layouts. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L117-L141) |
| Layout | Parsers accept messages mixing normal and short records. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L117-L141); [`Encodes_and_decodes_chunked_multi_record_message_with_short_and_long_chunks`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L165-L179) |
| Layout | `IL=1` requires `ID_LENGTH` to be present. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L144-L152), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L378-L381); [`Roundtrips_record_id`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L57-L70) |
| Layout | `IL=0` omits `ID_LENGTH`. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L144), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L378) |
| Layout | `IL=0` omits `ID`. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L163-L164), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L385-L386) |
| Layout | `TNF` must be in `0x00..0x06`. | Supported | [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L24-L27), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L104-L107) |
| Layout | `TNF=0x00` (`Empty`) requires zero lengths and omitted `TYPE`/`ID`/`PAYLOAD` (and `IL=0`). | Supported | [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L39-L42), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L191-L194), [`#L216-L219`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L216-L219); [`Rejects_malformed_or_overflowing_records_cleanly`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L198-L203) |
| Layout | `TNF=0x05` (`Unknown`) requires `TYPE_LENGTH=0` and omitted `TYPE`. | **Deviation** | [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L44-L48) and [`CreateUnknown`](../../src/NfcSharp.Ndef/NdefRecord.cs#L124-L125) permit an optional non-empty `Type` when constructing/decoding `Unknown`. |
| Layout | `TNF=0x06` (`Unchanged`) requires `TYPE_LENGTH=0` and omitted `TYPE`. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L170-L174), [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L296); [`Rejects_malformed_or_overflowing_records_cleanly`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L194) |
| Layout | `TNF=0x07` (`Reserved`) must not be used. | Supported | [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L24-L27), [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L104-L107); [`TryParse_returns_false_for_malformed_input`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L120-L129) |
| Layout | `ID_LENGTH=0` omits `ID`. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L163-L164), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L385-L386) |
| Layout | `SR=0` uses a 4-octet big-endian `PAYLOAD_LENGTH`. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L126-L141), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L372-L376) |
| Layout | `SR=1` uses a 1-octet `PAYLOAD_LENGTH`. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L117-L125), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L368-L371) |
| Layout | `PAYLOAD_LENGTH=0` omits `PAYLOAD`. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L165-L166), [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L387-L388); [`Roundtrips_empty_record`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L72-L81) |
| Layout | `TYPE` matches the format required by `TNF`. | Partial | [`CreateExternal`](../../src/NfcSharp.Ndef/NdefRecord.cs#L103-L114) validates `domain:type` and ASCII; [`CreateMime`](../../src/NfcSharp.Ndef/NdefRecord.cs#L86-L90) and [`CreateAbsoluteUri`](../../src/NfcSharp.Ndef/NdefRecord.cs#L117-L121) validate non-blank ASCII (full ABNF left to caller). |
| Layout | Middle and terminating chunks must not carry `ID`. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L170-L174), [`EncodeChunk`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L297); [`Rejects_malformed_or_overflowing_records_cleanly`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L195) |

---

## 4 Special Considerations

### 4.1 Internationalization

URIs and MIME types carry varying internationalization guarantees (see `[RFC 2718]`, `[RFC 2046]`, `[RFC 2047]`).

**Implementation:**

- Record type factories ([`CreateMime`](../../src/NfcSharp.Ndef/NdefRecord.cs#L86-L90), [`CreateExternal`](../../src/NfcSharp.Ndef/NdefRecord.cs#L103-L114), [`CreateAbsoluteUri`](../../src/NfcSharp.Ndef/NdefRecord.cs#L117-L121)) and [`NdefRecordBuilder.WithType`](../../src/NfcSharp.Ndef/NdefBuilders.cs#L137-L142) enforce US-ASCII via [`EncodeAscii`](../../src/NfcSharp.Ndef/NdefRecord.cs#L148-L156).
- Text payloads handle UTF-8, UTF-16BE/LE BOMs, and ASCII RFC 5646 language tags strictly in [`TextRecord`](../../src/NfcSharp.Ndef/TextRecord.cs#L18-L151); URI record payloads handle UTF-8 strictly in [`UriRecord`](../../src/NfcSharp.Ndef/UriRecord.cs#L15), [`#L90`](../../src/NfcSharp.Ndef/UriRecord.cs#L90), [`#L133-L143`](../../src/NfcSharp.Ndef/UriRecord.cs#L133-L143).

### 4.2 Security

Applications must assess execution risks associated with accepted record types (see `[RFC 2046]` and `[RFC 2048]`).

**Implementation:**

- NfcSharp never auto-executes payloads: [`NdefRecord.Payload`](../../src/NfcSharp.Ndef/NdefRecord.cs#L64) remains inert bytes.
- [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L135-L159) validates bounds with 64-bit `long` arithmetic to prevent integer overflow or out-of-bounds reads on malicious inputs, and [`NdefMessage.TryParse`](../../src/NfcSharp.Ndef/NdefMessage.cs#L46-L58) returns `false` cleanly on malformed data (tested in [`NdefMessageCodecTests`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L120-L129), [`#L191-L211`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L191-L211)).

### 4.3 Maximum Field Sizes

- `PAYLOAD`: up to `2^32 - 1` octets (normal layout) or `255` octets (`SR=1`).
- `TYPE` and `ID`: up to `255` octets in both layouts.

Resource-constrained parsers may reject messages exceeding their memory limits, but must never reject a valid message solely because of `SR`.

**Implementation:**

- [`NdefRecord.MaxTypeLength`](../../src/NfcSharp.Ndef/NdefRecord.cs#L9) (`255`), [`NdefRecord.MaxIdLength`](../../src/NfcSharp.Ndef/NdefRecord.cs#L12) (`255`)
- Short-record threshold on encode: [`WriteRecord`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L333)
- Decoder 2 GiB limit (`int.MaxValue`): [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L135-L138)
- Type 2 tag TLV limit (`0xFFFE` = 65,534 bytes): [`NdefTlvCodec.MaxMessageLength`](../../src/NfcSharp.Ndef/NdefTlvCodec.cs#L28), [`Encode`](../../src/NfcSharp.Ndef/NdefTlvCodec.cs#L120-L124)

### 4.4 Use of URIs in NDEF

URIs identify resources per `[RFC 3986]`. Literal IP addresses should be avoided (`[RFC 1900]`); if used, IPv6 bracketed literals (`[RFC 2732]`) should be supported. Generators should rely only on basic RFC 3986 equivalence rules.

**Implementation:**

- Absolute-URI record types: [`NdefRecord.CreateAbsoluteUri`](../../src/NfcSharp.Ndef/NdefRecord.cs#L117-L121)
- Well-known URI RTD helper: [`UriRecord`](../../src/NfcSharp.Ndef/UriRecord.cs#L61-L71), [`#L144-L147`](../../src/NfcSharp.Ndef/UriRecord.cs#L144-L147) (validates `UriKind.Absolute` via `System.Uri.TryCreate`)
- Record IDs: [`NdefRecord.Id`](../../src/NfcSharp.Ndef/NdefRecord.cs#L63)

### 4.5 Special Considerations Conformance Checklist

Maps all testable clauses from `NFCForum-TS-NDEF_1.0` §4.5 (Test Requirements 3):

| Requirement | Status | Implementation & Tests |
| --- | --- | --- |
| Parsers must not reject an NDEF message solely based on `SR`. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L117-L141); [`Uses_long_record_for_payload_over_255_bytes`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L43-L55), [`Encodes_and_decodes_chunked_multi_record_message_with_short_and_long_chunks`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L165-L179) |
| Parsers may reject records whose `TYPE`, `ID`, or `PAYLOAD` exceed design limits. | Supported | [`Decode`](../../src/NfcSharp.Ndef/NdefMessageCodec.cs#L135-L138), [`NdefRecord`](../../src/NfcSharp.Ndef/NdefRecord.cs#L9-L37); [`Rejects_malformed_or_overflowing_records_cleanly`](../../tests/NfcSharp.Ndef.Tests/NdefMessageCodecTests.cs#L199-L211) |

---

## Appendix A — Revision History

| Document Name | Version & Date | Status | Notes |
| --- | --- | --- | --- |
| `NFCForum-TS-NDEF_1.0` | `1.0` (2006-07-24) | Final | Initial release |
