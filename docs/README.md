# NfcSharp documentation

Start with the [README](../README.md) for an overview and quick-start samples, then
use the pages below.

| Document | Read it when you want to… |
| --- | --- |
| [architecture.md](architecture.md) | understand the layers, dependency graph and why the API looks the way it does |
| [ndef.md](ndef.md) | encode, decode or inspect NDEF messages and Type 2 tag storage |
| [tags-ntag21x.md](tags-ntag21x.md) | work with NTAG213/215/216 tags, pages, counters, passwords or the NDEF container |
| [protocols.md](protocols.md) | build frames by hand: CRC, APDUs, ISO 14443-3A, ISO 15693 |
| [platforms/android.md](platforms/android.md) | wire the Android backend into an app |
| [platforms/ios.md](platforms/ios.md) | wire the CoreNFC adapters into an app |
| [testing.md](testing.md) | test NFC code without hardware |
| [contributing.md](contributing.md) | build, follow the conventions and add a driver, record type or platform |
| [specs/NFCForum-TS-NDEF_1.0.md](specs/NFCForum-TS-NDEF_1.0.md) | NDEF 1.0 technical reference linked to NfcSharp's implementation and tests |
| [commits/](commits/) | follow the library as it was built, one reviewed commit at a time |

## Suggested reading order

1. **Evaluating the library** — [architecture.md](architecture.md), then the
   [README quick start](../README.md#quick-start).
2. **Writing an app** — your platform page, then [ndef.md](ndef.md).
3. **Supporting a new chip** — [contributing.md](contributing.md#adding-a-tag-driver)
   plus [tags-ntag21x.md](tags-ntag21x.md) as the reference driver.
4. **Working on the library itself** — [contributing.md](contributing.md) and
   [testing.md](testing.md).

## Conventions used in these documents

- Code samples assume `using NfcSharp;` where `NfcUid`, `NfcTechnology` or the
  scanner types appear, and `using NfcSharp.Ndef;` for NDEF types.
- Byte values are written in hexadecimal (`0x30`).
- "Type 2" means the [NFC Forum Type 2 Tag Operation](https://nfc-forum.org/specification/)
  container that NTAG21x, MIFARE Ultralight and ST25TN use.
- Public API references point at the source file so you can read the real contract.
