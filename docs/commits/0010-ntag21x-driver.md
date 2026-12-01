# 0010 — The NTAG21x driver and its NDEF memory view

> Commit: `feat(tags): add the NTAG21x driver and NDEF memory view`
> Scope: `Ntag21xTag`, `Ntag21xNdefMemory`.

## The driver

[`Ntag21xTag`](../../src/NfcSharp.Tags/Ntag21x/Ntag21xTag.cs) turns the constants
from the previous commit into a usable driver over any `INfcTransceiver`.

### Detection

`IsCandidate(tag)` is a cheap pre-check: the tag must expose a transceiver and report
`NfcA` or `MifareUltralight`. `ConnectAsync` then sends `GET_VERSION` and accepts the
tag only when the vendor is NXP (`0x04`) and the storage size maps to a known variant.
It builds the matching `Ntag21xProfile`. `TryConnectAsync` returns `null` instead of
throwing, and `Open(tag, variant)` skips the probe when the caller already knows the
chip.

### CRC handling

Every exchange goes through `ExchangeAsync`, which asks the transport instead of
assuming a platform:

```csharp
var callerSuppliesCrc = _transceiver.CrcHandling == NfcCrcHandling.None;
var frame = callerSuppliesCrc ? Crc16.WithCrc(command.Span) : command.ToArray();
```

When the transport is `None`, the response is stripped and validated; a NAK arrives
as a four-bit value without a CRC, so a failed strip is reported as
`NfcUnexpectedResponseException` with the NAK byte. When the transport is
`Transparent`, the response is already CRC-free. The same driver therefore runs on
Android `NfcA` and CoreNFC `SendMiFareCommand`.

### Pages and bytes

- `ReadPagesAsync(startPage, pageCount)` uses `READ`, which returns up to four pages
  (16 bytes) per command. `ReadPagesCoreAsync` loops in four-page rounds.
- `WritePageAsync(page, data)` requires exactly four bytes and treats anything other
  than `ACK` as an error.
- `ReadAbsoluteAsync` converts a byte range to page-aligned reads and slices the
  result.
- `WriteAbsoluteAsync` reads the affected pages, patches the bytes and writes whole
  pages back, which is a read-modify-write for partial pages. It refuses offsets
  inside pages 0–2, because those are manufacturer and lock bytes.
- `ReadUserMemoryAsync` / `WriteUserMemoryAsync` apply the same operations with the
  profile's range guard.

### Counters, signature and password

- `ReadCounterAsync(address)` sends `READ_CNT` and parses the 24-bit value.
- `ReadSignatureAsync()` sends `READ_SIG` and returns the 32-byte ECC signature.
  Verification is deliberately left to the caller: it is ECDSA over secp128r1 with
  NXP's published key and needs a validated UID and message.
- `AuthenticateAsync(password)` sends `PWD_AUTH`, returns the 16-bit PACK, and maps a
  NAK or a short response to `Ntag21xAuthenticationResult.Failed` rather than throwing.

## The NDEF view

[`Ntag21xNdefMemory`](../../src/NfcSharp.Tags/Ntag21x/Ntag21xNdefMemory.cs) adapts the
tag to `INdefMemory`:

- `Size` is `4 + Profile.NdefCapacity`, because the region starts at the capability
  container;
- `ReadAsync` / `WriteAsync` add the CC byte offset (page 3, byte 12) and delegate to
  `ReadAbsoluteAsync` / `WriteAbsoluteAsync`;
- `MakeReadOnlyAsync` delegates to the tag.

The driver then exposes `GetNdefTagAsync(formatIfEmpty: true)`: it reads the CC bytes,
and when they are not a valid container it writes a fresh one and invalidates the
NDEF cache. `FormatNdefAsync` writes `NdefCapabilityContainer.Create(capacity)`.
`MakeReadOnlyAsync` writes a container with the read-only access byte (`0x0F`).

> Scope note: the read-only operation switches **only** the NDEF capability
> container. Permanently locking every user page requires the variant-specific static
> and dynamic lock bytes; that is a separate, irreversible operation and is not
> performed implicitly.

## Tests

The driver is tested in the next commit, together with the in-memory NTAG21x
emulator. Keeping the emulator in its own commit makes the protocol expectations in
`FakeNtag21xTag` reviewable against this driver.

## References

| Reference | Used for |
| --- | --- |
| [NXP, NTAG213/215/216 data sheet](https://www.nxp.com/docs/en/data-sheet/NTAG213_215_216.pdf) | command behaviour, ACK/NAK, PWD_AUTH, READ_SIG, counters |
| [NFC Forum, Type 2 Tag Operation 1.1](https://nfc-forum.org/build/specifications) | capability container and NDEF region |
| [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) | CRC_A and frame structure |
| [SEC 2, secp128r1](https://www.secg.org/sec2-v2.pdf) | curve used by `READ_SIG` |

## How to review it

1. Confirm `ExchangeAsync` never assumes who appends the CRC.
2. Confirm `WriteAbsoluteAsync` writes whole pages and refuses pages 0–2.
3. Confirm `AuthenticateAsync` returns `Failed` on a wrong password.
4. Confirm `MakeReadOnlyAsync` only changes the CC access byte.
5. The next commit runs the driver against the emulator.

The next commit adds the in-memory fakes and the tests that exercise this driver.
