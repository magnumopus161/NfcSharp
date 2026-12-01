# Android

`NfcSharp.Platform.Android` implements `INfcScanner` on top of
`NfcAdapter.EnableReaderMode`, which gives raw tag access and reliable presence
checking. It targets `net10.0-android` with a minimum API level of 21.

The project is **not** part of `NfcSharp.slnx`; reference it directly from your app:

```xml
<ProjectReference Include="..\NfcSharp.Platform.Android\NfcSharp.Platform.Android.csproj" />
```

## Manifest

```xml
<uses-permission android:name="android.permission.NFC" />
<uses-feature android:name="android.hardware.nfc" android:required="false" />
```

Use `required="false"` and handle `NfcAvailability.Unsupported` if NFC is optional for
your app.

## Scanning

```csharp
using NfcSharp;
using NfcSharp.Platform.Android;

NfcAvailability availability = scanner.Availability;
// Unknown / Unsupported / Disabled / Enabled
```

`AndroidNfcScanner` is constructed with the `Activity` that owns reader mode:

```csharp
NfcScanOptions options = new()
{
    Polling = NfcPollTechnology.Iso14443A | NfcPollTechnology.Iso15693,
    Timeout = TimeSpan.FromSeconds(30),
};

await using var scanner = new AndroidNfcScanner(activity);
await using var session = await scanner.ScanAsync(options);
// session.Tag is reachable until the session is disposed
```

### Continuous scanning

```csharp
await foreach (var session in scanner.ScanContinuouslyAsync(options, cancellationToken))
{
    var tag = session.Tag;
    // ...
}
```

In continuous mode the scanner owns reader mode: sessions handed out are no-ops and
reader mode is disabled when enumeration ends (or the token is cancelled). Do not keep
a tag reference after the loop iteration if you also dispose the scanner.

### `NfcScanOptions`

| Option | Android behaviour |
| --- | --- |
| `Polling` | mapped to `NfcReaderFlags` (`Iso14443A` → `NfcA`, `Iso14443B` → `NfcB`, `Iso15693` → `NfcV`, `FeliCa` → `NfcF`) |
| `Timeout` | applied with `Task.WaitAsync`; expired scan throws `NfcScanTimeoutException`. `InfiniteTimeSpan` waits forever |
| `AlertMessage` | not used yet (reader mode runs with `NoPlatformSounds`) |
| `PreferNdefSession` | Android-only concept is irrelevant; reader mode always gives raw access |
| `KeepSessionOpen` | continuous scanning always keeps the session open between tags |

Reader mode is always enabled with `NoPlatformSounds` plus a 500 ms presence-check delay
(without `SkipNdefCheck`, so `Ndef` and `NdefFormatable` remain available alongside raw
technologies).

## Sessions and lifetime

- One scan at a time per activity: a second `ScanAsync` while one is running throws
  `InvalidOperationException`.
- `ScanAsync` returns a session whose `DisposeAsync` disables reader mode. Always
  `await using`.
- Dispose the scanner when the activity is destroyed; it disables reader mode too.
- Call `ScanAsync` while the activity is resumed. Reader mode bound to a paused or
  destroyed activity does not deliver tags.

## Tags and capabilities

`AndroidNfcTag` maps the platform tech list onto `NfcTechnology` and exposes
capabilities lazily:

| Capability | Source |
| --- | --- |
| `INfcTransceiver` | `IsoDep` → `NfcA` → `NfcV` → `NfcB` → `NfcF` → `MifareUltralight` (first available) |
| `INdefTag` | `Ndef`, falling back to `NdefFormatable` |

```csharp
if (session.Tag.TryGetCapability<INdefTag>(out var ndef))
{
    NdefMessage? message = await ndef.ReadAsync();
}

if (session.Tag.TryGetCapability<INfcTransceiver>(out var wire))
{
    byte[] response = await wire.TransceiveAsync(Hex.Decode("3000"));
}
```

Use `session.Tag.RequireCapability<INdefTag>()` when the tag must support NDEF;
it throws `NfcUnsupportedException` naming the UID and platform type otherwise.

### CRC handling

| Technology | `CrcHandling` |
| --- | --- |
| `NfcA`, `IsoDep`, `NfcB`, `NfcF`, `NfcV`, `MifareUltralight` | `Transparent` |

Android's controller appends and validates the CRC for all of these transports, including
`NfcV` (ISO 15693). Drivers read this flag, so `Ntag21xTag` and ISO 15693 callers work
across platforms without hardcoding CRC behavior.

### NDEF

`AndroidNdefTag` wraps `Ndef`/`NdefFormatable`:

- All blocking NDEF operations run via `Task.Run` off the caller thread, connecting lazily
  only when `!tech.IsConnected`.
- `ReadAsync` parses Android's `NdefMessage` bytes with `NdefMessage.Parse` and
  translates `FormatException` into `NfcProtocolException`.
- `WriteAsync` uses `WriteNdefMessage`, or `Format` on an `NdefFormatable` tag (then
  refreshes the `Ndef` handle).
- `MakeReadOnlyAsync` checks `MakeReadOnly()` and throws `NfcProtocolException` if Android
  returns `false`, or uses `FormatReadOnly` with an empty record.
- `IOException` becomes `NfcTagLostException`; Android `FormatException` becomes
  `NfcProtocolException`.

`GetInfoAsync` returns `MaxSize` and the writable state; on an `NdefFormatable` tag it
reports `NdefTagStatus.Uninitialized` and capacity `0`.

## Error mapping

| Native failure | Public exception |
| --- | --- |
| `NfcAdapter.GetDefaultAdapter` returns null | `NfcUnsupportedException` |
| adapter disabled | `NfcDisabledException` |
| scan timeout | `NfcScanTimeoutException` |
| `Java.IO.IOException` during connect/transceive | `NfcTagLostException` |
| other `Java.Lang.Exception` during transceive | `NfcProtocolException` |

`Transceive` is blocking, so calls run on the thread pool and are cancelled before
starting when the token is already cancelled.

## Practical notes

- Reader mode suppresses platform sounds; play your own cue if you need one.
- A tag discovered through an intent filter (`NfcAdapter.ACTION_TAG_DISCOVERED`) is
  **not** wrapped by this backend; use reader mode, which is what the scanner does.
- Disposing the returned `NfcTagSession` closes the tag's technology handles (and
  disables reader mode in single-shot `ScanAsync`). Keep one operation in flight per tag.
