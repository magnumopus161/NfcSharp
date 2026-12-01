# Architecture

NfcSharp is split so that everything that can be tested without hardware is, and
everything that cannot be is a thin adapter.

## Layers

```
             ┌──────────────────────────────────────────────┐
  platform   │ NfcSharp.Platform.Android   NfcSharp.Platform.iOS │
  adapters   │ reader mode / CoreNFC → INfcScanner, INfcTag │
             └───────────────────────┬──────────────────────┘
                                     │ implements contracts
             ┌───────────────────────▼──────────────────────┐
  drivers    │ NfcSharp.Tags (NTAG21x)                      │
             │ NfcSharp.Ndef (NdefTag over INdefMemory)     │
             └───────────────────────┬──────────────────────┘
                                     │ uses
             ┌───────────────────────▼──────────────────────┐
  contracts  │ NfcSharp.Abstractions                        │
             │ INfcScanner, INfcTag, INfcTransceiver, uid,  │
             │ technology flags, exceptions, hex            │
             └──────────────────────────────────────────────┘
                                     ▲
             ┌───────────────────────┴──────────────────────┐
  wire       │ NfcSharp.Protocols: CRC-16/X-25, CRC-8, APDU,│
  formats    │ ISO 14443-3A, ISO 15693                      │
             └──────────────────────────────────────────────┘
```

## Dependency graph

```
NfcSharp.Testing ──► Tags ──► Ndef ──► Abstractions
        │             │        │
        │             └► Protocols ──► Abstractions
        └──────────────────────────────► (all of the above)

NfcSharp.Platform.Android ──► Abstractions, Ndef
NfcSharp.Platform.iOS     ──► Abstractions, Ndef, Protocols
```

There are no third-party runtime dependencies. `NfcSharp.Protocols` and
`NfcSharp.Abstractions` have no project references at all beyond each other, so they
can be consumed independently.

## Design decisions

### 1. Capabilities instead of feature flags or `NotImplementedException`

`INfcTag` guarantees only identity, a technology bitmap and a diagnostic label.
Everything else is a capability retrieved through `TryGetCapability<T>`:

```csharp
if (tag.TryGetCapability<INfcTransceiver>(out var wire))
{
    var response = await wire.TransceiveAsync(Hex.Decode("3000"));
}
```

A tag that cannot do raw I/O simply does not expose `INfcTransceiver`. Callers that
require it use the throwing helpers (`RequireTransceiver`, `RequireCapability<T>`),
which produce a useful `NfcUnsupportedException` naming the UID and platform type.

This keeps `NfcSharp.Platform.iOS` honest: `NFCNDEFReaderSession` tags only carry
NDEF, so `IosNdefOnlyTag` exposes `INdefTag` and nothing else.

The lookup is generic on purpose. There is no `GetCapability(Type)` overload: a
`Type`-based call hides the capability set from the trimmer and the native AOT
compiler, while `TryGetCapability<T>` is a statically visible instantiation. The
portable projects build with `IsAotCompatible` enabled so this stays true.

### 2. The session owns the tag

Both Android reader mode and CoreNFC invalidate a tag when their session ends. A tag
therefore never outlives the `NfcTagSession` that produced it:

```csharp
await using var session = await scanner.ScanAsync();
var tag = session.Tag;          // valid here
// disposed → the tag handle must not be used again
```

`NfcTagSession.DisposeAsync` is idempotent and delegates to the platform teardown.

### 3. CRC handling is negotiated, never assumed

The messiest cross-platform detail is who appends the
[ISO/IEC 13239](https://www.iso.org/standard/37010.html) CRC:

| Transport | `CrcHandling` |
| --- | --- |
| Android `NfcA`, `IsoDep`, `NfcB`, `NfcF`, `MifareUltralight` | `Transparent` |
| Android `NfcV` | `None` |
| iOS `SendMiFareCommand` | `Transparent` |
| iOS ISO 7816 `SendCommand` | `Transparent` |
| iOS ISO 15693 `SendRequest` | `None` |

`INfcTransceiver.CrcHandling` states the contract, and drivers read it instead of
hardcoding a platform. `Ntag21xTag` works unchanged on Android and iOS because of this
flag, and the test suite exercises both paths.

### 4. NDEF logic has no I/O

`NdefTag` contains all Type 2 logic — capability container parsing, TLV scanning,
capacity checks, read-only handling — and talks to the tag exclusively through
`INdefMemory`:

```csharp
public interface INdefMemory
{
    int Size { get; }
    Task<byte[]> ReadAsync(int offset, int count, CancellationToken ct = default);
    Task WriteAsync(int offset, ReadOnlyMemory<byte> data, CancellationToken ct = default);
    Task MakeReadOnlyAsync(CancellationToken ct = default);
}
```

Offset `0` is the first capability container byte. `Ntag21xNdefMemory` maps that to
page 3 of the chip; a future Type 4 implementation can map it to APDU file reads.
Because `NdefTag` performs no I/O of its own, it is fully covered by in-memory tests.

### 5. One exception family, normalized at the platform edge

Every failure surfaces as an `NfcException` subclass:

| Exception | Meaning |
| --- | --- |
| `NfcUnsupportedException` | hardware or tag cannot do the operation |
| `NfcDisabledException` | NFC is switched off |
| `NfcScanTimeoutException` | no tag arrived in time |
| `NfcTagLostException` | the tag left the field mid-exchange |
| `NfcProtocolException` | frame or NDEF structure violated the spec |
| `NfcUnexpectedResponseException` | a syntactically fine but semantically wrong reply (carries `Response`) |

Platform adapters translate native errors at the boundary — Android
`Java.IO.IOException`, iOS `NSError`/`NFCReaderError` — so application code never sees
platform-specific types. Cancellation stays as `OperationCanceledException`/
`TaskCanceledException`, which .NET callers expect.

### 6. Deterministic memory layout assumptions

Tag profiles are `readonly record struct`s with page boundaries and byte offsets
expressed once (`Ntag21xProfile`). Drivers never recompute them, and tests assert the
invariants (page aligned user memory, config page after dynamic lock page, …).

### 7. Immutable data, fluent construction

Nothing in the data model changes after construction. Records copy the buffers they
receive, `NdefMessage` copies the record list, and `NfcScanOptions` is a record so
variants are derived with `with`. Multi-step assembly goes through builders
(`NdefMessageBuilder`, `NdefRecordBuilder`) that chain and return an immutable value
from `Build()`.

The result is cheap reasoning: a message handed to `WriteAsync` cannot be altered by
another thread or by a caller who still holds the source array, and tests can compare
messages structurally.

## Threading

- All public I/O is `async` with `CancellationToken` and `ConfigureAwait(false)`.
- Android `Transceive` is blocking, so the adapter pushes it onto the thread pool with
  `Task.Run` and cancels before starting.
- CoreNFC completion handlers bridge to `TaskCompletionSource` with
  `RunContinuationsAsynchronously`, and cancellation is registered explicitly.
- `Ntag21xTag` and `NdefTag` are not thread-safe; issue one operation at a time per
  session.

## Where to add things

| Need | Place |
| --- | --- |
| New tag chip | `src/NfcSharp.Tags/<Family>/` (+ a fake in `NfcSharp.Testing`) |
| New NDEF record type | `src/NfcSharp.Ndef/` alongside `TextRecord`/`UriRecord` |
| New protocol primitive | `src/NfcSharp.Protocols/` |
| New platform | `src/NfcSharp.Platform.<Platform>/` implementing `INfcScanner`/`INfcTag` |
| New contract | `src/NfcSharp.Abstractions/` (keep it platform-neutral) |

Details and checklists: [contributing.md](contributing.md).
