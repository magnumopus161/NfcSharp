# 0012 — The Android reader-mode backend

> Commit: `feat(platform): add the Android reader-mode backend`
> Scope: `NfcSharp.Platform.Android` (scanner, tag, transceivers, NDEF adapter).

## Why this project is outside the solution

[`NfcSharp.Platform.Android.csproj`](../../src/NfcSharp.Platform.Android/NfcSharp.Platform.Android.csproj)
targets `net10.0-android` with `SupportedOSPlatformVersion` 21.0. It is intentionally
not listed in `NfcSharp.slnx`, so the portable solution builds on a machine without the
Android workload. The project references only the abstractions and NDEF libraries.

## `AndroidNfcScanner`

[`AndroidNfcScanner`](../../src/NfcSharp.Platform.Android/AndroidNfcScanner.cs) uses
`NfcAdapter.EnableReaderMode`, not the old foreground-dispatch API, because reader mode
gives raw tag access and reliable presence checking.

- `Availability` maps `null` adapter to `Unsupported` and `!IsEnabled` to `Disabled`.
- `ScanAsync` creates a `TaskCompletionSource<INfcTag>`, installs a one-shot reader
  callback and waits for the first tag. `WaitAsync(options.Timeout)` produces
  `NfcScanTimeoutException`; an infinite timeout waits forever.
- The reader mode stays enabled after the tag arrives. The returned `NfcTagSession`
  disables it on dispose, which is what keeps the tag reachable.
- Cancellation and failures disable reader mode before propagating.
- `ScanContinuouslyAsync` writes tags into an unbounded `Channel` and disables reader
  mode in `finally`.
- `EnableReaderMode` throws if a session is already running for the activity, which
  makes accidental concurrent scans loud instead of racy.

Reader flags combine `NoPlatformSounds | SkipNdefCheck` with `NfcA/NfcB/NfcV/NfcF` from
`NfcScanOptions.Polling`. `SkipNdefCheck` is important: without it Android may consume
NDEF tags before the app sees the raw technology.

## `AndroidNfcTag`

[`AndroidNfcTag`](../../src/NfcSharp.Platform.Android/AndroidNfcTag.cs) maps
`Tag.GetTechList()` to `NfcTechnology` one-to-one and stores the Android tag handle.

Capabilities are created lazily in a fixed priority order:

```
IsoDep → NfcA → NfcV → NfcB → NfcF → MifareUltralight
```

`IsoDep` wins because APDUs are the richest interface; `NfcA` is the common fallback
for NTAG/MIFARE. `IOException` while connecting becomes `NfcTagLostException`. The
NDEF capability is `AndroidNdefTag.TryCreate(tag)`, or `null`.

## Transceivers

[`AndroidTransceivers.cs`](../../src/NfcSharp.Platform.Android/AndroidTransceivers.cs)
contains one adapter per technology. The only difference that matters is
`NfcCrcHandling`:

| Transport | CRC handling |
| --- | --- |
| `NfcA`, `NfcB`, `NfcF`, `MifareUltralight`, `IsoDep` | `Transparent` |
| `NfcV` (ISO 15693) | `None` |

That single difference is what lets the ISO 15693 code build frames with a CRC while
the NFC-A driver does not. `AndroidTransceive.RunAsync` moves the blocking
`Transceive` call onto the thread pool, maps `IOException` to `NfcTagLostException` and
other Java exceptions to `NfcProtocolException`.

## `AndroidNdefTag`

[`AndroidNdefTag`](../../src/NfcSharp.Platform.Android/AndroidNdefTag.cs) implements
`INdefTag` over the platform `Ndef` or `NdefFormatable` technology:

- `GetInfoAsync` returns `MaxSize` and `IsWritable`; a formatable-only tag reports
  `Uninitialized` with capacity 0.
- `ReadAsync` converts the platform message to bytes and parses it with the same
  `NdefMessage.Parse` used everywhere else; a malformed message becomes
  `NfcProtocolException`.
- `WriteAsync` writes when `Ndef` is present and formats when only `NdefFormatable`
  is present.
- `MakeReadOnlyAsync` uses `MakeReadOnly` or `FormatReadOnly` with an empty message
  (`D0 00 00`).

The adapter does not reimplement NDEF encoding; it only bridges bytes, which keeps one
codec in the library.

## References

| Reference | Used for |
| --- | --- |
| [`NfcAdapter.EnableReaderMode`](https://developer.android.com/reference/android/nfc/NfcAdapter#enableReaderMode) | reader mode, flags, presence check |
| [`TagTechnology`](https://developer.android.com/reference/android/nfc/tech/TagTechnology) | technology names and transceive |
| [`Ndef`](https://developer.android.com/reference/android/nfc/tech/Ndef) | NDEF read/write/lock |
| [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) | NFC-A/NFC-B framing |
| [ISO/IEC 15693-3](https://www.iso.org/standard/90286.html) | NFC-V framing |
| [ISO/IEC 18092](https://www.iso.org/standard/71016.html) | NFC-F framing |
| [NFC Forum, NDEF 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf) | NDEF bytes on the platform message |

## How to review it

1. Confirm the reader flags include `SkipNdefCheck`.
2. Confirm `NfcV` is the only `None` transport.
3. Confirm the tag keeps reader mode alive until the session is disposed.
4. The project is not built by `NfcSharp.slnx`; build it with
   `dotnet build src/NfcSharp.Platform.Android` after installing the Android workload.

The next commit adds the CoreNFC adapters for iOS.
