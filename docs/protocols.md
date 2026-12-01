# Protocols

`NfcSharp.Protocols` contains the framing primitives you need when a tag driver is not
enough: CRC computation, [ISO 7816-4](https://www.iso.org/standard/77180.html) APDUs,
[ISO 14443-3A](https://www.iso.org/standard/73598.html) constants and
[ISO 15693](https://www.iso.org/standard/90286.html) frames.

All types are static, allocation-light and platform-neutral.

## CRC-16/X-25 (`Crc16`)

Used by [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) (CRC_A),
[ISO/IEC 15693](https://www.iso.org/standard/90286.html) and
[ISO/IEC 18092](https://www.iso.org/standard/71016.html).

| Parameter | Value |
| --- | --- |
| Polynomial | `0x1021` (reflected `0x8408`) |
| Initial value | `0xFFFF` |
| Final XOR | `0xFFFF` |
| Check value (`"123456789"`) | `0x906E` |
| Transmission order | least significant byte first |

```csharp
ushort crc = Crc16.Compute(data);

byte[] frame = Crc16.WithCrc(data);          // data + CRC, LSB first
Crc16.Append(data, destinationSpan);         // into an existing buffer

bool valid = Crc16.Validate(frameWithCrc);
bool stripped = Crc16.TryStrip(frameWithCrc, out var payload);
```

`WithCrc`/`Append` write the CRC in transmission order; `Validate`/`TryStrip` expect the
same order. A frame shorter than two bytes is never valid.

## ISO 15693 CRC-8 (`Iso15693Crc`)

Used for the 8-byte UID in addressed requests.

- Polynomial `x^8 + x^4 + x^3 + x^2 + 1` (reflected `0x1D`), initial `0xFF`, final
  complement.

```csharp
byte uidCrc = Iso15693Crc.Crc8(uid);         // uid must be exactly 8 bytes
```

## APDUs (`ApduCommand`, `ApduResponse`)

Short [ISO/IEC 7816-4](https://www.iso.org/standard/77180.html) command APDUs only
(≤ 255 data bytes).

```csharp
var select = new ApduCommand(0x00, 0xA4, 0x04, 0x00, data, expectedLength: 256);
byte[] apdu = select.ToByteArray();
```

| Case | Shape | Produced when |
| --- | --- | --- |
| 1 | `CLA INS P1 P2` | no data, no `Le` |
| 2 | `CLA INS P1 P2 Le` | no data, `Le` set |
| 3 | `CLA INS P1 P2 Lc Data` | data, no `Le` |
| 4 | `CLA INS P1 P2 Lc Data Le` | data and `Le` |

`Le = 256` encodes as `0x00`, as the standard requires. `Lc` is derived from
`Data.Length`; more than 255 bytes throws.

```csharp
ApduResponse response = ApduResponse.Parse(raw);

response.StatusWord;       // e.g. 0x9000
response.IsSuccess;        // 90 00
response.HasMoreData;      // 61 xx
response.RemainingBytes;   // xx when HasMoreData
response.IsWarning;        // 62 xx or 63 xx
response.Data;             // everything before SW1/SW2

response.ThrowIfFailed("SELECT");   // NfcProtocolException with the status description
```

`Iso7816Status` maps common status words (`0x9000`, `0x6700`, `0x6982`, `0x6985`,
`0x6A82`, `0x6A86`, `0x6D00`, `0x6E00`, …) to readable text. `Parse` requires at least
two bytes.

## ISO/IEC 14443-3 Type A (`Iso14443A`)

Raw anticollision runs inside the NFC controller on every supported platform, so this
type exposes only what callers need:

```csharp
Iso14443A.Sel1;   // 0x93, cascade level 1
Iso14443A.Sel2;   // 0x95
Iso14443A.Sel3;   // 0x97
Iso14443A.Halt;   // 0x50
Iso14443A.WakeUpA;// 0x52

Iso14443A.IsIsoDepCompliant(sak);  // bit 6 (0x20)
Iso14443A.IsNfcCompliant(sak);     // bit 4 (0x10)
```

SAK bit 6 announces [ISO/IEC 14443-4](https://www.iso.org/standard/73599.html) support,
which is what makes [ISO 7816-4](https://www.iso.org/standard/77180.html) APDUs
possible. That is how `AndroidNfcTag` decides whether to hand out an `IsoDep`
transceiver.

## ISO/IEC 15693 (`Iso15693*`)

Follows [ISO/IEC 15693-3](https://www.iso.org/standard/90286.html) for request/response
flags, commands and CRC-8, and
[ISO/IEC 15693-2](https://www.iso.org/standard/90285.html) for the data-rate encoding
behind `HighDataRate`.

### Request flags

| Flag | Value | Meaning |
| --- | --- | --- |
| `TwoSubcarriers` | `0x01` | two subcarriers (FSK) instead of one (ASK) |
| `HighDataRate` | `0x02` | 26 kbit/s |
| `Inventory` | `0x04` | inventory request |
| `ProtocolExtension` | `0x08` | protocol extension present |
| `Select` | `0x10` | only the selected tag answers |
| `Addressed` | `0x20` | address mode: the request carries the 8-byte UID |
| `InventorySingleSlot` | `0x20` | inventory with one slot; clear it for sixteen |
| `Option` | `0x40` | response includes the command-specific optional field |

### Commands

`Inventory 0x01`, `StayQuiet 0x02`, `ReadSingleBlock 0x20`, `WriteSingleBlock 0x21`,
`LockBlock 0x22`, `ReadMultipleBlocks 0x23`, `WriteMultipleBlocks 0x24`,
`Select 0x25`, `ResetToReady 0x26`, `WriteAfi 0x27`, `LockAfi 0x28`, `WriteDsfid 0x29`,
`LockDsfid 0x2A`, `GetSystemInformation 0x2B`,
`GetMultipleBlockSecurityStatus 0x2C`.

### Building frames

ISO 15693 always requires the caller to supply the CRC, so there is no flag to omit it.

```csharp
// flags + command (+ parameters) + CRC
byte[] frame = Iso15693Frame.Build(
    Iso15693RequestFlags.HighDataRate,
    Iso15693Commands.GetSystemInformation);

// addressed: flags | Addressed, UID, CRC8(UID), parameters, CRC
byte[] addressed = Iso15693Frame.BuildAddressed(
    Iso15693RequestFlags.HighDataRate,
    Iso15693Commands.ReadSingleBlock,
    uid,
    new byte[] { 0x04 });
```

`BuildAddressed` requires exactly 8 UID bytes.

### Reading responses

```csharp
if (!Iso15693Frame.TryValidateResponse(raw, out var payload))
{
    // bad CRC
}

Iso15693ResponseFlags flags =
    Iso15693Frame.ReadResponseFlags(payload, out byte errorCode); // throws on Error flag
```

`ReadResponseFlags` throws `NfcProtocolException` with the 15693 error code when the
response `Error` flag (`0x01`) is set, so a successful return always means a
non-error reply.

### System information

```csharp
Iso15693SystemInformation info = Iso15693SystemInformation.Parse(rawFrameWithCrc);

info.Uid;            // 8-byte identifier
info.Dsfid;          // nullable
info.Afi;            // nullable
info.BlockSize;      // nullable, usually 4
info.BlockCount;     // nullable, already +1 as the spec requires
info.MemorySize;     // BlockSize * BlockCount when both are present
info.IcReference;    // nullable
info.InformationFlags;
```

The parser validates the CRC, checks the minimum length, skips absent optional fields
according to the information flags and reports a missing field with a descriptive
`NfcProtocolException`.

## Composition example

Reading a block from an ISO 15693 tag over a raw transceiver:

```csharp
var wire = session.Tag.RequireTransceiver();
var uid = session.Tag.Uid.Span;                 // 8 bytes

byte[] request = Iso15693Frame.BuildAddressed(
    Iso15693RequestFlags.HighDataRate,
    Iso15693Commands.ReadSingleBlock,
    uid,
    new byte[] { 0x00 });

byte[] raw = await wire.TransceiveAsync(request);

// On Android NfcV / iOS ISO 15693 the transport is CrcHandling.None: raw already
// contains the CRC, so validate and strip it.
if (!Iso15693Frame.TryValidateResponse(raw, out var payload))
{
    throw new NfcProtocolException("Bad ISO 15693 response CRC.");
}

var flags = Iso15693Frame.ReadResponseFlags(payload, out _);
byte[] block = payload[1..].ToArray();
```

Keep [architecture.md](architecture.md#3-crc-handling-is-negotiated-never-assumed) in
mind: always check `wire.CrcHandling` before deciding whether to append or strip a CRC.

## References

| Specification | Used for |
| --- | --- |
| [ISO/IEC 13239:2002](https://www.iso.org/standard/37010.html) | CRC-16/X-25 polynomial and transmission order |
| [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) | CRC_A, SEL/HALT/WUPA, SAK bits, UID/BCC |
| [ISO/IEC 14443-4](https://www.iso.org/standard/73599.html) | transmission protocol behind `IsoDep` |
| [ISO/IEC 15693-2](https://www.iso.org/standard/90285.html) | subcarrier and data-rate encoding |
| [ISO/IEC 15693-3](https://www.iso.org/standard/90286.html) | request/response flags, commands, CRC-8, system information |
| [ISO/IEC 7816-4](https://www.iso.org/standard/77180.html) | command APDU cases, `Le`, status words |
| [ISO/IEC 18092](https://www.iso.org/standard/71016.html) | NFC-F identifier and SAK bit |
| [NFC Forum specifications](https://nfc-forum.org/build/specifications) | official index for the NFC Forum documents |
