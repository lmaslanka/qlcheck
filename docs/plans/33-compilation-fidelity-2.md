# Plan 33: compilation fidelity, round 2: SDK `OutputType` defaults and `<LangVersion>`

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 21 (previous plan in the chain), 00 (this extends its `ProjectSettings` and
ADR 0011, which calls a missing project setting a fidelity bug)

## Progress

- **Step 1, `OutputType` defaults per SDK:** `ProjectSettings.Sdks` keeps every SDK the project names (`Project/@Sdk`
  entries, `<Sdk Name>`, `<Import Sdk>`, versions removed); `Sdk` is the first. A project naming
  `Microsoft.NET.Sdk.Web`, `.Worker` or `.BlazorWebAssembly` (any case) reads `<OutputType>` from the csproj alone and
  defaults to `Exe`; other SDKs keep the props-then-csproj value, else `Library`. A Web SDK project's top-level
  `Program.cs` now gets its `null-dereference` (`NullablePatternTests`). One existing test changed:
  `A_package_assembly_wins_over_the_pack_copy_of_the_same_file` compiles a Web SDK project with no `Main`, which now
  gets CS5001 with no location, so it asserts no error *in source*, as `ErrorTrees` reads them. Self-scan 0.
- **Step 2, `<LangVersion>` and per-project parse options:** `ProjectSettings.LanguageVersion` is the effective
  version: an unconditioned `<LangVersion>` (Roslyn's `TryParse`; `default`/`latest`/`latestMajor` and an unparsable
  value give C# 14), else the default of `ParseFramework`, else C# 14. `ParseFramework` is D1's choice
  (`MaxBy` of the default version, so the first listed wins a tie). `RunCatalog` groups by csproj, loads each
  `ProjectSettings` once and parses each group with `settings.ParseOptions` (a new `Parse` helper, after the
  self-scan's `method-complexity` on `RunCatalog`); `CatalogRun.Execute` and `CreateForProject` take the settings
  (optional, loaded when absent). Change from the design: the global-usings tree parses with the **scanned trees'**
  options, not `settings.ParseOptions`, so a caller that parsed its trees itself (the tests do) still gets one
  language version per compilation. End to end (`LanguageVersionRunTests`): on `net9.0` a local named `field` in an
  accessor leaves the file judged and `int field` read by `Value => field` is not `unread-private-field`; on
  `net10.0` it is; a `net8.0` ImplicitUsings project compiles. Self-scan 0.
- **Step 3, preprocessor symbols:** `ProjectSettings.PreprocessorSymbols` joins `ParseOptions`. Change from the design,
  after reading the SDK files: the order is the props file's `DefineConstants`, then `TRACE`
  (`Microsoft.NET.Sdk.CSharp.props` runs after `Directory.Build.props`), then the csproj's, then `DEBUG` and the
  framework symbols (targets). So a props file's replacing value keeps `TRACE`, and a csproj's drops it. Entries that
  are not identifiers (another `$(Property)`) are dropped. `FrameworkSymbols` gives the family, version and
  `_OR_GREATER` series from the SDK's known-version lists; `netX.0` gets every `NET5_0`..`NETX_0` and all seven
  `NETCOREAPP` ones. End to end: `#if DEBUG` code is inspected in a project, not outside one; the
  `NET10_0_OR_GREATER` branch is active on `net10.0`, its `#else` on `netstandard2.0`. The self-scan's 54
  `magic-literal` Findings on the first version tables (`new Version(1, 0)`) went once they became `string[]` fields.
  Self-scan 0.
- **Step 4, self-scan and docs:** `./run .` gives 0 Findings; catalog unchanged (345). ADR 0011's "Build properties"
  bullet is amended; README "Compilations mirror the build" names `LangVersion`, `DefineConstants` and the SDK
  `OutputType` default. Plans 23 (`escape-field-keyword` reports only in C# 14 projects), 29 (D9) and 31 (D5's
  "library") no longer describe the old behaviour.

## Goal

Two project settings that `dotnet build` honours and qlcheck does not. Both make a correct file look broken, and then
the Checks that skip files with compile errors go quiet on it. The second also gives a wrong Finding.

1. **`<OutputType>` default per SDK.** An unset `<OutputType>` is read as a library, but the Web, Worker and Blazor
   WebAssembly SDKs make it `Exe`. Every web or worker app made from a `dotnet new` template leaves it unset, so its
   top-level-statement `Program.cs` gets CS8805 ("must be an executable") and the five Nullable findings skip that
   file:

   ```csharp
   // app.csproj: <Project Sdk="Microsoft.NET.Sdk.Web">, no <OutputType>
   var builder = WebApplication.CreateBuilder(args);
   string? name = builder.Configuration["Name"];
   Console.WriteLine(name.Length);   // null-dereference: missing today, found once the project is an Exe
   ```

2. **`<LangVersion>` is ignored.** Every file is parsed as C# 14, whatever the project's language version. In C# 13
   and older, `field` in a property accessor is an ordinary name; in C# 14 it is the backing-field keyword. So on a
   `net9.0` project:

   ```csharp
   private readonly int field = 3;
   public int Value => field;    // C# 13 reads the member. qlcheck reads C# 14's backing field and reports
                                 // unread-private-field on the member; removing it breaks the build.
   ```

   And a local named `field` in an accessor, legal in C# 13, is a CS9273 error under C# 14. That whole file then
   counts as having compile errors and twelve Checks skip it.

Acceptance:
- Red-first tests for every SDK default, every `<LangVersion>` form and target framework below. Also end-to-end
  tests on temp projects: the web `Program.cs` above gets its `null-dereference`, and the `net9.0` file above gets no
  `unread-private-field`.
- Self-scan stays 0. All three qlcheck projects target `net10.0` with no `<LangVersion>` (C# 14, as today).
  `src/Qlcheck` sets `<OutputType>Exe</OutputType>`. The two test projects use `Microsoft.NET.Sdk` (library, as
  today). No file has an `#if`.
- Catalog counts unchanged (345): no Check is added or removed.

## Current state

### `<OutputType>`

- `ProjectSettings.OutputKindOf` (`ProjectSettings.cs:177-183`) maps `exe` and `winexe`, and maps anything else,
  including no value, to `DynamicallyLinkedLibrary`. The value comes from the merged properties of the nearest
  `Directory.Build.props` and the csproj (`:92-96`, `:124-133`). `CSharpCompilations.CreateForProject`
  (`CSharpCompilations.cs:32-39`) applies it. Nothing else in `src/` reads `OutputKind`.
- `SdkOf` (`ProjectSettings.cs:152-166`) keeps one SDK name: the first entry of `Project/@Sdk`, else the first
  `<Sdk Name>`, else the first `<Import Sdk>`, with any `/version` removed.
- **The real defaults**, read from the installed SDKs (10.0.104, 10.0.300, 10.0.404 and 11.0.100 agree). Each was
  then confirmed with `dotnet msbuild -getProperty:OutputType` on scratch projects:

  | SDK | Default | Where | Overridden by `Directory.Build.props`? | by the csproj? |
  |---|---|---|---|---|
  | `Microsoft.NET.Sdk` | `Library` | `Microsoft.NET.Sdk.props:38`, only if empty | yes | yes |
  | `Microsoft.NET.Sdk.Web` | `Exe` | `Microsoft.NET.Sdk.Web.ProjectSystem.props:16`, unconditional | **no** | yes |
  | `Microsoft.NET.Sdk.Worker` | `Exe` | `Microsoft.NET.Sdk.Worker.props:15`, unconditional | **no** | yes |
  | `Microsoft.NET.Sdk.BlazorWebAssembly` | `Exe` | `...BlazorWebAssembly.Current.props:14`, then Web.ProjectSystem | **no** | yes |
  | `Microsoft.NET.Sdk.Razor`, `.WebAssembly`, `.WindowsDesktop` | `Library` | none set | yes | yes |
  | `Aspire.AppHost.Sdk` 17.0.1, `Microsoft.Azure.Functions.Worker.Sdk` 2.1.0 | `Library` | none set | yes | yes |
  | `MSTest.Sdk` 4.5.3, `Microsoft.NET.Test.Sdk` package | `Exe` | their **targets**, after the csproj | no | no |

  - The Web and Worker SDKs import `Microsoft.NET.Sdk`'s `Sdk.props` first, and that is what imports
    `Directory.Build.props`. Their own unconditional `<OutputType>Exe</OutputType>` comes after it, so a props file's
    `Library` loses (measured: Web, Worker and BlazorWebAssembly with a props file saying `Library` evaluate to `Exe`).
  - `<Sdk Name="Microsoft.NET.Sdk.Web" />` and `<Import Sdk="Microsoft.NET.Sdk.Worker" .../>` evaluate to `Exe` too.
    `Sdk="Microsoft.NET.Sdk.Web; Microsoft.NET.Sdk.Razor"` is `Exe`, and so is the same list in the other order.
  - Aspire, Functions and MSTest.Sdk are not installed here. Their packages were downloaded from nuget.org and their
    `.props`/`.targets` searched. Aspire and Functions set no `OutputType`, so such a project is an `Exe` only when
    it says so, which qlcheck already reads.
- **Templates** (`templates/11.0.0`, extracted): `web`, `webapi`, `webapiaot`, `mvc`, `razor`, `grpc`, `blazor`,
  `blazorwasm` and `worker` all leave `<OutputType>` unset. `console`, `xunit`, `nunit` and `mstest` set `Exe`.
- **What goes quiet: smaller than first reported.** CS8805 is a compilation-level diagnostic. It shows in
  `Compilation.GetDiagnostics()` on `Program.cs`, but not in `SemanticModel.GetDiagnostics()` or
  `GetDeclarationDiagnostics()` (Roslyn 5.9 probe). Files with compile errors are skipped in two ways:
  - `CompilationContext.ErrorTrees` (`CompilationContext.cs:26-30`, from compilation diagnostics) is used by
    `NullablePattern` (`NullablePattern.cs:27`). It silences the five Nullable findings: `non-nullable-uninitialized`,
    `null-dereference`, `nullable-argument`, `nullable-assignment` and `nullable-return`. **These go quiet.**
  - `ctx.Model.GetDiagnostics()` per tree is used by `redundant-cast`, `redundant-null-check`,
    `redundant-null-forgiving`, `redundant-type-test`, `validate-public-arguments`, `no-infinite-loop` and
    `reachable-branch` (`RedundantCastPattern.cs:22`, `RedundantNullCheckPattern.cs:20`,
    `RedundantNullForgivingPattern.cs:26`, `RedundantTypeTestPattern.cs:19`, `PublicArgumentPattern.cs:27`,
    `Dataflow/Reach.cs:77-78`). It does not see CS8805, so **these still report** in `Program.cs`.
  - `unused-using` skips only trees with an unresolved name (`UnusedUsingPattern.cs:11-14`, `:20-24`), so it is not
    affected.

  So the cost is the five Nullable findings, in the one top-level-statement file of each Web, Worker or Blazor
  WebAssembly project.
- **Reproduced** (2026-12-08) with the built `qlcheck.dll` on a scratch `Microsoft.NET.Sdk.Web` project whose
  `Program.cs` and `Other.cs` each hold an identity cast, a dereference of a `string?` and, in `Program.cs`, an
  `if (false)`. Without `<OutputType>`, `Program.cs` got `redundant-cast` and `reachable-branch` but no
  `null-dereference`, while `Other.cs` got both of its Findings. With `<OutputType>Exe</OutputType>`,
  `Program.cs:6 null-dereference` appeared.
- **Exe without an entry point is harmless.** An `Exe` compilation with no `Main` gets CS5001 with no location
  (`Location.None`), so no tree becomes an error tree. This happens when only part of a project is scanned, or for a
  test project whose generated `AutoGeneratedProgram.cs` lives in `obj/` and is not loaded. Two `Main`s give CS0017
  on a tree, but the real build fails on that too.

### `<LangVersion>`

- `CSharpTrees.Parse` (`CSharpTrees.cs:8-9`) calls `CSharpSyntaxTree.ParseText(file.Text, path: file.Path)`, which
  uses `CSharpParseOptions.Default`: `LanguageVersion.Default`, which is C# 14 in Roslyn 5.9, and no preprocessor
  symbols. Nothing in `src/` reads `LangVersion`, `DefineConstants` or `TargetFramework` for parsing. Plan 00 chose
  this on purpose ("Parse options are unchanged: latest language version, no preprocessor symbols", its Design §3).
- **Trees are parsed before the project is known.** `CSharpLanguage.RunCatalog` parses every loaded file into one
  dictionary (`CSharpLanguage.cs:74`) and only then groups the files by `FindCsproj` (`:75`). The same dictionary
  feeds each `CatalogRun.Execute` and the run-wide `ExecuteSourceSet` (`:78`, `:81`). There is no tree cache across
  runs.
- `ProjectSettings.Load` runs twice per project: `CSharpCompilations.cs:34` and `CatalogRun.cs:36`.
- Other parses: `ImplicitUsingsTree.For` parses the global-usings tree with default options
  (`ImplicitUsingsTree.cs:57`, `:69`). `RunGenerators` already takes the first tree's options
  (`CSharpCompilations.cs:85`). `RedundantNullForgivingPattern` keeps `ctx.Tree.Options` when it compiles a copy
  (`:52`). `CommentedCodePattern` parses comment text as a script at `Latest` (`:18`). `CoverageMap` parses for body
  detection (`CoverageMap.cs:98`, `:112`).
- **Roslyn needs one language version per compilation.** `CSharpCompilation.Create` with a C# 12 tree and a C# 14 tree
  throws `ArgumentException: Inconsistent language versions`. Different preprocessor symbols per tree are allowed
  (probe).
- **Default language version per target framework**, from `Roslyn/Microsoft.CSharp.Core.targets:6-32` in every
  installed SDK, and confirmed with `dotnet msbuild -getProperty:LangVersion` on SDK 11.0.100:

  | Target framework | Default |
  |---|---|
  | `net4x` (`net48`, `net472`), `netstandard1.x`/`2.0`, `netcoreapp1.x`/`2.x`, anything else | 7.3 |
  | `netcoreapp3.x`, `netstandard2.1` | 8.0 |
  | `netX.0` (X ≥ 5; a platform suffix such as `net8.0-windows` changes nothing) | 9 + (X − 5): net8 12, net9 13, net10 14 |
  | `net11.0` | 15 on SDK 11, but 14 on SDK 10: capped at the SDK's `_MaxAvailableLangVersion` |

  - The rule runs in **targets**, only when `LangVersion` is empty. So `<LangVersion>` in `Directory.Build.props` or
    the csproj wins (measured: a props file's `12` applies to a `net10.0` project).
  - `<LangVersion>default</LangVersion>` is not empty, so it skips the target-framework rule and reaches the
    compiler as "default": the compiler's latest major version, not the framework's default.
  - `EnablePreviewFeatures=true` gives `Preview` only on the SDK's newest framework (net11 on SDK 11 yes, net10 no).
  - A multi-targeting outer build has no `LangVersion`. Each inner build has its own (`net8.0;net10.0` gives 12 and
    14).
- **Roslyn 5.9 (qlcheck's) knows C# 14 at most.** `LanguageVersionFacts.TryParse` accepts `latest`, `latestMajor`,
  `default`, `preview` (any case), `7.3`, `8`, `13.0`, `ISO-2` and the like. `15`, `15.0`, a typo and empty all fail.
  `Latest`, `LatestMajor` and `Default` all map to C# 14.
- **Reproduced** (2026-12-08), built `qlcheck.dll`, scratch `net9.0` projects (C# 13):
  - **A local named `field` in an accessor** (`var field = _size; return field;`), plus an identity cast and a
    `string?` dereference in another method of the same file. `dotnet build` succeeds with CS8602. qlcheck reported
    nothing for the file. With the local renamed, it reported `redundant-cast` and `null-dereference`. CS9273 is a
    binding error, so all twelve skipping Checks above go quiet, not just the five.
  - **`private readonly int field = 3; public int Value => field;`** qlcheck reported `unread-private-field` on the
    member. Under C# 14 that is right (CS9258 warns that `field` now means the backing field). Under the project's
    C# 13 the member is read, and removing it breaks the build.
  - Other C# 14 breaks seen in the probe: a type named `extension` is CS9306 under C# 14 only. Overload resolution
    for `array.Contains(x)` and `array.Reverse()` (first-class spans) bound to `Enumerable` under both 13 and 14
    against net10 references, so no change was seen there.
- **Preprocessor symbols are ignored too.** No tree gets a symbol, so `#if DEBUG` and `#if NET8_0_OR_GREATER`
  blocks are disabled text, never inspected. Their `#else` branches (often polyfills for old frameworks) are
  inspected and bound against net10 references instead. The real build defines `TRACE`, the configuration (`DEBUG`
  or `RELEASE`), framework symbols, and `<DefineConstants>` (SDK targets `Microsoft.NET.Sdk.CSharp.props:21-22`,
  `Microsoft.NET.Sdk.CSharp.targets:31`, `Microsoft.NET.Sdk.BeforeCommon.targets:188-296`). Measured with
  `-t:AddImplicitDefineConstants`:
  - `net10.0` Debug: `TRACE;DEBUG;NET;NET10_0;NETCOREAPP`, `NET5_0_OR_GREATER` to `NET10_0_OR_GREATER`, and
    `NETCOREAPP1_0_OR_GREATER` to `NETCOREAPP3_1_OR_GREATER`.
  - `netstandard2.0`: `NETSTANDARD;NETSTANDARD2_0;NETSTANDARD1_0_OR_GREATER;...;NETSTANDARD2_0_OR_GREATER`.
  - `net48`: `NETFRAMEWORK;NET48;NET20_OR_GREATER;...;NET48_OR_GREATER`.
  - `net8.0-windows` adds `WINDOWS;WINDOWS7_0;WINDOWS7_0_OR_GREATER`. Release has `RELEASE` in place of `DEBUG`.

  Whether to fix this here is D2. It is a scope question.
- **Plan 23 (`escape-field-keyword`) assumes C# 14 everywhere.** Its Current state says "qlcheck parses every file as
  C# 14", and its Design judges files with errors "anyway", because the local and lambda-parameter shapes "are CS9273
  errors under C# 14 though they compile in the project's own older language version". After this plan, a C# 13 or
  older project parses `field` as an `IdentifierName` that binds to the member. That code is correct for that project,
  and the row's `FieldExpressionSyntax` matcher finds nothing there. In a C# 14 project nothing changes, and CS9273
  there is a real build error. The row then reports only where the meaning has really changed, which is what its
  revival decision asked for. Plan 23's text needs updating (see the last step).

## Design

### 1. `OutputType` defaults per SDK

- `ProjectSettings` keeps every SDK name it sees: each entry of `Project/@Sdk` (split on `;`), each `<Sdk Name>` and
  each `<Import Sdk>`, with versions removed. `Sdk` (the first) stays as it is for `ImplicitUsingsTree` and
  `SharedFrameworks`.
- **Exe-default SDKs:** `Microsoft.NET.Sdk.Web`, `Microsoft.NET.Sdk.Worker` and `Microsoft.NET.Sdk.BlazorWebAssembly`,
  compared case-insensitively. A project using any of them is `ConsoleApplication` unless **the csproj itself** sets
  `<OutputType>` (an unconditioned one, as today). A `Directory.Build.props` value is ignored for these SDKs, matching
  the import order measured above.
- Every other SDK keeps today's rule: the merged props-then-csproj value, else `Library`.
- **Not modelled:** test SDKs. `Microsoft.NET.Test.Sdk` and `MSTest.Sdk` set `Exe` in targets imported from NuGet
  packages, which the in-process reader does not see (ADR 0011). Nothing changes for them, since a test project has
  no top-level statements and its generated entry point stays in `obj/` (D4). `Directory.Build.targets` remains
  unread.

### 2. Language version and parse options per project

- **`ProjectSettings.LanguageVersion`** (Roslyn's `LanguageVersion`):
  1. An unconditioned `<LangVersion>` from the props file or the csproj (the csproj wins, as today) goes through
     `LanguageVersionFacts.TryParse`. `default`, `latest` and `latestMajor` parse to Roslyn's latest (C# 14); this is
     right for `default`, which bypasses the framework default in MSBuild too. `preview` gives `Preview`. A value
     Roslyn 5.9 rejects (`15`, a typo) gives `Latest`, today's behaviour.
  2. Otherwise, the default of the selected target framework (D1), from the table above. A number Roslyn rejects
     (`net11.0` gives 15) gives `Latest`.
  3. Otherwise (no target framework read, for example one set in `Directory.Build.targets` or under a condition),
     `Latest`, as today.
  - `EnablePreviewFeatures` is ignored: it gives `Preview` only on the SDK's newest framework, and qlcheck does not
    know the SDK.
- **`ProjectSettings.ParseOptions`:** `CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion)` (plus
  symbols, if D2 says so). Documentation mode stays at its default.
- **Flow:**
  - `CSharpLanguage.RunCatalog` groups the loaded files by `FindCsproj` first. It loads `ProjectSettings` once per
    csproj and parses each group's files with `settings.ParseOptions`. Files outside any csproj use
    `CSharpParseOptions.Default` (C# 14, no symbols), as today. The `trees` dictionary still holds every file, so
    `ExecuteSourceSet` is unchanged.
  - `CSharpTrees.Parse(SourceFile, CSharpParseOptions?)`: the options are optional, so `CoverageMap` keeps the default
    (it only looks for method bodies).
  - `CatalogRun.Execute` and `CSharpCompilations.CreateForProject` take the loaded `ProjectSettings` in place of
    reloading it (`CatalogRun.cs:36`, `CSharpCompilations.cs:34`): one `Load` per project instead of two.
  - `ImplicitUsingsTree.For` parses with `settings.ParseOptions`. Without that, a C# 12 project's compilation throws
    `Inconsistent language versions`.
  - Generators (`CSharpCompilations.cs:85`) and `RedundantNullForgivingPattern`'s copy already follow the trees'
    options.
  - `CommentedCodePattern` stays at `Latest`: it asks whether comment text is code at all, not whether this project
    could compile it.
- **Multi-targeting:** one compilation per csproj, as today (plan 00 kept multi-target fidelity out of scope). The
  framework that sets the language version (and the symbols, if D2 says so) is chosen per D1.
- **Limits:** C# 15 code (a `net11.0` project, or `latest` on SDK 11) is parsed as C# 14 until qlcheck's Roslyn moves
  on. That is today's behaviour for every file, now confined to those projects. Rows that suggest syntax newer than
  the project's language version are D3.

### 3. Preprocessor symbols (only if D2 says so)

- **Start:** `TRACE`. Each unconditioned `<DefineConstants>` (props file, then csproj, in order) either appends its
  other entries, when it contains `$(DefineConstants)`, or replaces the list. A csproj that writes
  `<DefineConstants>FOO</DefineConstants>` drops `TRACE`, as MSBuild does.
- **Then add** `DEBUG` (the `dotnet build` default configuration, D2), and the framework symbols of the selected
  framework (D1): the family (`NET` and `NETCOREAPP`, `NETSTANDARD` or `NETFRAMEWORK`), the version (`NET10_0`,
  `NETSTANDARD2_0`, `NET48`) and the `_OR_GREATER` series, as listed above. None of these when
  `DisableImplicitFrameworkDefines` is `true`.
- **Not modelled:** platform symbols (`WINDOWS`, `ANDROID`, ...) and conditioned `DefineConstants`.

### ADR

ADR 0011 is amended, not replaced. Its "Build properties" list gains `<LangVersion>`, the SDK `OutputType` defaults
and, with D2, the preprocessor symbols. Plan 00's "parse options are unchanged" no longer holds. The principle is the
same: a missing setting is a fidelity bug.

### Messages

None change.

## Decisions

Agreed with the recommendation (user, 2026-12-08):

- **D1. Which target framework a multi-targeting project is parsed for.** Recommended: the one with the highest default
  language version (ties: the first listed). It matches the net10 references every compilation binds against (plan
  00). It also catches the real C# 14 meaning change of the `net10.0` build, which plan 23 exists to report. A CS9273
  there is a real error of that build. Alternatives: the lowest, where all code outside `#if` must compile, so fewer
  false errors but the C# 14 build's meaning is missed; or the first listed, which is what Visual Studio shows by
  default. An explicit `<LangVersion>` makes the choice moot for the language version.
- **D2. Preprocessor symbols: in this plan or not.** Today no symbol is defined (Current state), so `#if DEBUG` and
  `#if NET...` code is never inspected and old-framework `#else` branches are. Recommended: include it as its own step
  (step 3), since it uses the same per-project parse options and the same framework choice (D1). Use the `Debug`
  configuration, `dotnet build`'s default, so `#if DEBUG` code is inspected and `#if RELEASE` code is not.
  Alternatives: a separate plan (keeps this one to the two reported bugs); or not at all (accept ADR 0011's partial
  fidelity for `#if`).
- **D3. Rows that suggest syntax newer than the project's language version.** For example, `switch-pattern` (switch
  expressions, C# 8) and `redundant-type-test`'s `is not null` (C# 9) give advice that breaks a `netstandard2.0`
  (C# 7.3) build. After this plan the tree's `Options.LanguageVersion` is right, so a row could gate on it.
  Recommended: out of scope here, recorded as a follow-up next to plan 24a's target-framework gate (its D4).
  Alternative: gate those rows here. Done by [plan 36](36-language-version-gate.md): `CSharpFeatures.Allow`
  gates on the oldest C# version any target compiles with (`ProjectFacts.LanguageVersion`), not the tree's.
- **D4. Test projects as `Exe`.** `Microsoft.NET.Test.Sdk` and `MSTest.Sdk` make test projects `Exe` from their
  targets. Recommended: leave them `Library`: no Finding changes either way (no top-level statements, and CS5001 has
  no location), and the package's targets are outside what the reader models. Alternative: treat a
  `PackageReference` to `Microsoft.NET.Test.Sdk`, or the `MSTest.Sdk` SDK, as `Exe`, so `OutputKind` matches the
  build for plan 31's library test (its D5 already checks for test frameworks separately).

## Implementation steps (one commit each, test-first)

1. **`OutputType` defaults per SDK.**
   - Red (`ProjectSettingsTests`):
     - no `<OutputType>` gives `ConsoleApplication` for `Sdk="Microsoft.NET.Sdk.Web"`, `.Worker`,
       `.BlazorWebAssembly`, `Sdk="Microsoft.NET.Sdk.Web/10.0.0"`, `<Sdk Name="Microsoft.NET.Sdk.Web" />`,
       `<Import Sdk="Microsoft.NET.Sdk.Worker" .../>`, and `Sdk="Microsoft.NET.Sdk.Razor;Microsoft.NET.Sdk.Web"`;
     - a csproj `Library` wins for the Web SDK, but a `Directory.Build.props` `Library` does not;
     - `Library` stays for `Microsoft.NET.Sdk`, `.Razor`, `Aspire.AppHost.Sdk` and `MSTest.Sdk` (D4);
     - a props file's `Exe` still applies to `Microsoft.NET.Sdk`.
   - Red, end to end (temp project, as `CatalogTests.cs:641`): a Web SDK project's top-level `Program.cs` with a
     `string?` dereference gets `null-dereference`, and the compilation has no CS8805.
   - Green: SDK names list, the Exe default, and the csproj-only `OutputType` read.
2. **`<LangVersion>` and per-project parse options.**
   - Red (`ProjectSettingsTests`), `LanguageVersion`:
     - `net48`, `netstandard2.0` and `netcoreapp2.1` give 7.3; `netstandard2.1` and `netcoreapp3.1` give 8;
       `net5.0` gives 9; `net8.0` and `net8.0-windows` give 12; `net9.0` gives 13; `net10.0` gives 14; `net11.0`
       and no framework give `Latest`;
     - explicit `13`, `13.0`, `7.3`, `preview`, and `default` on `net8.0` (`Latest`, not 12); `latestMajor`, `15`
       and `bogus` give `Latest`;
     - a props file's value is inherited and overridden by the csproj; a conditioned one is ignored;
     - `net8.0;net10.0` follows D1.
   - Red, end to end on temp `net9.0` projects:
     - a local named `field` in an accessor leaves the file judged (`null-dereference` elsewhere in it is reported);
     - `int field` read by `Value => field` gives no `unread-private-field`;
     - on `net10.0`, the same code does get `unread-private-field`;
     - a `net8.0` ImplicitUsings project compiles without `Inconsistent language versions`;
     - files outside a csproj still parse as C# 14.
   - Green: `ProjectSettings.LanguageVersion` and `ParseOptions`; `CSharpTrees.Parse` with options; `RunCatalog`
     groups before parsing; `CatalogRun.Execute` and `CreateForProject` take the settings; `ImplicitUsingsTree.For`
     parses with them.
3. **Preprocessor symbols (only if D2 says so).**
   - Red:
     - a `#if DEBUG` method is a declared member;
     - on `net10.0`, a `#if NET10_0_OR_GREATER` branch is active; on `netstandard2.0`, the `#else` branch is;
     - `$(DefineConstants);FOO` appends, and `FOO` alone replaces (drops `TRACE`);
     - `DisableImplicitFrameworkDefines` drops the framework symbols;
     - a multi-target project uses D1's framework;
     - files outside a csproj get no symbols.
   - Green: the symbol list in `ProjectSettings.ParseOptions`.
4. **Self-scan and docs.**
   - Run `./run .`: expect 0, as today.
   - Amend ADR 0011's "Build properties" bullet (SDK `OutputType` defaults, `<LangVersion>`, symbols with D2).
   - README "Compilations mirror the build" (`README.md:334`) names `LangVersion` (and `DefineConstants`).
   - Update the lines this plan makes stale in the drafts:
     - plan 23: "qlcheck parses every file as C# 14", and `escape-field-keyword`'s reason for judging files with
       errors;
     - plan 29: "Web app `Program.cs` has a compile error today", and its D9 follow-up, which is this plan;
     - plan 31: "'Library' is not known yet", and D5's alternative "a web app without `<OutputType>` looks like a
       library today".
   - Plans index row 33 (depends on 21, 00; ADR: amends 0011). Mark this plan done.
