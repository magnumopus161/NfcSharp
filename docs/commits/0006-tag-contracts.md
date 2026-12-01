# 0006 — Tag, transceiver and scanner contracts

> Commit: `feat(abstractions): add tag, transceiver and scanner contracts`
> Scope: `NfcTechnology`, `INfcTag`, `INfcTransceiver`, `INfcScanner`,
> `NfcTagSession`, `NfcScanOptions`.

## Why the contracts are separate from the backends

The NDEF layer is pure byte manipulation. This commit defines what a *tag* is, so the
platform backends (Android, iOS) and the in-memory fakes can plug into the same
surface. The namespace is `NfcSharp`, because these types are the public vocabulary
of the library.

## `INfcTag`: identity plus capabilities

[`INfcTag`](../../src/NfcSharp.Abstractions/INfcTag.cs) exposes only three things that
every platform can provide:

```
NfcUid Uid
NfcTechnology Technologies
string? PlatformTagType
TryGetCapability<T>(out T?)
GetCapability(Type)
```

Optional features are **capability objects**, not methods on the tag. A tag that
cannot send raw frames simply does not return an `INfcTransceiver`; it does not
throw `NotImplementedException`. The extensions make this ergonomic:

- `GetTransceiver()` returns the transceiver or `null`;
- `RequireTransceiver()` throws `NfcUnsupportedException`;
- `RequireCapability<T>()` does the same for any capability;
- `HasTechnology()` tests the `[Flags]` bitmap.

[`NfcTechnology`](../../src/NfcSharp.Abstractions/NfcTechnology.cs) mirrors Android
`TagTechnology` and CoreNFC tag kinds one-to-one (`NfcA`, `NfcB`, `NfcF`, `NfcV`,
`IsoDep`, `MifareClassic`, `MifareUltralight`, `Ndef`, `NdefFormatable`).

## `INfcTransceiver`: raw bytes and the CRC question

[`INfcTransceiver`](../../src/NfcSharp.Abstractions/INfcTransceiver.cs) is a single
`TransceiveAsync(ReadOnlyMemory<byte>)`. The important part is
`NfcCrcHandling`:

| Value | Behaviour | Who does this |
| --- | --- | --- |
| `Transparent` | controller appends and strips the CRC | Android `NfcA`/`IsoDep`/`NfcB`/`NfcF`, CoreNFC `SendMiFareCommand` |
| `None` | caller supplies the CRC, response contains it | Android `NfcV`, CoreNFC `SendCustomCommand` |

This one flag is why a driver such as `Ntag21xTag` can run unchanged on both
platforms: it asks the transport, not a `#if`, whether to append the CRC. Getting this
wrong produces frames that look valid but are rejected by the tag, so it is part of
the public contract and is documented on the interface.

## `INfcScanner` and `NfcTagSession`

[`INfcScanner`](../../src/NfcSharp.Abstractions/INfcScanner.cs) is UI-agnostic:

```
NfcAvailability Availability
Task<NfcTagSession> ScanAsync(NfcScanOptions?, CancellationToken)
IAsyncEnumerable<NfcTagSession> ScanContinuouslyAsync(...)
```

iOS presents its own system sheet, so scanning needs no view reference; Android
attaches reader mode to the `Activity` supplied at construction. `TryScanAsync`
returns `null` when the device is unsupported or disabled, which keeps app startup
code free of try/catch.

[`NfcTagSession`](../../src/NfcSharp.Abstractions/NfcTagSession.cs) pairs a tag with
the platform session that keeps it reachable. Both Android reader mode and CoreNFC
invalidate a tag when their session ends, so the session must be disposed (with
`await using`) before the tag goes out of scope. `DisposeAsync` is idempotent: it
clears the callback before invoking it.

## `NfcScanOptions`

[`NfcScanOptions`](../../src/NfcSharp.Abstractions/NfcScanOptions.cs) is a sealed
record with `init` properties, so callers derive a modified copy with `with` instead
of mutating shared state:

```csharp
var options = NfcScanOptions.Default with { Timeout = TimeSpan.FromSeconds(10) };
```

| Property | Default | Purpose |
| --- | --- | --- |
| `AlertMessage` | `null` | OS prompt |
| `Polling` | `All` | which technologies to poll |
| `PreferNdefSession` | `false` | iOS: NDEF sheet instead of raw tag session |
| `KeepSessionOpen` | `false` | continuous scanning |
| `Timeout` | 60 s | scan deadline |

`Validate` rejects an empty polling mask and a non-positive timeout (infinite is
allowed). `ToTechnologyMask` maps `NfcPollTechnology` to `NfcTechnology` so a tag's
reported technologies line up with what was requested.

`NfcAvailability` distinguishes `Unknown`, `Unsupported`, `Disabled` and `Enabled`;
the scanner maps those to `NfcUnsupportedException`, `NfcDisabledException` or a
normal result.

## References

| Reference | Used for |
| --- | --- |
| [NFC Forum specifications](https://nfc-forum.org/build/specifications) | the tag technologies being abstracted |
| [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) | NFC-A/NFC-B |
| [ISO/IEC 15693-3](https://www.iso.org/standard/90286.html) | NFC-V |
| [ISO/IEC 18092](https://www.iso.org/standard/71016.html) | NFC-F |
| [ISO/IEC 7816-4](https://www.iso.org/standard/77180.html) | ISO-DEP APDUs |
| [Android `NfcAdapter.EnableReaderMode`](https://developer.android.com/reference/android/nfc/NfcAdapter#enableReaderMode) | reader-mode behaviour |
| [CoreNFC](https://developer.apple.com/documentation/corenfc) | tag sessions and `SendMiFareCommand` |

## How to review it

1. Confirm a missing feature is represented by an absent capability, never by a
   `NotImplementedException`.
2. Confirm `NfcCrcHandling` is documented per transport, not hardcoded in drivers.
3. Confirm `NfcScanOptions` has no setters and supports `with`.
4. The scanner behaviour itself is exercised later by `ScannerTests`.

The next commit starts the protocol helpers with CRC-16, APDUs and ISO 14443-3A.
