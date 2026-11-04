# Plan 11: compilations run the SDK's source generators

Status: Done 2026-11-04 (agreed 2026-11-03) · Depends on: 00 · ADR: 0015

## Progress

- **Done** (2026-11-04, branch `sdk-source-generators`): steps 1-5. The `src/Qlcheck` compilation has no errors (33
  before), with 174 trees including the generated ones.
- **Changes from the design:**
  - The load context is not collectible: generators load once per process and are never unloaded. The loader
    registers every dll in the pack folder through `AddDependencyLocation` and resolves dependencies by name from that
    list. Everything else, Roslyn included, comes from qlcheck's own context.
  - `ProjectSettings` keeps every unconditioned property in `Properties`, by case-insensitive name. The opt-in rule
    and the generator-to-property table live in `SdkGenerators`.
  - `CSharpCompilations.IsGenerated(tree)` marks the trees the driver added, and `CompilationContext.SourceTrees`
    leaves them out. Only `magic-literal-shared` walked every tree. `duplicate-code` and `identical-method` read the
    loaded files (`SourceSetContext`) and never saw generated trees. `ConstantUsage` keeps reading every tree on
    purpose: a const that generated code uses in a case label or attribute must stay const.
  - Every compilation row already reported through `ctx.Includes`. The guard test runs every Check over a project
    using `[GeneratedRegex]` and requires each Finding to be in the scanned file.
  - The package-generator test emits a real generator into a package's `analyzers/dotnet/cs/` folder listed in
    `project.assets.json`. It asserts that the type the generator would declare stays unresolved (CS0246) and that
    the assembly is never loaded, rather than inspecting the driver's generator list.
  - Tests use `FixedSourceGenerator`, an `IIncrementalGenerator` that adds one file, with the now-public
    `CSharpCompilations.RunGenerators`.
- **Cost** (`timing.sh`, median of 3, release build, `main` against this branch): full self-scan 13.45 s → 13.53 s
  (+0.6%), taint+flow rows 4.15 s → 4.57 s (+10%), within the 15% budget. A one-check run (`--check no-goto`) went
  from 0.56 s to 1.38 s: loading and running the generators is a fixed cost of about 0.8 s, which a full scan hides
  behind its other work. Accepted. A run whose selected rows never bind could skip the generators, but a row's
  class does not say whether it reads the semantic model (`test-has-assertion` is a syntax row that does), so this
  is left as a candidate. The unit tests take 2 s → 5 s.
- **Self-scan:** 392 → 392. The four files that had errors (`SecretFormats.cs`, `SecretValues.cs`,
  `ConnectionStrings.cs`, `Suppressions.cs`) are now seen by the error-sensitive rows, and none reports there.
  Nothing is handed to plan 13.

## Goal

A project's real build runs source generators; qlcheck's compilations do not. A `[GeneratedRegex]` partial method
therefore has no body (CS8795), and the compilation of `src/Qlcheck` has 33 errors in 4 files
(`Secrets/SecretFormats.cs`, `Secrets/SecretValues.cs`, `Secrets/ConnectionStrings.cs`, `Run/Suppressions.cs`).
Rows that skip files with compile errors are silent there: `NullablePattern`, `RedundantNullCheckPattern`,
`PublicArgumentPattern` and the dataflow rows through `Reach`. Any project using `[GeneratedRegex]`,
`[JsonSerializable]`, `[LibraryImport]` or `[LoggerMessage]` has the same gap.

ADR 0011 says compilations mirror the project build. This plan extends that to source generators, but only the ones the
installed .NET SDK ships: they come with the runtime qlcheck already trusts. Generators from a project's NuGet packages
are third-party code, and qlcheck must not run code from the repositories it scans.

Acceptance:
- The `src/Qlcheck` compilation has no CS8795 errors.
- A test project using `[GeneratedRegex]` and `[JsonSerializable]` compiles without errors, and rows that skip error
  trees report there.
- An ASP.NET project using `[LoggerMessage]` compiles without errors.
- A generator listed under a package's `analyzers/` in `project.assets.json` is never loaded.
- No Finding is ever reported in a generated tree, and compilation-wide indexes (`magic-literal-shared`,
  `duplicate-code`, `identical-method`) ignore generated trees.
- Self-scan wall time grows by at most 15% (`timing.sh`), or the cost is recorded and accepted.

## Current state

- **Compilations:** `CSharpCompilations.CreateWith` calls `CSharpCompilation.Create(assemblyName, trees, references,
  options)` with no analyzers or generators. `CreateForProject` adds the implicit-usings tree as a context tree.
- **Reportable trees:** `CompilationContext.ReportableTrees` and `Includes(tree)` keep context trees from being
  reported. Some compilation rows still index every tree in `Compilation.SyntaxTrees` (for example
  `MagicLiteralSharedPattern` collects literals from all of them).
- **SDK packs:** `SharedFrameworks` already finds `<dotnet root>/packs/<pack>.Ref/<version>/` for the running major
  version. Generators sit beside the reference assemblies, in `analyzers/dotnet/cs/`:
  - `Microsoft.NETCore.App.Ref`: `System.Text.RegularExpressions.Generator`, `System.Text.Json.SourceGeneration`,
    `Microsoft.Interop.LibraryImportGenerator`, `ComInterfaceGenerator`, `JSImportGenerator` (plus
    `Microsoft.Interop.SourceGeneration`, which they share).
  - `Microsoft.AspNetCore.App.Ref`: `Microsoft.Extensions.Logging.Generators`,
    `Microsoft.Extensions.Options.SourceGeneration`, `Microsoft.AspNetCore.App.SourceGenerators`,
    `Microsoft.Extensions.Validation.ValidationsGenerator`, and the opt-in
    `Microsoft.AspNetCore.Http.RequestDelegateGenerator` and `Microsoft.Extensions.Configuration.Binder.SourceGeneration`,
    plus analyzers and code fixes that are not generators.
- **Roslyn:** qlcheck uses `Microsoft.CodeAnalysis.CSharp` 5.9.0, newer than the Roslyn the .NET 10 generators are built
  against, so they load.

## Design

### 1. Finding the generators (`SdkGenerators`, beside `SharedFrameworks`)

- Look in the reference packs `SharedFrameworks` already resolves: always `Microsoft.NETCore.App.Ref`, and
  `Microsoft.AspNetCore.App.Ref` when `SharedFrameworks` gives the project ASP.NET.
- Load each `analyzers/dotnet/cs/*.dll` as an `AnalyzerFileReference` through one process-wide loader (a collectible
  `AssemblyLoadContext` per pack directory, so shared dependencies such as `Microsoft.Interop.SourceGeneration` resolve
  next to the generator). Keep only `GetGenerators(LanguageNames.CSharp)`; analyzers and code fixes are never run.
- Loaded once per process (`Lazy`), like the reference assemblies.

### 2. Opt-in generators follow the project

The SDK removes two generators unless an MSBuild property turns them on (`OffByDefaultAnalyzer` in
`Microsoft.NET.Sdk.FrameworkReferenceResolution.targets`, SDK 10.0.111). qlcheck does the same, reading the
unconditioned properties from the csproj through `ProjectSettings`:

| Generator | On when |
|---|---|
| `Microsoft.AspNetCore.Http.RequestDelegateGenerator` | `EnableRequestDelegateGenerator` is `true`, or it is unset and `PublishTrimmed` or `PublishAot` is `true` |
| `Microsoft.Extensions.Configuration.Binder.SourceGeneration` | `EnableConfigurationBindingGenerator`, by the same rule |

Every other generator in the packs, `ValidationsGenerator` included, is on by default.

### 3. Running them

- After `CSharpCompilation.Create`, run `CSharpGeneratorDriver.Create(generators, parseOptions: <the trees' options>)`
  and `RunGeneratorsAndUpdateCompilation`. Both `Create` (loose files) and `CreateForProject` run the
  `Microsoft.NETCore.App.Ref` generators; only projects that use ASP.NET get the ASP.NET ones.
- **Generated trees are context trees:** they join the compilation so calls bind, but they are never reportable and
  never part of a compilation-wide index. One helper, for example `CompilationContext.SourceTrees`, gives the scanned
  trees only, and every row that walks `Compilation.SyntaxTrees` moves to it. A test walks the compilation rows and
  fails if any row reports in, or reads literals from, a generated tree.
- **A generator that throws** produces a diagnostic, and the compilation keeps the other generators' output. That is
  never worse than today.

### 4. Not changed

- **Package generators and analyzers** (`project.assets.json` `analyzers`) are never loaded, by D1.
- **Analyzer diagnostics** (from the SDK's analyzers) are not reported; qlcheck's rows are its Checks.

## Implementation steps (test-first, one commit each)

1. **ADR 0015 and generator discovery.** Write `docs/adr/0015-sdk-source-generators-only.md`. Red,
   `SdkGeneratorsTests`: the NETCore pack yields the regex and JSON generators; ASP.NET settings add the logging
   generator; the opt-in generators appear only with their property; no analyzer type is returned; a missing pack gives
   an empty list. Green: `SdkGenerators` and the `ProjectSettings` properties.
2. **Running generators.** Red, `CSharpCompilationsTests`: a loose file with `[GeneratedRegex]` compiles without
   CS8795; a project with `[JsonSerializable]` compiles cleanly; a project whose `project.assets.json` lists a package
   generator does not load it (assert on the driver's generator list). Green: the driver in `CreateWith`.
3. **Generated trees are never reported or indexed.** Red: a compilation-row test over a project with
   `[GeneratedRegex]` gives no Finding in a generated tree, and `magic-literal-shared` does not count literals from
   generated code. Green: `SourceTrees` and the rows that walk all trees.
4. **Cost.** Run `timing.sh` against the baseline and record the change. If it is over 15%, cache the driver per
   project between compilations, or record the cost and the reason to accept it.
5. **Self-scan.** Run `./run .`. The 4 files that had errors are no longer skipped by the error-sensitive rows, so
   Findings may appear there. Record them in Progress and hand them to plan 13. Update `docs/plans/README.md`.

## Files touched

- New: `src/Qlcheck/Languages/CSharp/SdkGenerators.cs`, `docs/adr/0015-sdk-source-generators-only.md`
- Changed: `CSharpCompilations.cs`, `ProjectSettings.cs`, `SharedFrameworks.cs` (expose the pack folder),
  `Catalog/CompilationContext.cs`, the compilation rows that walk every tree
- Tests: `SdkGeneratorsTests.cs` (new), `CSharpCompilationsTests.cs`, compilation-row tests
- Docs: this plan, `docs/plans/README.md`, `docs/adr/0015-…`

## ADR needed?

Yes, **0015: compilations run the SDK's source generators, never a package's.** It is hard to reverse, since rows
start to see generated members. Without the reason it is surprising (why are package generators ignored?), and it was
a real trade-off (completeness against running third-party code).

## Risks

- **Running code in-process.** SDK generators are Microsoft code shipped with the runtime that already runs qlcheck,
  but they are still executed. A crash is contained by the driver, and no package code is loaded.
- **Version skew.** A newer SDK could ship a generator built against a newer Roslyn than qlcheck's 5.9.0. It then fails
  to load; the loader catches this, skips that generator, and the compilation is as it is today.
- **Missing MSBuild inputs.** Some generators read `build_property.*` options (for example root namespace or
  interceptor settings). Without them they use defaults. If a generator produces errors because of a missing option,
  pass that option from `ProjectSettings` through an `AnalyzerConfigOptionsProvider`.
- **Scan time.** The regex generator does real work per pattern. Step 4 measures it.

## Effort

About 1½ days: discovery and opt-in ½ day, driver and context trees ½ day, cost and self-scan ½ day.

## Decisions (resolved)

- **D1. Only the generators in the installed SDK's reference packs run**: NETCore always, ASP.NET when the project
  uses it, opt-in ones only with their MSBuild property. Generators from NuGet packages never run, so qlcheck runs no
  code from the repositories it scans.
