# 0002 — Hexadecimal helpers, tag identities and the error model

> Commit: `feat(abstractions): add hexadecimal helpers, UID values and NFC exceptions`
> Scope: `Hex`, `NfcUid`, `NfcExceptions`. No protocol or NDEF logic yet.

## Why these three types come first

Every later layer needs the same three things:

1. a stable way to print and parse bytes (logs, tests, error messages),
2. a value type for a tag identity (`NfcUid`),
3. one exception hierarchy so callers can catch `NfcException` without knowing which
   layer failed.

They depend on nothing, so they can be reviewed before any wire format exists.

## `Hex`

[`Hex.cs`](../../src/NfcSharp.Abstractions/Hex.cs) is deliberately small:

- `Encode` delegates to `Convert.ToHexString`. That helper is allocation-efficient,
  culture-invariant and native AOT safe, and it already produces the uppercase form
  used by tag readers and NXP data sheets. An earlier `string.Create` loop only
  existed to insert a separator between bytes; no caller ever asked for one, so the
  parameter and the loop are gone.
- `Decode` ignores `' '`, `'-'`, `':'` and `'_'`, so both `04A1B2C3` and
  `04:A1:B2:C3` parse. It throws `FormatException` for a non-hex character or an odd
  number of digits — a silently truncated identifier is worse than a loud failure.
  This stays hand-written because `Convert.FromHexString` rejects separators.
- `TryDecode` is the non-throwing form for input that comes from a user or a platform.

## `NfcUid`

[`NfcUid.cs`](../../src/NfcSharp.Abstractions/NfcUid.cs) is a `readonly struct` that
stores a private `byte[]?` and exposes only a `ReadOnlySpan<byte>`. The constructor
copies the caller's buffer, so the value cannot change after construction; `default`
is the empty UID. Equality compares the bytes, and `ToString` formats them with
`Hex.Encode`.

The supported identifier lengths are not enforced because they belong to the
technologies, not to the value type:

| Technology | UID length | Reference |
| --- | --- | --- |
| ISO/IEC 14443-3 Type A | 4, 7 or 10 bytes (cascade levels) | [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) |
| ISO/IEC 15693 | 8 bytes | [ISO/IEC 15693-3](https://www.iso.org/standard/90286.html) |
| ISO/IEC 18092 (NFC-F / FeliCa) | 8-byte identifier | [ISO/IEC 18092](https://www.iso.org/standard/71016.html) |

The 7-byte NTAG21x UID seen in tests is the first three bytes of the 4-byte cascade
level plus the four bytes of the second level, with a BCC byte after each block; the
driver deals with that layout, not `NfcUid`.

## The exception hierarchy

[`NfcExceptions.cs`](../../src/NfcSharp.Abstractions/NfcExceptions.cs) defines:

```
NfcException
├── NfcUnsupportedException        hardware or tag cannot do it
├── NfcDisabledException           NFC is switched off
├── NfcScanTimeoutException        no tag entered the field in time
├── NfcTagLostException            tag left the field mid-exchange
└── NfcProtocolException           a frame or structure broke its rules
    └── NfcUnexpectedResponseException   carries the raw response
```

Design choices worth reviewing:

- `NfcException` and `NfcProtocolException` are **not** sealed because callers may need
  to add a platform-specific subclass; the leaf types are sealed.
- `NfcUnexpectedResponseException` keeps the offending bytes in `Response`, which is
  what makes a failed command debuggable without re-running the scan.
- The messages are English and carry the operation and status where known, so a log
  line is useful without a debugger.

Later layers only throw from this set: protocol code throws `NfcProtocolException`,
platform adapters translate `IOException` into `NfcTagLostException`, and scanners map
"no hardware" and "disabled" to their own types.

## References

| Reference | Used for |
| --- | --- |
| [ISO/IEC 14443-3](https://www.iso.org/standard/73598.html) | 4/7/10-byte Type A UID structure |
| [ISO/IEC 15693-3](https://www.iso.org/standard/90286.html) | 8-byte vicinity UID |
| [ISO/IEC 18092](https://www.iso.org/standard/71016.html) | NFC-F identifier |
| [`Convert.ToHexString`](https://learn.microsoft.com/dotnet/api/system.convert.tohexstring) | Single-allocation hex formatting |
| [Exception design guidelines](https://learn.microsoft.com/dotnet/standard/design-guidelines/exceptions) | Sealed leaves, meaningful messages |

## How to review it

1. Confirm `NfcUid` copies its input and only exposes `ReadOnlySpan<byte>`.
2. Confirm `Hex.Decode` rejects odd lengths instead of rounding down.
3. Confirm no later layer needs an exception outside this hierarchy.

The next commit starts the NDEF story: the record model and the Text/URI well-known
records.
