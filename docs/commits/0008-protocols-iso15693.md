# 0008 — ISO/IEC 15693 framing, CRC-8 and system information

> Commit: `feat(protocols): add ISO 15693 framing, CRC-8 and system information`
> Scope: `Iso15693RequestFlags`, `Iso15693ResponseFlags`, `Iso15693Commands`,
> `Iso15693Frame`, `Iso15693Crc`, `Iso15693SystemInformation`.

## The request frame

Every ISO/IEC 15693 request starts with a flags byte, then a command byte, then
command parameters, and ends with the CRC:

```
flags | command | parameters | CRC-16 (LSB first)
```

[`Iso15693RequestFlags`](../../src/NfcSharp.Protocols/Iso15693.cs) follows ISO/IEC
15693-3:

| Bit | Mask | Flag | Meaning |
| --- | --- | --- | --- |
| 0 | `0x01` | `TwoSubcarriers` | tag answers with two subcarriers (FSK) instead of one (ASK) |
| 1 | `0x02` | `HighDataRate` | 26 kbit/s instead of the low rate |
| 2 | `0x04` | `Inventory` | this is an inventory request |
| 3 | `0x08` | `ProtocolExtension` | protocol extension present |
| 4 | `0x10` | `Select` | only the selected tag answers |
| 5 | `0x20` | `Addressed` | the request carries the 8-byte UID |
| 5 | `0x20` | `InventorySingleSlot` | inventory: one slot; clear it for sixteen |
| 6 | `0x40` | `Option` | response includes the command-specific optional field |

Bit 5 has two meanings depending on whether bit 2 is set, which is why the enum
exposes both names for the same value. The earlier draft of this file used
`0x01/0x02/0x04` for data rate, address and option; those are the subcarrier,
data-rate and inventory bits, so the constants and the test vector were corrected
before this commit.

## Commands

[`Iso15693Commands`](../../src/NfcSharp.Protocols/Iso15693.cs) lists the command
codes used by the library:

| Command | Code |
| --- | --- |
| Inventory | `0x01` |
| Stay Quiet | `0x02` |
| Read Single Block | `0x20` |
| Write Single Block | `0x21` |
| Lock Block | `0x22` |
| Read Multiple Blocks | `0x23` |
| Write Multiple Blocks | `0x24` |
| Select | `0x25` |
| Reset To Ready | `0x26` |
| Write AFI | `0x27` |
| Lock AFI | `0x28` |
| Write DSFID | `0x29` |
| Lock DSFID | `0x2A` |
| Get System Information | `0x2B` |
| Get Multiple Block Security Status | `0x2C` |

## Building and checking frames

[`Iso15693Frame.Build`](../../src/NfcSharp.Protocols/Iso15693.cs) appends the CRC
itself, because ISO 15693 always requires the caller to supply it. There is no
"omit CRC" flag on purpose: unlike NFC-A, the transport cannot choose.

`BuildAddressed` enforces the 8-byte UID, appends the UID CRC-8, then the parameters,
and ORs in `Addressed`. The CRC-8 is the one defined for the UID in addressed mode:
polynomial `x^8 + x^4 + x^3 + x^2 + 1` (`0x1D` after reflection), initial `0xFF`,
final XOR `0xFF`.

`TryValidateResponse` strips the CRC-16. `ReadResponseFlags` reads the response flags
and throws `NfcProtocolException` when the error bit is set, including the error code
from the next byte:

| Response flag | Mask | Meaning |
| --- | --- | --- |
| `Error` | `0x01` | command failed, next byte is the error code |
| `Extension` | `0x08` | protocol extension present |

## System information

[`Iso15693SystemInformation`](../../src/NfcSharp.Protocols/Iso15693SystemInformation.cs)
parses the `Get System Information` response:

```
response flags
information flags   bit 0 DSFID, bit 1 AFI, bit 2 memory size, bit 3 IC reference
UID                 8 bytes
DSFID               optional
AFI                 optional
block size          optional, usually 4
block count - 1     optional, so block count = byte + 1
IC reference        optional
CRC-16
```

`Parse` validates the CRC first, requires at least the flags, information flags and
UID, then consumes only the optional fields whose information flag is set. `MemorySize`
is `blockSize * blockCount` when both are present.

## Tests

The same [`ProtocolTests.cs`](../../tests/NfcSharp.Protocols.Tests/ProtocolTests.cs)
now also contains `Iso15693Tests`:

- a frame with CRC, checking `0x02` for the high data rate;
- an addressed frame with the UID CRC-8;
- system information parsing (36 blocks × 4 bytes = 144 bytes);
- an error response carrying `0x0F`;
- a corrupted response CRC.

## References

| Reference | Used for |
| --- | --- |
| [ISO/IEC 15693-3](https://www.iso.org/standard/90286.html) | request/response flags, commands, CRC-8, system information |
| [ISO/IEC 15693-3 (2026 edition)](https://www.iso.org/standard/90286.html) | current edition referenced by the catalogue |
| [ISO/IEC 15693-2](https://www.iso.org/standard/90285.html) | subcarrier and data-rate encoding |
| [CRC catalogue](https://reveng.sourceforge.io/) | CRC-8 parameters |

## How to review it

1. Check every flag mask against the ISO table above; bit 5 is the one that is easy
   to misread.
2. Confirm `BuildAddressed` inserts the UID CRC-8 at index 10.
3. Confirm `BlockCount` is the stored byte **plus one**.
4. Run `dotnet test tests/NfcSharp.Protocols.Tests`.

The next commit starts the tag drivers with the NTAG21x command set and memory
profiles.
