# Testing

The library is designed so the whole stack — NDEF, Type 2 storage and the NTAG21x
driver — runs under `dotnet test` with no phone and no tag.

```shell
dotnet test NfcSharp.slnx

# one project
dotnet test tests/NfcSharp.Ndef.Tests

# one test
dotnet test tests/NfcSharp.Ndef.Tests --filter "FullyQualifiedName~Roundtrips_text_record"

# coverage (coverlet.collector is already referenced)
dotnet test tests/NfcSharp.Ndef.Tests --collect:"XPlat Code Coverage"
```

Test projects use xUnit (`xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`,
`coverlet.collector`) and `CsCheck` for property-based tests (all centrally versioned in
`Directory.Packages.props`).

| Project | References |
| --- | --- |
| `tests/NfcSharp.Ndef.Tests` | Abstractions, Ndef |
| `tests/NfcSharp.Protocols.Tests` | Abstractions, Protocols |
| `tests/NfcSharp.Tags.Tests` | Abstractions, Ndef, Protocols, Tags, Testing |
| `tests/NfcSharp.PropertyBased.Tests` | Abstractions, Ndef, Protocols, Tags, Testing |

## In-memory doubles

### `FakeNfcTag` — programmable tag

```csharp
var tag = new FakeNfcTag(
    new NfcUid(new byte[] { 1, 2, 3, 4 }),
    NfcTechnology.NfcA,
    request => responseFor(request),          // your protocol implementation
    crcHandling: NfcCrcHandling.Transparent);

await wire.TransceiveAsync(Hex.Decode("3000"));
Assert.Equal(Hex.Decode("3000"), tag.LastRequest);

tag.IsLost = true;                            // next transceive throws NfcTagLostException
```

It is both `INfcTag` and `INfcTransceiver`, so it also answers
`TryGetCapability<INfcTransceiver>`. The handler receives the raw
request frame and returns the raw response frame; `FakeFrame.WithCrc(handling, payload)`
builds a CRC-framed response when the fake is configured with `CrcHandling.None`.

### `FakeNtag21xTag` — full NTAG21x emulator

The workhorse of the suite: it implements `GET_VERSION`, `READ` (16 bytes, zero padded
past the end of memory, rejecting `page >= TotalPages`), `WRITE` (rejects pages before 3,
at/after `TotalPages`, and password-protected pages before `PWD_AUTH`, with OTP bit
irreversibility on page 3), `READ_CNT`, `PWD_AUTH`, and `READ_SIG`, all with `CRC_A`
handling.

```csharp
var fake = new FakeNtag21xTag(Ntag21xVariant.Ntag216);   // NTAG213 by default
fake.Driver;                                             // pre-bound Ntag21xTag
fake.Uid;                                                // 04A1B2C3D4E580 by default
fake.Profile;                                            // pages, user memory, config
fake.CrcHandling = NfcCrcHandling.Transparent;           // default is None
fake.SetCounter(0x02, 1234);
fake.SetSignature(new byte[32]);
fake.PatchMemory(offset, bytes);                         // bypasses protocol + CRC
byte[] image = fake.Snapshot();
fake.Authenticated;                                      // set by a successful PWD_AUTH
```

Constructor options:

```csharp
new FakeNtag21xTag(
    variant: Ntag21xVariant.Ntag215,
    uid: Hex.Decode("04A1B2C3D4E580"),   // must be 7 bytes
    formatNdef: true,                     // writes a valid capability container
    password: Hex.Decode("11223344"),     // optional, 4 bytes
    pack: 0x1A2B);
```

It also exposes `INdefTag` as a capability, backed by `NdefTag` +
`Ntag21xNdefMemory`, so `tag.RequireCapability<INdefTag>()` works exactly as on a
device.

### `InMemoryNfcScanner`

```csharp
await using var scanner = new InMemoryNfcScanner(first, second);

Assert.Same(first, await scanner.ScanAsync());        // FIFO
scanner.Enqueue(third);
Assert.Equal(0, scanner.PendingCount);
Assert.Equal(1, scanner.DisposedSessions);            // after sessions are disposed

// Simulate hardware states
scanner.Availability = NfcAvailability.Unsupported;   // TryScanAsync → null
```

An empty (or non-matching) queue throws `NfcScanTimeoutException`, mirroring a timed-out
scan. Both `ScanAsync` and `ScanContinuouslyAsync` validate `NfcScanOptions`, check
`Availability`, and filter queued tags by `options.Polling`; `ScanContinuouslyAsync`
yields matching tags until the queue is empty or the token is cancelled.

## Test patterns

**Golden bytes.** Assert exact wire output; this catches flag/length regressions that
round-trips would hide.

```csharp
Assert.Equal(Hex.Decode("D101085402656E68656C6C6F"),
             NdefMessage.FromText("hello").ToByteArray());
```

**Round-trip.** Encode then parse and compare structurally (`NdefMessage` and
`NdefRecord` implement value equality).

```csharp
var message = NdefMessage.FromUri("https://example.com/a");
Assert.Equal(message, NdefMessage.Parse(message.ToByteArray()));
```

**Malformed input.** Prefer `[Theory]` with hex strings; assert `TryParse` returns
`false` and `Parse` throws `NfcProtocolException`.

**Both CRC modes.** Every driver path must be exercised with
`CrcHandling = Transparent` and `None`; the NTAG21x suite already does this.

**Negative paths.** Assert the specific exception type and, where useful, the message
content (for example that an [ISO 7816](https://www.iso.org/standard/77180.html)
failure mentions `6A82`).

**Style.** Test names use `Method_condition_expectation` with underscores, and tests are
grouped in classes named after the unit (`NdefMessageCodecTests`, `Ntag21xTests`).

## Current status

`dotnet test NfcSharp.slnx` passes all **161** tests:

| Project | Result |
| --- | --- |
| `NfcSharp.Protocols.Tests` | 31/31 |
| `NfcSharp.Ndef.Tests` | 77/77 |
| `NfcSharp.Tags.Tests` | 44/44 |
| `NfcSharp.PropertyBased.Tests` | 9/9 |

Coverage includes NDEF encoding/decoding (golden bytes, round-trips, chunked encoding
and reassembly, malformed input), well-known records, the fluent builders and defensive
copying, Type 2 capability container and TLV storage, protocol primitives (`CRC_A`,
CRC-16/X-25, APDUs, ISO 14443-3A SAK, ISO 15693), the NTAG21x driver in both CRC modes,
property-based invariants, and scanner behaviour.
