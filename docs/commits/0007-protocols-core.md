# 0007 — CRC-16, short APDUs and ISO 14443-3A helpers

> Commit: `feat(protocols): add CRC-16, APDUs and ISO 14443-3A helpers`
> Scope: `Crc16`, `ApduCommand`, `ApduResponse`, `Iso7816Status`, `Iso14443A`.

## CRC-16/X-25

[`Crc16`](../../src/NfcSharp.Protocols/Crc16.cs) implements the reflected CRC used by
ISO/IEC 14443-3 (`CRC_A`), ISO/IEC 15693 and ISO/IEC 18092:

| Parameter | Value |
| --- | --- |
| polynomial | `0x1021` (reflected `0x8408`) |
| initial value | `0xFFFF` |
| final XOR | `0xFFFF` |
| check value for `"123456789"` | `0x906E` |

The bit loop is the textbook reflected form: XOR the byte into the low bits, shift
right, XOR with `0x8408` when the shifted-out bit was 1. `Compute` returns the final
value; `Append` writes it **least significant byte first**, which is the order the
frame carries it; `Validate` recomputes over the frame minus its last two bytes;
`TryStrip` returns the payload when valid.

`CheckValue` is a constant, and the test uses it, so a refactor that changes a
parameter cannot go unnoticed.

## Short ISO/IEC 7816-4 APDUs

[`ApduCommand`](../../src/NfcSharp.Protocols/ApduCommand.cs) encodes the four short
command cases:

| Case | Layout |
| --- | --- |
| 1 | `CLA INS P1 P2` |
| 2 | `CLA INS P1 P2 Le` |
| 3 | `CLA INS P1 P2 Lc data` |
| 4 | `CLA INS P1 P2 Lc data Le` |

Only short APDUs are supported: `Lc` is one byte, so data is limited to 255 bytes.
`Le` is `0..256`; 256 is encoded as `0x00`, as the standard requires. An omitted `Le`
means "no Le", which is different from `Le = 0`.

[`ApduResponse`](../../src/NfcSharp.Protocols/ApduResponse.cs) splits a raw response
into data plus `SW1 SW2`:

- `StatusWord` is `(SW1 << 8) | SW2`;
- `IsSuccess` is `0x9000`;
- `HasMoreData` / `RemainingBytes` handle `61 xx`, where the card has more data
  available and the host should issue `GET RESPONSE`;
- `IsWarning` covers `62 xx` and `63 xx`;
- `ThrowIfFailed(operation)` raises `NfcProtocolException` with the status word and a
  description.

[`Iso7816Status`](../../src/NfcSharp.Protocols/Iso7816Status.cs) names the common
status words (`9000`, `6700`, `6982`, `6985`, `6A82`, `6A83`, `6A86`, `6A88`, `6D00`,
`6E00`, `6300`) and `Describe` turns them into readable text.

## ISO 14443-3A constants

[`Iso14443A`](../../src/NfcSharp.Protocols/Iso14443A.cs) exposes the pieces user code
actually needs:

- cascade select commands `SEL1 = 0x93`, `SEL2 = 0x95`, `SEL3 = 0x97`;
- `HALT = 0x50`, `WUPA = 0x52`;
- SAK bit 6 (`0x20`) announces ISO/IEC 14443-4 support, which is what makes ISO 7816-4
  APDUs possible;
- SAK bit 4 (`0x10`) announces ISO/IEC 18092 (NFC) compliance.

Raw anticollision is performed by the NFC controller on every supported platform, so
this type deliberately stops at the constants and the two SAK predicates.

## Tests

The protocol tests are split across two commits. This one adds
[`ProtocolTests.cs`](../../tests/NfcSharp.Protocols.Tests/ProtocolTests.cs) with:

- `Crc16Tests`: the check value, little-endian trailer and corruption rejection;
- `ApduTests`: cases 1–4, `Le = 256`, response parsing, `61 xx`, `ThrowIfFailed`, and a
  too-short response.

ISO 15693 tests arrive with the next commit.

## References

| Reference | Used for |
| --- | --- |
| [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) | CRC_A, SEL/HALT/WUPA, SAK bits |
| [ISO/IEC 7816-4](https://www.iso.org/standard/77180.html) | command cases, `Le`, status words |
| [ISO/IEC 18092](https://www.iso.org/standard/71016.html) | NFC SAK bit |
| [CRC-16/X-25 catalogue entry](https://reveng.sourceforge.io/crc-catalogue/16.htm#crc.cat.crc-16-x-25) | polynomial and check value |

## How to review it

1. Recompute the `"123456789"` check value; it must be `0x906E`.
2. Confirm the CRC trailer is LSB first.
3. Confirm `Le = 256` becomes `0x00` and "no Le" omits the byte.
4. Run `dotnet test tests/NfcSharp.Protocols.Tests`.

The next commit adds ISO/IEC 15693 framing and system information.
