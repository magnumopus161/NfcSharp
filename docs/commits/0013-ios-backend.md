# 0013 — The CoreNFC adapters for iOS

> Commit: `feat(platform): add the CoreNFC adapters for iOS`
> Scope: `NfcSharp.Platform.iOS` (tag, NDEF, transceivers, error mapping).

## What this project is, and is not

[`NfcSharp.Platform.iOS.csproj`](../../src/NfcSharp.Platform.iOS/NfcSharp.Platform.iOS.csproj)
targets `net10.0-ios` 13.0 and references the abstractions, NDEF and protocol
libraries. Like the Android project it is outside `NfcSharp.slnx` and must be built on
macOS with Xcode.

This commit provides the **adapters**: `INfcTag`, `INdefTag` and `INfcTransceiver`.
It does not provide an `INfcScanner`: a CoreNFC scanner needs its own delegate/session
lifecycle, which is intentionally left to the host app for now.

## `IosNfcTag`

[`IosNfcTag`](../../src/NfcSharp.Platform.iOS/IosNfcTag.cs) wraps an `INFCTag`:

- `Technologies` maps `NFCTagType` to `NfcTechnology`:
  `MiFare → NfcA | MifareUltralight | Ndef`,
  `Iso7816Compatible → IsoDep | Ndef`,
  `Iso15693 → NfcV | Ndef`, `FeliCa → NfcF`.
- `Uid` comes from the concrete tag identifier, or `NfcUid.Empty` when CoreNFC hides it.
- `CreateTransceiver` checks `_tag.Available` first, then returns the matching
  adapter. An unavailable tag throws `NfcTagLostException`.
- `IosNdefTag.TryCreate` supplies the NDEF capability.

[`IosNdefOnlyTag`](../../src/NfcSharp.Platform.iOS/IosNfcTag.cs) adapts a tag from
`NFCNDEFReaderSession`, which exposes only `INFCNdefTag`. It reports `NfcTechnology.Ndef`,
an empty UID, and implements both `INfcTag` and `INdefTag` so NDEF sessions still work.
No transceiver is available, which is correct: NDEF sessions cannot send raw commands.

## `IosNdefTag`

[`IosNdefTag`](../../src/NfcSharp.Platform.iOS/IosNdefTag.cs) bridges CoreNFC's
callback API to `Task` with a `TaskCompletionSource` and a cancellation registration:

| Operation | CoreNFC |
| --- | --- |
| `GetInfoAsync` | `QueryNdefStatus` → `NFCNdefStatus` and capacity |
| `ReadAsync` | `ReadNdef` |
| `WriteAsync` | `WriteNdef` |
| `MakeReadOnlyAsync` | `WriteLock` |

`NFCNdefStatus` maps to `NdefTagStatus.ReadWrite` / `ReadOnly` / `Uninitialized`.
Payload conversion is explicit:

- `NFCNdefPayload` → `NdefRecord` keeps type, id and payload bytes.
- A record whose TNF is `Reserved` or `Unchanged`, or an `Empty` record that carries
  bytes, is downgraded to `NdefTnf.Unknown`. Those shapes cannot pass the strict
  `NdefRecord` constructor, and a tag should never crash a reader because of one odd
  record.
- `NdefRecord` → `NFCNdefPayload` maps every TNF to `NFCTypeNameFormat`.

## Transceivers

[`IosTransceivers.cs`](../../src/NfcSharp.Platform.iOS/IosTransceivers.cs):

| Adapter | CRC | CoreNFC call |
| --- | --- | --- |
| `IosMiFareTransceiver` | `Transparent` | `SendMiFareCommand` |
| `IosIso7816Transceiver` | `Transparent` | `SendCommand(NFCIso7816Apdu)` |
| `IosIso15693Transceiver` | `None` | `SendRequest(flags, command, parameters)` |

The ISO 7816 adapter rebuilds the response as `data | SW1 | SW2`, so
`ApduResponse.Parse` works unchanged. The ISO 15693 adapter is the interesting one:
CoreNFC takes flags and command separately and handles the CRC itself, but the rest of
the library expects a raw CRC-framed pipe. The adapter strips the caller's CRC, calls
`SendRequest`, then prepends the response flags and appends a CRC, reconstructing the
byte stream that `Iso15693SystemInformation` expects.

## Error mapping

[`IosNfcErrors.cs`](../../src/NfcSharp.Platform.iOS/IosNfcErrors.cs) maps `NSError`
codes to the library hierarchy: connection lost → `NfcTagLostException`, user cancel →
`OperationCanceledException`, session timeout → `NfcScanTimeoutException`, radio
disabled → `NfcDisabledException`, unsupported feature → `NfcUnsupportedException`,
and everything else → `NfcProtocolException` with the code.

## References

| Reference | Used for |
| --- | --- |
| [CoreNFC](https://developer.apple.com/documentation/corenfc) | tag sessions, `INFCTag`, NDEF callbacks |
| [`NFCNdefTag`](https://developer.apple.com/documentation/corenfc/nfcndeftag) | `QueryNdefStatus`, `ReadNdef`, `WriteNdef`, `WriteLock` |
| [`NFCISO15693Tag`](https://developer.apple.com/documentation/corenfc/nfciso15693tag) | `SendRequest(flags:command:parameters:)` |
| [ISO/IEC 7816-4](https://www.iso.org/standard/77180.html) | APDU and status words |
| [ISO/IEC 15693-3](https://www.iso.org/standard/90286.html) | flags, command, CRC |
| [NFC Forum, NDEF 1.0](https://github.com/haldean/ndef/blob/master/docs/NFCForum-TS-NDEF_1.0.pdf) | record TNF mapping |

## How to review it

1. Confirm the ISO 15693 adapter reconstructs flags + response + CRC.
2. Confirm the ISO 7816 adapter appends `SW1/SW2`.
3. Confirm malformed CoreNFC records are downgraded to `Unknown`, not rejected.
4. Build on macOS with `dotnet build src/NfcSharp.Platform.iOS` (the project is not in
   the portable solution).

The next commit adds the README and the topic guides.
