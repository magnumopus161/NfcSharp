# NfcSharp

Cross-platform, UI-agnostic NFC and NDEF library for .NET 10.

NfcSharp keeps the wire formats separate from the hardware. NDEF encoding, CRC and
framing are plain, dependency-free C# that runs anywhere (including a unit test), while
platform backends adapt Android reader mode and Apple CoreNFC onto one small
abstraction.

```csharp
using NfcSharp.Ndef;

var message = NdefMessage.FromUri("https://example.com/nfc"); // no hardware needed
byte[] raw  = message.ToByteArray();                           // D1 01 0A 55 ...

var parsed = NdefMessage.Parse(raw);
Console.WriteLine(UriRecord.Parse(parsed.Records[0]).Uri);     // https://example.com/nfc
```

## Features

- **NDEF 1.0 codec** — multi-record messages, long and short records, record ids,
  chunked encoding and reassembly, strict validation, structural equality.
- **Well-known records** — Text (`T`, UTF-8 and UTF-16) and URI (`U`, full 36 entry
  prefix compression table), plus factories for MIME, external, absolute-URI and
  unknown records.
- **Immutable values, fluent builders** — messages and records never change after
  construction, builders chain, and options are records you derive with `with`.
- **Type 2 NDEF storage** — capability container (CC) and NDEF TLV codec, with an
  `INdefMemory` seam so the same logic drives NTAG21x and any future Type 2 chip.
- **NTAG21x driver** — NTAG213/215/216 auto-detection through `GET_VERSION`, page and
  byte level read/write, counters, `PWD_AUTH`, `READ_SIG` and NDEF read/write/lock.
- **Protocol helpers** — CRC-16/X-25 and ISO 14443-3A `CRC_A`, short APDUs, ISO 14443-3A
  SAK helpers, ISO 15693 frame building and system information parsing.
- **Transport-neutral CRC handling** — a single `NfcCrcHandling` flag lets one tag
  driver run on controllers that append the CRC and on those that expect the caller to.
- **Capability-based tags** — `INfcTag` exposes only identity plus optional
  `INfcTransceiver` / `INdefTag` capabilities, so unsupported features are absent
  instead of throwing `NotImplementedException`.
- **Deterministic testing** — in-memory tags, a full NTAG21x emulator and a fake
  scanner let the whole stack run under `dotnet test`.
- **Native AOT and trimming safe** — no reflection, `Activator`, `dynamic` or run-time
  serialization; the portable projects build with `IsAotCompatible` and the trim/AOT
  analyzers on, so a regression fails the build instead of the publish.

## Packages

| Project | Target | What it does |
| --- | --- | --- |
| [`NfcSharp.Abstractions`](src/NfcSharp.Abstractions) | `net10.0` | `INfcScanner`, `INfcTag`, `INfcTransceiver`, `NfcUid`, `NfcTechnology`, exceptions, hex helpers |
| [`NfcSharp.Ndef`](src/NfcSharp.Ndef) | `net10.0` | NDEF model, binary codec, well-known records, Type 2 CC/TLV, `NdefTag` |
| [`NfcSharp.Protocols`](src/NfcSharp.Protocols) | `net10.0` | CRC-16 (X-25 & `CRC_A`), APDU, ISO 14443-3A, ISO 15693 |
| [`NfcSharp.Tags`](src/NfcSharp.Tags) | `net10.0` | Tag drivers, currently the NTAG21x family |
| [`NfcSharp.Testing`](src/NfcSharp.Testing) | `net10.0` | In-memory tags, NTAG21x emulator, fake scanner |
| [`NfcSharp.Platform.Android`](src/NfcSharp.Platform.Android) | `net10.0-android` (API 21+) | Reader-mode scanner, technology mapping, transceivers, NDEF |
| [`NfcSharp.Platform.iOS`](src/NfcSharp.Platform.iOS) | `net10.0-ios` (13.0+) | CoreNFC tag, NDEF and transceiver adapters |

The Android and iOS projects live under `src/` but are intentionally **not** part of
`NfcSharp.slnx`, so the solution builds on any machine without the mobile workloads.

## Requirements

- .NET SDK **10.0.401** or newer (`global.json` pins `10.0.401` with
  `rollForward: latestFeature`).
- Mobile backends additionally need the matching workloads:
  `dotnet workload install android ios`.
- Building the iOS project requires macOS with Xcode; the core projects build on
  Windows, Linux and macOS.

## Quick start

### 1. Encode and decode NDEF without hardware

```csharp
using NfcSharp.Ndef;

var message = new NdefMessageBuilder()
    .AddText("Xin chào", "vi")
    .AddUri("https://example.com/nfc")
    .AddMimeText("""{"n":1}""", "application/json")
    .Build();

byte[] bytes = message.ToByteArray();
NdefMessage roundTripped = NdefMessage.Parse(bytes);

Console.WriteLine(roundTripped.Count);                          // 3
Console.WriteLine(TextRecord.Parse(roundTripped.Records[0]).Text); // Xin chào
```

Every value is immutable: a message never changes after `Build()`, and scan options are
derived with `with` rather than mutated.

```csharp
var options = NfcScanOptions.Default with { Timeout = TimeSpan.FromSeconds(10) };
```

Try `NdefMessage.TryParse` when the bytes come from a tag and may be malformed: it
returns `false` instead of throwing `NfcProtocolException`.

### 2. Read a tag on Android

```csharp
using NfcSharp;
using NfcSharp.Ndef;
using NfcSharp.Platform.Android;

await using var scanner = new AndroidNfcScanner(activity);

await using var session = await scanner.ScanAsync(
    new NfcScanOptions { AlertMessage = "Hold a tag near the phone" });

var ndef = session.Tag.RequireCapability<INdefTag>();
NdefMessage? message = await ndef.ReadAsync();
```

The returned `NfcTagSession` owns the platform session, so the tag stays reachable
until it is disposed. Always `await using` it.

### 3. Drive an NTAG21x directly

```csharp
using NfcSharp.Ndef;
using NfcSharp.Tags.Ntag21x;

var ntag = await Ntag21xTag.ConnectAsync(session.Tag); // probes GET_VERSION
Console.WriteLine($"{ntag.Variant}: {ntag.Profile.UserMemorySize} user bytes");

var ndef = await ntag.GetNdefTagAsync();                // formats the CC if missing
await ndef.WriteAsync(NdefMessage.FromText("Hello NFC"));
```

### 4. Test the whole stack in memory

```csharp
using NfcSharp.Ndef;
using NfcSharp.Testing;

var fake = new FakeNtag21xTag();
var ndef = await fake.Driver.GetNdefTagAsync();

await ndef.WriteAsync(NdefMessage.FromText("hello"));

Assert.Equal("hello", TextRecord.Parse((await ndef.ReadAsync())!.Records[0]).Text);
```

## Documentation

| Document | Contents |
| --- | --- |
| [docs/README.md](docs/README.md) | Documentation index |
| [docs/architecture.md](docs/architecture.md) | Layers, dependency graph, design decisions |
| [docs/ndef.md](docs/ndef.md) | NDEF model, codec rules, well-known records, Type 2 storage |
| [docs/tags-ntag21x.md](docs/tags-ntag21x.md) | NTAG21x memory map, commands, driver API |
| [docs/protocols.md](docs/protocols.md) | CRC, APDU, ISO 14443-3A and ISO 15693 helpers |
| [docs/platforms/android.md](docs/platforms/android.md) | Android setup, reader mode, caveats |
| [docs/platforms/ios.md](docs/platforms/ios.md) | CoreNFC setup, session handling, caveats |
| [docs/testing.md](docs/testing.md) | Fakes, test patterns, coverage |
| [docs/contributing.md](docs/contributing.md) | Build, conventions, extending the library |

## Build and test

```shell
dotnet build NfcSharp.slnx
dotnet test  NfcSharp.slnx

# single project, with coverage
dotnet test tests/NfcSharp.Protocols.Tests --collect:"XPlat Code Coverage"
```

## Project status

**Implemented**

- NDEF encode/decode including chunked encoding and reassembly, Text and URI well-known records.
- Type 2 capability container, TLV codec and the `NdefTag` NDEF layer.
- CRC-16/X-25 and ISO 14443-3A `CRC_A`, short APDUs, ISO 14443-3A SAK helpers, ISO 15693 framing and system info.
- NTAG21x driver (NTAG213/215/216) with NDEF support and read-only lock.
- In-memory test doubles: `FakeNfcTag`, `FakeNtag21xTag`, `InMemoryNfcScanner`.
- Android backend (reader mode, NfcA/B/F/V, IsoDep, MifareUltralight, NDEF).
- iOS adapters for CoreNFC tags, NDEF and transceivers.

**Not implemented yet**

- An iOS `INfcScanner` (only the CoreNFC tag/NDEF/transceiver adapters exist).
- NDEF Type 4 (APDU file) and Type 5 (ISO 15693) containers.
- NTAG21x ECC originality signature verification.
- MIFARE Classic and standalone MIFARE Ultralight drivers.
- APDU chaining and ISO-DEP activation parameter control.
- NuGet packaging/release automation.

**Build status**

`dotnet build NfcSharp.slnx` is clean (0 warnings, 0 errors) and
`dotnet test NfcSharp.slnx` passes all **161** tests — 31 protocol, 77 NDEF, 44 tag and 9
property-based tests.

## References

- NFC Forum, *URI Record Type Definition* — [NFCForum-TS-RTD_URI_1.0](https://berlin.ccc.de/~starbug/felica/NFCForum-TS-RTD_URI_1.0.pdf)
- NFC Forum, *NDEF 1.0* — [NFCForum-TS-NDEF_1.0](https://nfc-forum.org/specification/)
- NFC Forum, *Type 2 Tag Operation* — [NFCForum-TS-Type-2-Tag_1.1](https://nfc-forum.org/specification/)
- NXP, *NTAG213/215/216 Product Data Sheet* — [NTAG21x](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf)
- [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html),
  [ISO/IEC 15693-3](https://www.iso.org/standard/90286.html),
  [ISO/IEC 7816-4](https://www.iso.org/standard/77180.html)
- [RFC 2046](https://datatracker.ietf.org/doc/html/rfc2046) (media types),
  [RFC 3986](https://datatracker.ietf.org/doc/html/rfc3986) (URIs),
  [RFC 5646](https://datatracker.ietf.org/doc/html/rfc5646) (language tags)

## License

No license file has been added to this repository yet. Add one before publishing
packages or accepting external contributions.
