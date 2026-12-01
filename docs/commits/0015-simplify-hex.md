# 0015 — Hex encoding without the separator

> Commit: `refactor(abstractions): drop the unused hex separator`
> Scope: [`Hex.cs`](../../src/NfcSharp.Abstractions/Hex.cs). No public behaviour changes
> for any caller.

## Why the separator had to go

`Hex.Encode` grew a `string separator = ""` parameter so that a caller could print
`04 A1 B2 C3` instead of `04A1B2C3`. That caller never showed up:

- `NfcUid.ToString()` wants the compact form, because a UID is compared and copied.
- `NdefRecord.ToString()` wants the compact form for the same reason.
- The tests, docs and error messages all use the compact form.

A parameter with one possible value is not a feature; it is a branch that every reader
has to discount. It also forced an allocation (`bytes.ToArray()`) inside the
`string.Create` closure, because the state tuple had to be captured.

## The new implementation

```csharp
public static string Encode(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes);
```

`Convert.ToHexString`:

- returns uppercase, matching the NXP data sheets and the captured frames in the tests;
- accepts an empty span and returns `string.Empty`;
- is culture-invariant, allocation-tight and part of the runtime's AOT-safe surface;
- has no closure and no intermediate `byte[]`.

`Decode` keeps its hand-written loop on purpose. `Convert.FromHexString` is faster, but
it rejects `' '`, `'-'`, `':'` and `'_'`, and this library deliberately accepts
`04:A1:B2:C3` from logs and user input. It also reports the precise failing character
and the odd-length case, which the framework parser only reports as a generic
`FormatException`.

## Compatibility

| Before | After |
| --- | --- |
| `Hex.Encode(bytes)` | `Hex.Encode(bytes)` |
| `Hex.Encode(bytes, " ")` | not available; format with `string.Join(' ', ...)` if ever needed |
| `Hex.Decode("04:A1:B2:C3")` | unchanged |
| `Hex.TryDecode(...)` | unchanged |

No source file in the repository passed a separator, so this is a pure deletion.

## Why it is worth its own commit

The change is small but it is the kind of cleanup that gets harder after a public
release. Doing it now keeps the first published API free of a parameter that would have
to be supported forever.

## References

| Reference | Used for |
| --- | --- |
| [`Convert.ToHexString`](https://learn.microsoft.com/dotnet/api/system.convert.tohexstring) | uppercase, allocation-tight encoding |
| [`Convert.FromHexString`](https://learn.microsoft.com/dotnet/api/system.convert.fromhexstring) | the stricter parser this `Decode` intentionally does not use |
| [Framework design guidelines: parameter design](https://learn.microsoft.com/dotnet/standard/design-guidelines/parameter-design) | do not ship options nobody uses |

## How to review it

1. Confirm `Hex.Encode` has a single parameter and a single expression body.
2. Confirm `Decode` still skips the four separators and still rejects odd lengths.
3. Confirm the 97 existing tests pass unchanged.
