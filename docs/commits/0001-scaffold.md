# 0001 — Solution and project layout

> Commit: `chore: scaffold the solution and project layout`
> Scope: build configuration and project files only. No NFC logic yet.

## Why this commit is first

The library is organised around a small dependency graph, and that graph is the
first design decision a reader needs. Committing the project layout before any
code makes the boundaries reviewable on their own:

- `NfcSharp.Abstractions` has no dependencies.
- `NfcSharp.Ndef` depends only on abstractions.
- `NfcSharp.Protocols` depends only on abstractions.
- `NfcSharp.Tags` depends on abstractions, NDEF and protocols.
- `NfcSharp.Testing` depends on all four.
- Each test project mirrors the library it exercises.

Nothing in this commit compiles an NFC type, so there is no behaviour to review
yet — only the constraints that later commits must respect.

## How the build is wired

### SDK pin

[`global.json`](../../global.json) pins .NET SDK `10.0.401` with
`rollForward: latestFeature`. A contributor gets the same compiler and analyser
set as CI without installing an exact patch release.

### Central package management

[`Directory.Packages.props`](../../Directory.Packages.props) owns every package
version. Projects reference packages without a `Version`, so a test dependency
cannot drift between the three test projects. `CentralPackageTransitivePinningEnabled`
keeps transitive versions pinned as well.

### Shared compiler settings

[`Directory.Build.props`](../../Directory.Build.props) applies to every project:

- `Nullable` and `ImplicitUsings` are on, so nullability is part of the API
  contract rather than an afterthought.
- `GenerateDocumentationFile` is on; `CS1591` is suppressed so missing XML
  comments are not errors while the API is still moving.
- `EnableNETAnalyzers` with `AnalysisLevel=latest` treats the SDK analysers as
  part of the build.
- `IsPackable=false` by default; the five shipping libraries opt in with a
  `PackageId` and package description.

### Solution format

[`NfcSharp.slnx`](../../NfcSharp.slnx) is the XML solution format supported by
the .NET 10 SDK. It groups projects under `/src/` and `/tests/` and deliberately
omits the Android and iOS projects, which are committed later and are not
portable build targets.

### Line endings

[`.gitattributes`](../../.gitattributes) normalises text files to LF and leaves
binary files alone, matching [`/.editorconfig`](../../.editorconfig). Without it,
`core.autocrlf` on Windows rewrites every file on checkout and adds noise to
every diff.

## What is deliberately absent

- No `README` or user documentation; those arrive after the API is complete.
- No platform projects in the solution; they cannot be built on a machine
  without the mobile workloads.
- No `Directory.Build.targets`, no custom MSBuild tasks and no source generators.
  The build stays plain SDK-style until a concrete need appears.

## References

This commit does not implement an NFC specification, so the references are build
and tooling references:

| Reference | Used for |
| --- | --- |
| [.NET SDK `global.json`](https://learn.microsoft.com/dotnet/core/tools/global-json) | Pinning the SDK and roll-forward policy |
| [Central package management](https://learn.microsoft.com/nuget/consume-packages/central-package-management) | Single source of package versions |
| [MSBuild properties for the .NET SDK](https://learn.microsoft.com/dotnet/core/project-sdk/msbuild-props) | `Nullable`, `ImplicitUsings`, analysers, XML docs |
| [`.slnx` solution format](https://learn.microsoft.com/dotnet/core/project-sdk/overview) | Solution layout |
| [`gitattributes`](https://git-scm.com/docs/gitattributes) | LF normalisation |
| [EditorConfig](https://editorconfig.org/) | Per-language formatting rules |

## How to review it

1. Check the dependency direction in the five `.csproj` files.
2. Confirm every shipping library sets `PackageId` and `IsPackable=true`.
3. Confirm the solution contains only the portable projects.
4. Run `dotnet build NfcSharp.slnx`; an empty solution must still build cleanly.

The next commit starts the NDEF model from `NdefRecord` and the text/URI
well-known records.
