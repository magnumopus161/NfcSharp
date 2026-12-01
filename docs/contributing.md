# Contributing

## Build and test

```shell
dotnet restore   NfcSharp.slnx
dotnet build     NfcSharp.slnx -c Release
dotnet test      NfcSharp.slnx

# mobile backends (not in the solution)
dotnet workload install android ios
dotnet build src/NfcSharp.Platform.Android/NfcSharp.Platform.Android.csproj
dotnet build src/NfcSharp.Platform.iOS/NfcSharp.Platform.iOS.csproj   # macOS only
```

The SDK is pinned in `global.json` (10.0.401, `rollForward: latestFeature`). Package
versions live in `Directory.Packages.props`; never put a `Version` on a
`PackageReference`.

## Layout

```
src/
  NfcSharp.Abstractions/     contracts, value types, exceptions
  NfcSharp.Ndef/             NDEF model, codec, records, Type 2 storage
  NfcSharp.Protocols/        CRC, APDU, ISO 14443-3A, ISO 15693
  NfcSharp.Tags/Ntag21x/     tag drivers
  NfcSharp.Testing/          in-memory doubles
  NfcSharp.Platform.Android/ reader mode backend
  NfcSharp.Platform.iOS/     CoreNFC adapters
tests/
  NfcSharp.Ndef.Tests/
  NfcSharp.PropertyBased.Tests/
  NfcSharp.Protocols.Tests/
  NfcSharp.Tags.Tests/
```

Only the core five projects and the four test projects are in `NfcSharp.slnx`.
Platform projects are excluded so the solution builds without mobile workloads.

## Conventions

Enforced or strongly implied by `.editorconfig` and `Directory.Build.props`:

- C# `latest`, nullable enabled, implicit usings, deterministic builds.
- File-scoped namespaces (`namespace Foo;`).
- 4-space indentation, LF line endings, UTF-8, final newline, no trailing whitespace.
  2-space indentation in `*.csproj`, `*.props`, `*.targets`, `*.slnx`, JSON and XML.
- `using` directives sorted with `System.*` first.
- `var` for non-built-in types; explicit types for built-ins (`int`, `string`, `byte[]`).
- XML documentation on public types and members, explaining *why*, not restating the
  signature. `CS1591` is suppressed so missing docs do not break the build, but new
  public API should be documented anyway.
- Analyzers at `latest` severity; keep the build warning-free.
- Collection expressions (`[]`, `[.. items]`), `readonly record struct` for small value
  types, `sealed` unless inheritance is intended.

### Error handling

- Throw `NfcException` subclasses on the platform boundary, never raw platform
  exceptions.
- Let `OperationCanceledException` propagate.
- Use `NfcUnexpectedResponseException` when the *shape* of a reply is wrong; it carries
  the raw `Response` bytes for diagnostics.
- `ArgumentNullException.ThrowIfNull` and the other `ThrowIf*` helpers are preferred over
  manual guard clauses.
- Include the UID and platform tag type in messages where it helps debugging.

### Async

- Every I/O method takes a `CancellationToken` with a default value and returns `Task`.
- Use `ConfigureAwait(false)` in library code.
- Never block on async (`Result`, `Wait()`).
- Bridge callback APIs with `TaskCompletionSource` + `RunContinuationsAsynchronously`
  and register cancellation explicitly.

### Immutability and fluent builders

Public data is immutable; construction is fluent.

- Data types expose get-only state only: `ReadOnlyMemory<byte>`, `IReadOnlyList<T>`,
  `init` properties on records. No setters, no exposed mutable collections.
- Copy caller buffers at the boundary (`[.. span]`) so later mutation by the caller
  cannot change the value. `NdefRecord`, `NdefMessage`, `NfcUid`, `ApduCommand` and
  `ApduResponse` all do this.
- Value/options types are `record`/`record struct` so a modified copy is a single
  expression: `NfcScanOptions.Default with { Timeout = TimeSpan.FromSeconds(10) }`.
- Multi-step construction uses a builder that returns itself from every step and an
  immutable value from `Build()`:

  ```csharp
  NdefMessage message = new NdefMessageBuilder()
      .AddText("hello")
      .AddUri("https://example.com")
      .Build();
  ```

- Builders are mutable accumulators; the built object never is. `Build()` must validate
  (or delegate validation to the constructor) so no half-valid object escapes.
- Exceptions, by design: platform adapters memoize native handles (`INfcTransceiver`,
  `INdefTag`); `NdefTag` caches tag info until `InvalidateCache()`; test doubles in
  `NfcSharp.Testing` expose settable knobs (`Availability`, `IsLost`, `CrcHandling`).

### API design

- No `NotImplementedException`. If a platform cannot support a feature, do not expose
  the capability.
- Keep `NfcSharp.Abstractions` platform-neutral and dependency-free.
- Prefer additive changes; this library has no compatibility shims yet.

## Adding a tag driver

1. Create `src/NfcSharp.Tags/<Family>/` with a profile/layout type, a command constants
   type and the driver class.
2. Take an `INfcTransceiver` in the constructor; read `CrcHandling` for every exchange
   instead of assuming a platform.
3. Guard every read/write range against the profile and throw
   `ArgumentOutOfRangeException` / `NfcProtocolException` with useful numbers.
4. If the family has a Type 2 NDEF region, add an `INdefMemory` adapter and reuse
   `NdefTag` rather than reimplementing TLV/CC logic.
5. Add an in-memory emulator to `NfcSharp.Testing` (see `FakeNtag21xTag`) and tests for:
   variant detection, page/byte boundaries, both CRC modes, malformed replies, NDEF
   read/write and the read-only path.
6. Document it as `docs/tags-<family>.md` and link it from `docs/README.md`.

## Adding an NDEF record type

1. Add a type with `TypeName`, a constructor that validates its inputs, `ToNdefRecord()`
   and `Parse`/`TryParse` in `src/NfcSharp.Ndef/`.
2. Keep `Parse` strict (throw `NfcProtocolException`) and `TryParse` total (return
   `false`).
3. Add a factory to `NdefRecord` if the record is well-known.
4. Test golden bytes, round-trips, non-matching input and invalid payloads.

## Adding a platform backend

1. Create `src/NfcSharp.Platform.<Platform>/` targeting the right TFM; reference only
   the projects you need.
2. Implement `INfcScanner` with correct session ownership: the `NfcTagSession`
   dispose callback must tear down the native session, and the scanner must be
   disposable.
3. Implement `INfcTag` with lazy capabilities (`INfcTransceiver`, `INdefTag`).
4. Set `CrcHandling` honestly per transport and translate native errors into the
   `NfcException` family.
5. Do not add the project to `NfcSharp.slnx` unless it builds on every supported OS.
6. Document platform prerequisites (permissions, entitlements, minimum versions) and
   the error mapping table in `docs/platforms/<platform>.md`.

## Packaging

Source projects set `IsPackable` and a `PackageId`; `Directory.Build.props` defaults
`IsPackable` to `false`, so new projects stay unpacked unless they opt in. No version
or release pipeline is configured yet — agree on a versioning scheme before publishing.

## License

There is no license file yet. Do not add one unilaterally; package publication and
external contributions should wait until the project owner picks a license.
