# 0016 — Native AOT friendly capabilities, with the analyzers turned on

> Commit: `build: enable AOT/trim analyzers and drop the Type capability lookup`
> Scope: [`Directory.Build.props`](../../Directory.Build.props),
> [`INfcTag.cs`](../../src/NfcSharp.Abstractions/INfcTag.cs) and every capability
> implementation (Android, iOS, fakes). No wire-format changes.

## The rule

The library must survive `PublishAot`, `PublishTrimmed` and `PublishSingleFile` without
warnings. Practically that means:

- no `Type`-driven discovery at call sites,
- no `Activator`, `MakeGenericType`, `MethodInfo` or `dynamic`,
- no serializer that walks properties at run time,
- anything that genuinely needs metadata is generated at compile time.

## What the audit found

A repository-wide search for `Activator`, `Assembly.`, `GetType()`, `MakeGenericType`,
`MethodInfo`, `PropertyInfo`, `dynamic`, `JsonSerializer` and `Regex` found nothing.
The only dynamic-looking surface was `INfcTag.GetCapability(Type)`, which itself used
`Type.IsInstanceOfType`.

That overload was not reflection, so the analyzers did not flag it. It was still the
wrong shape for AOT:

1. a caller has to *produce* a `Type` (usually `typeof(X)`), which hides the capability
   set from the trimmer;
2. it duplicates the generic overload, so the two can drift;
3. `IsInstanceOfType` is a run-time type test where a sealed adapter already knows the
   answer statically.

Nothing in the solution called it. It is deleted. Capabilities are now reached only
through:

```csharp
bool TryGetCapability<T>(out T? capability) where T : class;
```

The adapters keep the shape they always had, but now in one place:

```csharp
if (this is T self) { capability = self; return true; }
if (typeof(T) == typeof(INfcTransceiver)) { ... }
```

Both constructs are AOT-safe. `this is T` compiles to a token-based type check and
`typeof(T) == typeof(X)` compares runtime type handles; neither asks the trimmer for
metadata it might have removed, and neither needs a source generator. The generic
signature is also what makes the capability graph statically visible: a call to
`TryGetCapability<INfcTransceiver>()` is a concrete instantiation the compiler can see.

## Why not a source generator here

Source generators are the right answer when metadata is unavoidable: JSON contracts,
`LoggerMessage`, regex. NfcSharp has no such need. Adding a generator to replace
`typeof(T) == typeof(X)` would generate code that does exactly the same comparison,
only with more moving parts. The correct fix was to remove the `Type`-based entry
point, not to generate a faster one.

If a future feature has to resolve a capability from a string or a config file, the
plan is a closed dispatch table over the known capability interfaces — a `switch` over
an enum plus a generic helper — not a `Type` lookup.

## Turning the analyzers on

[`Directory.Build.props`](../../Directory.Build.props) now sets:

```xml
<PropertyGroup Condition="!$(MSBuildProjectName.StartsWith('NfcSharp.Platform.')) and !$(MSBuildProjectName.EndsWith('.Tests'))">
  <IsAotCompatible>true</IsAotCompatible>
</PropertyGroup>
```

`IsAotCompatible` implies `IsTrimmable` and switches on the trim, AOT and single-file
analyzers, so the portable projects (`Abstractions`, `Ndef`, `Protocols`, `Tags`,
`Testing`) are checked on every build.

The mobile backends are excluded on purpose. They wrap `Android.Nfc` and CoreNFC
bindings that the analyzers cannot model, and each platform already applies its own
trimming/AOT step during app publication. Test projects are excluded because they are
never published and would only add noise.

## Result

```text
dotnet build NfcSharp.slnx   → 0 warnings, 0 errors (analyzers on)
dotnet test  NfcSharp.slnx   → 97 passed (49 Ndef, 16 Protocols, 32 Tags)
```

## References

| Reference | Used for |
| --- | --- |
| [Native AOT deployment](https://learn.microsoft.com/dotnet/core/deploying/native-aot/) | what the runtime forbids without reflection |
| [Trim self-contained deployments](https://learn.microsoft.com/dotnet/core/deploying/trimming/trim-self-contained) | `IsTrimmable` semantics |
| [`IsAotCompatible`](https://learn.microsoft.com/dotnet/core/project-sdk/msbuild-props#isaotcompatible) | the switch that enables the analyzers |
| [AOT warnings](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#aot-warnings) | how analyzer findings are reported |
| [Source generators](https://learn.microsoft.com/dotnet/csharp/roslyn-sdk/source-generators-overview) | why this commit does not need one |

## How to review it

1. Confirm `INfcTag` has no `Type`-based member.
2. Confirm every adapter still answers `INfcTransceiver` and `INdefTag` through the
   generic method.
3. Confirm the build log shows zero analyzer warnings with `IsAotCompatible` on.
4. Confirm the platform projects are still outside the solution and still import the
   same shared props.
