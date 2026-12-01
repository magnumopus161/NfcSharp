# iOS

`NfcSharp.Platform.iOS` adapts CoreNFC tags, NDEF and transceivers to the library's
contracts. It targets `net10.0-ios` with a minimum of iOS 13 and must be built on macOS
with Xcode.

The project is **not** part of `NfcSharp.slnx`; reference it from your app:

```xml
<ProjectReference Include="..\NfcSharp.Platform.iOS\NfcSharp.Platform.iOS.csproj" />
```

> **Status:** an `INfcScanner` implementation for iOS does **not** exist yet. The
> library ships the tag, NDEF and transceiver adapters; you host the
> `NFCTagReaderSession` / `NFCNDEFReaderSession` yourself and wrap what CoreNFC
> delivers. [tags-ntag21x.md](../tags-ntag21x.md) works unchanged once a tag is wrapped.

## Info.plist and entitlements

```xml
<!-- Info.plist -->
<key>NFCReaderUsageDescription</key>
<string>Scan NFC tags to read and write content.</string>
```

```xml
<!-- Entitlements -->
<key>com.apple.developer.nfc.readersession.formats</key>
<array>
  <string>NDEF</string>
  <string>TAG</string>
</array>
```

`TAG` is required for `NFCTagReaderSession` (raw access); `NDEF` is required for
`NFCNDEFReaderSession`. Include only the ones you use; both need a provisioning profile
with the Near Field Communication capability.

## Wrapping a tag session

```csharp
using CoreNFC;
using NfcSharp;
using NfcSharp.Platform.iOS;

sealed class TagDelegate : NSObject, INFCTagReaderSessionDelegate
{
    public override void DidInvalidate(NFCTagReaderSession session, NSError? error) { }

    public override void DidDetectTags(NFCTagReaderSession session, INFCTag[] tags)
    {
        if (tags.Length != 1)
        {
            session.RestartPolling();
            return;
        }

        session.ConnectTo(tags[0], error =>
        {
            if (error is not null)
            {
                session.InvalidateSession(error.LocalizedDescription);
                return;
            }

            var tag = new IosNfcTag(tags[0]);   // INfcTag
            _ = UseTagAsync(tag);
        });
    }
}

static async Task UseTagAsync(INfcTag tag)
{
    var ntag = await Ntag21xTag.ConnectAsync(tag);
    var ndef = await ntag.GetNdefTagAsync();
    await ndef.WriteAsync(NdefMessage.FromText("Hello from iOS"));
}
```

`IosNfcTag` keeps the CoreNFC handle in `Tag` if you need to call CoreNFC directly.

## NDEF-only sessions

`NFCNDEFReaderSession` delivers `INFCNdefTag` values, which have no raw access.
Wrap them in `IosNdefOnlyTag`, which is both an `INfcTag` and an `INdefTag`:

```csharp
var tag = new IosNdefOnlyTag(ndefTag);
NdefMessage? message = await tag.ReadAsync();
```

`IosNdefOnlyTag` reports `NfcUid.Empty` and `NfcTechnology.Ndef` only — CoreNFC does not
expose the UID through an NDEF session.

## Capabilities

| CoreNFC tag kind | `Technologies` | Transceiver | NDEF |
| --- | --- | --- | --- |
| `MiFare` (Ultralight) | `NfcA \| MifareUltralight \| Ndef` | `SendMiFareCommand` (`Transparent`) | yes |
| `MiFare` (other) | `NfcA \| Ndef` | `SendMiFareCommand` (`Transparent`) | yes |
| `Iso7816Compatible` | `IsoDep \| Ndef` | `SendCommand` (`Transparent`) | yes |
| `Iso15693` | `NfcV \| Ndef` | `SendRequest` (`None`, iOS 14+) | yes |
| `FeliCa` | `NfcF` (UID from `CurrentIdm`) | not exposed | no |

`IosNfcTag.CreateTransceiver` throws `NfcTagLostException` when
`INFCTag.Available` is false.

### CRC handling

| Transport | `CrcHandling` |
| --- | --- |
| MiFare (`SendMiFareCommand`) | `Transparent` |
| ISO 7816 (`SendCommand`) | `Transparent` |
| ISO 15693 (`SendRequest`) | `None` |

The ISO 15693 adapter reconstructs a raw CRC-framed pipe: it strips the caller's CRC,
splits the frame into flags + command + parameters, calls `SendRequest`, then re-frames
the response as `flags || data || CRC`. That is what lets `Iso15693Frame` and any
future ISO 15693 driver treat iOS like Android `NfcV`.

## Error mapping

`IosNfcErrors.Translate` converts `NSError` (`NFCReaderError`) at the boundary:

| CoreNFC error | Public exception |
| --- | --- |
| `ReaderTransceiveErrorTagConnectionLost` | `NfcTagLostException` |
| `ReaderSessionInvalidationErrorUserCanceled` | `OperationCanceledException` |
| `ReaderSessionInvalidationErrorSessionTimeout` | `NfcScanTimeoutException` |
| `RadioDisabled` | `NfcDisabledException` |
| `UnsupportedFeature` | `NfcUnsupportedException` |
| anything else | `NfcProtocolException` with the error code |

## Limitations

- No `INfcScanner` yet: session presentation, invalidation messages and polling remain
  the app's responsibility.
- `NFCTagReaderSession` requires the `TAG` entitlement and a foreground app; iOS shows
  its own sheet, so there is no UI to compose.
- FeliCa tags expose their IDm (`CurrentIdm`) as `Uid`, but no transceiver.
- ISO 15693 raw transceive (`SendRequest`) requires iOS 14+; on iOS 13, `Iso15693` tags
  expose NDEF only.
- `IosNdefTag.ReadAsync` maps CoreNFC's zero-length NDEF error and empty messages to
  `null`, matching `INdefTag`.
- Tag handles become invalid when the CoreNFC session is invalidated; do not cache an
  `IosNfcTag` across sessions.
- The iOS project cannot be built on Windows or Linux without Xcode/workload support.

## Threading

Every CoreNFC completion callback bridges to a `TaskCompletionSource` with
`RunContinuationsAsynchronously`, and cancellation tokens are registered against the
bridge. Calls return `Task`, so `await` them from your app's code rather than blocking a
session delegate.
