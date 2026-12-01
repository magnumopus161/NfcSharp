# NTAG21x driver

`NfcSharp.Tags.Ntag21x` drives the NXP
[NTAG213, NTAG215 and NTAG216](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf)
over any `INfcTransceiver`. The driver never talks to a platform API directly, so it
runs unchanged on Android (`NfcA`), iOS (`SendMiFareCommand`) and in-memory test doubles.

## Memory map

Every NTAG21x is organised in 4-byte pages:

| Pages | Contents |
| --- | --- |
| 0–1 | 7-byte UID, internal byte, BCC bytes |
| 2 | internal bytes + static lock bytes |
| 3 | NDEF capability container (`E1 10 …`) |
| 4 … *(total − 1)* | user memory (NDEF payload lives here) |
| *(dynamic lock)* | dynamic lock bytes |
| *(config)* … | config, `PWD`, `PACK` |

| Variant | Total pages | User memory | Config page | Dynamic lock page |
| --- | --- | --- | --- | --- |
| NTAG213 | 45 | 144 B | 41 | 40 |
| NTAG215 | 135 | 504 B | 131 | 130 |
| NTAG216 | 231 | 888 B | 227 | 226 |

Profiles are queryable without a tag:

```csharp
var profile = Ntag21xProfile.For(Ntag21xVariant.Ntag215);
// profile.UserMemorySize == 504, profile.NdefCapacity == 504
// Ntag21xProfile.UserMemoryByteOffset == 16, CapabilityContainerPage == 3
```

## Connecting

```csharp
using NfcSharp.Tags.Ntag21x;

// Probe with GET_VERSION and fail on unsupported chips
Ntag21xTag tag = await Ntag21xTag.ConnectAsync(session.Tag);

// Probe but return null instead of throwing
Ntag21xTag? maybe = await Ntag21xTag.TryConnectAsync(session.Tag);

// Skip the probe when the variant is already known
Ntag21xTag known = Ntag21xTag.Open(session.Tag, Ntag21xVariant.Ntag216);

// Cheap pre-filter: raw access plus NFC-A / MIFARE Ultralight
bool candidate = Ntag21xTag.IsCandidate(session.Tag);
```

`ConnectAsync` sends `GET_VERSION`, requires vendor id `0x04` (NXP), product type
`0x04` (NTAG) and a storage byte of `0x0F`/`0x11`/`0x13` (NTAG213/215/216); anything else
throws `NfcUnsupportedException` carrying the decoded version string.

## Commands

| Constant | Value | Purpose |
| --- | --- | --- |
| `Ntag21xCommands.Read` | `0x30` | read 4 pages (16 bytes) from an address |
| `Ntag21xCommands.FastRead` | `0x3A` | read a page range (not used by the driver) |
| `Ntag21xCommands.Write` | `0xA2` | write exactly one page |
| `Ntag21xCommands.CompatibilityWrite` | `0xA0` | legacy 16-byte write |
| `Ntag21xCommands.ReadCounter` | `0x39` | read a 24-bit counter |
| `Ntag21xCommands.PasswordAuth` | `0x1B` | 4-byte password → 2-byte PACK |
| `Ntag21xCommands.ReadSignature` | `0x3C` | 32-byte ECC originality signature |
| `Ntag21xCommands.GetVersion` | `0x60` | 8-byte product version |
| `Ntag21xCommands.Ack` | `0x0A` | write acknowledgement |

## Reading and writing

```csharp
// Pages: 4 bytes each, internally split into 4-page READ commands
byte[] pages = await tag.ReadPagesAsync(startPage: 0, pageCount: 2);
await tag.WritePageAsync(page: 4, new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });

// Absolute byte offsets (page aligned internally)
byte[] bytes = await tag.ReadAbsoluteAsync(byteOffset: 20, count: 10);
await tag.WriteAbsoluteAsync(byteOffset: 20, data);

// User memory: offset 0 is the first byte after page 3
await tag.WriteUserMemoryAsync(offset: 0, payload);
byte[] read = await tag.ReadUserMemoryAsync(offset: 0, payload.Length);
```

Notes:

- `WriteAbsoluteAsync` performs a read-modify-write for partial pages, writing only the
  pages the range touches.
- Writes below byte offset 12 (page 3) are rejected with `NfcProtocolException` —
  manufacturer pages are never modified.
- User memory access outside `Profile.UserMemorySize` throws
  `ArgumentOutOfRangeException`.
- `ReadPagesCoreAsync` issues `READ` in groups of at most four pages and validates that
  every response is long enough, otherwise `NfcUnexpectedResponseException` carries the
  raw bytes.

## Counters, password, signature

```csharp
uint value = await tag.ReadCounterAsync(0x02);          // 24-bit, little-endian

var auth = await tag.AuthenticateAsync(Hex.Decode("11223344"));
// auth.Success, auth.Pack — wrong password returns Success == false, no exception

byte[] signature = await tag.ReadSignatureAsync();      // 32 bytes
```

`AuthenticateAsync` treats a NAK or a short reply as a failed authentication result
rather than an exception, because "wrong password" is an expected outcome.

`ReadSignatureAsync` returns the ECC signature only. Verification is left to the caller:
NTAG21x signs `UID || message` with ECDSA over secp128r1 and NXP's public key. Implement
verification if you need originality assurance.

## NDEF

```csharp
var ndef = await tag.GetNdefTagAsync();                 // formats the CC if it is missing
NdefMessage? current = await ndef.ReadAsync();
await ndef.WriteAsync(NdefMessage.FromText("Hello NFC"));
NdefTagInfo info = await ndef.GetInfoAsync();           // 144/504/888, ReadWrite

await ndef.MakeReadOnlyAsync();                         // irreversible
```

`GetNdefTagAsync(formatIfEmpty: true)` reads page 3; if it is not a valid capability
container it calls `FormatNdefAsync()`, which writes a fresh writable CC sized to the
variant.

`Ntag21xNdefMemory` maps the NDEF region onto the chip: offset 0 is page 3, offset 4 is
the first user byte, and the region is `4 + UserMemorySize` bytes.

### What `MakeReadOnlyAsync` actually does

`Ntag21xTag.MakeReadOnlyAsync` rewrites the capability container with the read-only
access byte (`0x0F`). That is what the NDEF layer observes, and it makes
`NdefTag.WriteAsync` refuse to write.

It does **not** set the static/dynamic lock bytes that permanently lock every user page.
That is a separate, more destructive, variant-specific operation and is deliberately
not performed implicitly. If you need a hardware lock, write the lock pages yourself
with `WriteAbsoluteAsync` after consulting the NTAG21x data sheet.

## CRC handling

The driver reads `INfcTransceiver.CrcHandling` on every exchange:

- `Transparent` — the transport appends and validates the CRC. The driver sends the
  bare command and uses the response as-is (Android `NfcA`, iOS `SendMiFareCommand`).
- `None` — the driver appends `Crc16.WithCrcA(...)` (`CRC_A`) and strips the trailing CRC
  from responses. A four-bit NAK without a valid CRC becomes
  `NfcUnexpectedResponseException` ("NTAG21x command failed (NAK 0x…)"). A transport
  that expects caller-supplied CRCs is the default for the in-memory fake.

There is no per-call override; the transport is the single source of truth.

## Usage pattern

```csharp
await using var session = await scanner.ScanAsync();
if (!Ntag21xTag.IsCandidate(session.Tag)) return;

var tag = await Ntag21xTag.TryConnectAsync(session.Tag);
if (tag is null) return;

var ndef = await tag.GetNdefTagAsync();
await ndef.WriteAsync(NdefMessage.FromUri("https://example.com/from-nfc"));
```

Keep one operation in flight per tag: reader mode and CoreNFC both invalidate the tag
when the session ends or the tag leaves the field.

## References

| Specification | Used for |
| --- | --- |
| [NXP, NTAG213/215/216 product data sheet](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf) | memory map, pages, `GET_VERSION`, `READ_CNT`, `READ_SIG`, NAKs |
| [NFC Forum, Type 2 Tag Operation 1.1](https://nfc-forum.org/specification/) | capability container, NDEF TLV, read-only access byte |
| [NFC Forum, NDEF 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf) | the messages stored in the Type 2 container |
| [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) | NFC-A frames, CRC_A, `READ`/`WRITE` at the transport layer |
