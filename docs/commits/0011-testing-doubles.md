# 0011 — In-memory tags, the NTAG21x emulator and the tag tests

> Commit: `feat(testing): add in-memory tags, an NTAG21x emulator and tests`
> Scope: `FakeNfcTag`, `FakeNtag21xTag`, `InMemoryNfcScanner`, and the three tag
> test files.

## `FakeNfcTag`: a programmable byte pipe

[`FakeNfcTag`](../../src/NfcSharp.Testing/FakeNfcTag.cs) implements both `INfcTag` and
`INfcTransceiver`. The constructor takes a handler:

```csharp
Func<byte[], byte[]> handler
```

so a test can emulate any protocol without a phone. It records `LastRequest`, can be
marked `IsLost` to throw `NfcTagLostException`, and resolves capabilities by checking
`this is T`. `FakeFrame.WithCrc` wraps a payload according to the configured
`NfcCrcHandling`, which keeps tests honest about who appends the CRC.

## `FakeNtag21xTag`: a real command interpreter

[`FakeNtag21xTag`](../../src/NfcSharp.Testing/FakeNtag21xTag.cs) is the workhorse. It
allocates `TotalPages * 4` bytes and initialises:

- the 7-byte UID and the two BCC bytes in pages 0–1;
- page 2 (internal bytes and unlocked static lock bytes);
- the capability container at page 3, unless `formatNdef: false`;
- the config page, password and PACK.

`Execute` decodes the command after stripping the CRC when the transport is `None`,
then dispatches:

| Command | Emulation |
| --- | --- |
| `GET_VERSION` | returns the 8-byte version with the variant's storage byte |
| `READ` | returns 16 bytes from the addressed page |
| `WRITE` | writes one page when it is at or after page 3, returns `ACK` |
| `READ_CNT` | returns the counter registered with `SetCounter` |
| `PWD_AUTH` | compares the four-byte password, returns the PACK |
| `READ_SIG` | returns the 32-byte signature (`SetSignature` overrides it) |

Unknown commands and bad lengths return a one-byte NAK (`0x00`). `Respond` appends a
CRC when `CrcHandling` is `None` (the NTAG default), and leaves it off when the test
asks for `Transparent`. The fake also exposes an `INdefTag` capability lazily through
`Ntag21xNdefMemory`, and `Snapshot` / `PatchMemory` let a test inspect or corrupt the
raw memory.

## `InMemoryNfcScanner`

[`InMemoryNfcScanner`](../../src/NfcSharp.Testing/InMemoryNfcScanner.cs) queues tags
and returns them in order. `Availability` can be set to `Unsupported` or `Disabled` to
exercise the error paths. `PendingCount` and `DisposedSessions` make session lifetime
assertions possible. `ScanContinuouslyAsync` drains the queue and yields a session per
tag.

## The tests

[`Ntag21xTests.cs`](../../tests/NfcSharp.Tags.Tests/Ntag21xTests.cs):

- variant detection through `GET_VERSION` for the three chips;
- manufacturer-page reads and BCC validation;
- page and partial-page user-memory writes;
- range rejection outside the profile;
- password authentication (success and failure) and PACK;
- counters and the ECC signature;
- the transparent-CRC transport;
- fast failure for a non-NTAG tag;
- profile consistency (page alignment, config page below total pages).

[`NdefOnTagTests.cs`](../../tests/NfcSharp.Tags.Tests/NdefOnTagTests.cs) drives the
whole stack:

- write and read a Text message;
- format an unformatted NTAG215 on first use and report 504 bytes;
- `MakeReadOnly` blocks later writes but keeps the content readable;
- the read-only state survives a fresh `NdefTag` view;
- a message that does not fit is rejected;
- an empty container reads as `null`;
- `INdefTag` is returned as the same capability instance each time;
- a three-record message round-trips.

[`ScannerTests.cs`](../../tests/NfcSharp.Tags.Tests/ScannerTests.cs) covers queue order,
the timeout on an empty queue, `TryScanAsync` for unsupported and disabled hardware,
continuous scanning, `NfcScanOptions.Validate`, immutability via `with`, and the
polling-to-technology mask.

## References

| Reference | Used for |
| --- | --- |
| [NXP, NTAG213/215/216 data sheet](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf) | the commands and responses being emulated |
| [NFC Forum, Type 2 Tag Operation 1.1](https://nfc-forum.org/build/specifications) | capability container and TLV behaviour |
| [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) | CRC_A and UID/BCC layout |
| [xUnit documentation](https://xunit.net/) | test framework |

## How to review it

1. Confirm the emulator strips and appends the CRC exactly like the driver expects.
2. Confirm `WRITE` refuses pages below the capability container.
3. Confirm `NdefOnTagTests` exercises format, write, read and lock end to end.
4. Run `dotnet test tests/NfcSharp.Tags.Tests`.

The next commit adds the Android backend.
