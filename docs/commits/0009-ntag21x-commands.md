# 0009 — The NTAG21x command set and memory profiles

> Commit: `feat(tags): add the NTAG21x command set and memory profiles`
> Scope: `Ntag21xCommands`, `Ntag21xVersion`, `Ntag21xAuthenticationResult`,
> `Ntag21xCounter`, `Ntag21xProfile`.

## The chip family

The NXP NTAG21x family is a MIFARE Ultralight superset. Memory is organised in
4-byte pages:

| Pages | Contents |
| --- | --- |
| 0–1 | manufacturer data: 7-byte UID and two BCC bytes |
| 2 | internal bytes and static lock bytes |
| 3 | NDEF capability container |
| 4 … | user memory |

This commit adds the constants and the layout table; the driver that talks to the
tag arrives in the next commit.

## Commands

[`Ntag21xCommands`](../../src/NfcSharp.Tags/Ntag21x/Ntag21xCommands.cs) names the
commands used by the driver:

| Command | Code | Response |
| --- | --- | --- |
| `GET_VERSION` | `0x60` | 8-byte product version |
| `READ` | `0x30` | four pages (16 bytes) |
| `FAST_READ` | `0x3A` | a page range |
| `WRITE` | `0xA2` | `ACK` (`0x0A`) |
| `COMPATIBILITY_WRITE` | `0xA0` | legacy 16-byte write |
| `READ_CNT` | `0x39` | three little-endian counter bytes |
| `PWD_AUTH` | `0x1B` | two-byte PACK |
| `READ_SIG` | `0x3C` | 32-byte ECC signature |

`Ntag21xVersion.Parse` validates the fixed first byte (`0x00`) and exposes vendor,
product type, subtype, version, storage size and protocol. `IsNxp` checks vendor
`0x04`. `Variant` maps the storage-size byte to the family member:

| Storage size | Variant |
| --- | --- |
| `0x0C` | NTAG213 |
| `0x0E` | NTAG215 |
| `0x0F` | NTAG216 |

`Ntag21xCounter.Parse` reads the 24-bit counter little-endian; `Encode` is the
inverse for tests and tooling. `Ntag21xAuthenticationResult` is a small record with
`Success` and `Pack`, plus a `Failed` singleton.

## Profiles

[`Ntag21xProfile`](../../src/NfcSharp.Tags/Ntag21x/Ntag21xProfile.cs) is a
`readonly record struct` describing one variant:

| Variant | Total pages | User bytes | Config page | Dynamic lock page |
| --- | --- | --- | --- | --- |
| NTAG213 | 45 | 144 | 41 | 40 |
| NTAG215 | 135 | 504 | 131 | 130 |
| NTAG216 | 231 | 888 | 227 | 226 |

The static constants pin the layout the rest of the driver relies on:

- `UserMemoryStartPage = 4`, so user memory starts at byte offset 16;
- `CapabilityContainerPage = 3`, byte offset 12;
- `NdefCapacity` is the whole user memory, because the Type 2 container uses all of
  it.

`For(variant)` returns `default` for `Unknown`, and the driver rejects an unknown
profile at construction.

## References

| Reference | Used for |
| --- | --- |
| [NXP, NTAG213/215/216 data sheet](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf) | command codes, `GET_VERSION` layout, counters, page map |
| [NFC Forum, Type 2 Tag Operation 1.1](https://nfc-forum.org/build/specifications) | page 3 capability container and user-memory start |
| [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) | UID and BCC structure in pages 0–1 |

## How to review it

1. Confirm the storage-size bytes map to the three variants.
2. Confirm the user-memory byte offset is `4 * 4 = 16`.
3. Confirm the config and dynamic-lock pages are consistent with the data sheet.
4. `Ntag21xTests.Profiles_are_page_aligned_and_consistent` checks the table later.

The next commit adds the driver that turns these constants into read, write,
authenticate and NDEF operations.
