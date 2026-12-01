# 0014 — The user guide and topic references

> Commit: `docs: add the README, architecture notes and topic guides`
> Scope: `README.md`, `docs/README.md`, `docs/architecture.md`, `docs/ndef.md`,
> `docs/tags-ntag21x.md`, `docs/protocols.md`, `docs/testing.md`,
> `docs/contributing.md`, `docs/platforms/android.md`, `docs/platforms/ios.md`.

## Two kinds of documentation

The repository now carries two complementary sets:

1. **This directory, `docs/commits/`** — a narrative of how the library was built.
   Each file explains the design of one commit and links the specification it
   implements. Read it top to bottom to review the project; open one file to
   understand a single decision.
2. **The topic guides** — reference material for using the finished library. They
   describe the API as it exists now, not the order in which it was written.

The commit-series files were committed with the code they describe; this commit adds
the reference set and the top-level `README.md`.

## What each page covers

| Page | Contents |
| --- | --- |
| [`README.md`](../../README.md) | overview, package table, requirements, four quick-start paths, build/test status |
| [`docs/README.md`](../README.md) | documentation index and suggested reading order |
| [`docs/architecture.md`](../architecture.md) | layers, dependency graph, capability model, CRC strategy, design decisions |
| [`docs/ndef.md`](../ndef.md) | record model, codec rules, Text/URI records, Type 2 CC/TLV storage |
| [`docs/tags-ntag21x.md`](../tags-ntag21x.md) | NTAG21x memory map, commands, driver API, NDEF formatting and locking |
| [`docs/protocols.md`](../protocols.md) | CRC-16, CRC-8, short APDUs, ISO 14443-3A, ISO 15693 |
| [`docs/testing.md`](../testing.md) | `FakeNfcTag`, `FakeNtag21xTag`, `InMemoryNfcScanner`, test patterns |
| [`docs/contributing.md`](../contributing.md) | build commands, conventions, how to add a driver, record type or platform |
| [`docs/platforms/android.md`](../platforms/android.md) | Android setup, reader mode, permissions, caveats |
| [`docs/platforms/ios.md`](../platforms/ios.md) | CoreNFC setup, entitlements, session handling, caveats |

## Consistency points

- The README and `docs/testing.md` both report the same test count: **97** tests
  (16 protocol, 49 NDEF, 32 tag), with `dotnet build NfcSharp.slnx` clean.
- The ISO/IEC 15693 request-flag table in `docs/protocols.md` matches the corrected
  constants (`0x01` two subcarriers, `0x02` high data rate, `0x04` inventory, `0x20`
  address, `0x40` option).
- Examples show the immutable/fluent style: `NdefMessageBuilder` for messages,
  `NfcScanOptions.Default with { … }` for options.
- The Android and iOS projects are documented but excluded from `NfcSharp.slnx`,
  because they need the mobile workloads.

## References

| Reference | Used for |
| --- | --- |
| [NFC Forum specifications](https://nfc-forum.org/build/specifications) | NDEF, RTD, Type 2, Type 4/5 links |
| [NFC Forum, NDEF 1.0 (mirror)](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf) | NDEF overview |
| [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) | NFC-A/NFC-B |
| [ISO/IEC 7816-4](https://www.iso.org/standard/77180.html) | APDUs |
| [ISO/IEC 15693-3](https://www.iso.org/standard/90286.html) | NFC-V |
| [NXP, NTAG213/215/216 data sheet](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf) | NTAG21x |
| [Android NFC guide](https://developer.android.com/develop/connectivity/nfc) | Android backend |
| [CoreNFC](https://developer.apple.com/documentation/corenfc) | iOS backend |

## How to review it

1. Read `docs/architecture.md` first; it is the map for everything else.
2. Open one topic page and follow its source links to the real code.
3. Read `docs/commits/0001` … `0013` in order to see how the code reached this state.
4. Run `dotnet build NfcSharp.slnx` and `dotnet test NfcSharp.slnx`.
