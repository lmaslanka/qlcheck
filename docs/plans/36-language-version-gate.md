# Plan 36: advice the project's language version can compile

Status: Done 2026-12-09 (agreed 2026-12-09, drafted 2026-12-08) · Depends on: 33 (files are parsed with the project's `<LangVersion>`, and
`ProjectSettings.LanguageVersion` exists; its D3 records this plan); 24a (the target-framework gate, its D4, whose
shape this plan reuses and whose `ProjectFacts` it reads)

## Progress

- **Step 1, the project's C# version and `CSharpFeatures` (D3, D4, D7):** `TargetFramework.DefaultLanguageVersion`
  (moved from `ProjectSettings`, an unknown moniker 7.3), `ProjectSettings.ExplicitLanguageVersion` (null when unset;
  `ProjectSettingsTests` unchanged and green), `ProjectFacts.LanguageVersion` (explicit, else the lowest default, else
  C# 14), `CSharpFeature` (own file in `Queries/`) and `CSharpFeatures.Allow` for both contexts, the support type
  looked up in `compilation.Assembly` only; `TargetFrameworks.Net5`/`Net7`; `CompilationContext.Project`, passed by
  `CatalogRun`. Tests share `MatchFixtures.Properties(langVersion)` and `MatchFixtures.Project(tfms, langVersion)` (the
  self-scan's `magic-literal-shared` counted `"LangVersion"` twice). No row uses the gate yet. Self-scan 0.
- **Step 2, `switch-pattern` skips below C# 8 (D1):** `SwitchPatternCandidate.Apply` returns first unless
  `CSharpFeatures.SwitchExpression` is allowed; tests for `netstandard2.0`, `netstandard2.0;net8.0` and `net8.0` with
  `LangVersion` `7.3` (nothing), and `netstandard2.0` with `8.0`, `netcoreapp3.1` and no TFM (reported);
  `LanguageVersionRunTests` shows a temp `netstandard2.0` csproj gets none and a `net8.0` one does. Self-scan 0.
- **Step 3, null tests (D1, D5):** `redundant-type-test`'s detail is `!(x is null)` below C# 9, and for a declared
  `x is T t` below C# 8 "`!(x is null)` and use `x` for `t`"; `x is { } t` from C# 8, `x is null` for a negated test at
  any version. `redundant-empty-guard` keeps `E != null` below C# 9. The details are built where they were (they
  interpolate the tested expression), so no new consts. Json message (and README table) "Test for null instead, or drop
  the test." Self-scan 0.
- **Step 4, C# 8, 9 and 12 wording (D1, D5):** a full older-message const beside each gate, reported through
  `ReportCustom`: `no-thread-static-initializer` (`if (counter == null) counter = ...;` below C# 8),
  `null-forgiving-needs-nullable` (below C# 8 the turn-on sentence becomes "C# {version} has no nullable reference
  types, so the `!` does not compile here.", the version being the project's oldest, via `ToDisplayString`),
  `equatable-sealed` (a `GetType()` check below C# 9); `prefer-linq`'s detail drops `[.. source]` below C# 12. Each
  test asserts both texts, and that the older const is the json message with only its advice changed
  (`MatchFixtures.CatalogMessage`). Self-scan 0.
- **Step 5, `init` and `required` (D7):** `hashcode-immutable` and `readonly-collection-property` report an older-message
  const unless `CSharpFeatures.InitAccessor` is allowed (C# 9 and every target .NET 5+, or `IsExternalInit` declared
  in the compilation's source; tests on `net5.0`, `netstandard2.0` with `latest` with and without the polyfill in another
  file, `net48` with C# 8 and the polyfill). `NullablePattern` picks the older CS8618 sentence when its compiler ids
  hold CS8618 and `RequiredMembers` is denied; the other four nullable rows keep the json message (tested on
  `net6.0`). **Change from the design:** the sentence reads "The compiler text suggests `required`, ..." without
  "below", since the compiler text follows in parentheses on the same line. `required-value-input` composes its
  sentence from consts: "mark it `required`" only where `RequiredMembers` is allowed, `[JsonRequired]` only where every
  target is .NET 7+ (`TargetFrameworks.Net7`), each independently (a polyfilled `required` on `netstandard2.0` keeps
  `required` without `[JsonRequired]`); the json message when both hold. Self-scan 0.
- **Step 6, two API gates (D8, the alternative):** `TargetFrameworks.NetCore20` (.NET Core 2.0, .NET Standard 2.1) and
  `LookupGuards.CanCall(ctx, guard, name, arity)`, the symbol test both patterns had, now shared, with one
  `TargetFrameworks.Allow` call. `double-dictionary-lookup` falls back to the `TryGetValue ? ... : ...` advice and
  `redundant-contains-guard` reports nothing (the guard is needed without `TryAdd`) on `netstandard2.0`, `net48` and
  `netstandard2.0;net8.0`; today's advice on `netcoreapp2.0`, `netstandard2.1` and with no TFM. **Change from the
  design:** the gate applies only to methods of `Dictionary<TKey, TValue>` and `CollectionExtensions`, the .NET Core
  2.0 additions; a `TryAdd` of another type (`ConcurrentDictionary`, in every framework since .NET Framework 4, or a
  source type) is still offered on `net48`, so the gate does not hide a fix that compiles. Self-scan 0.
- **Step 7, self-scan and docs:** `./run .` 0 (qlcheck targets `net10.0`, C# 14). README "Compilations mirror the
  build" says advice fits every target; plan 33 D3 and plan 24a D4 point here; plans index row names the two API
  gates. Catalog count unchanged. Plan done.

## Goal

Some rows give advice whose syntax the project's C# version cannot compile. An agent that follows it breaks the
build. On a `netstandard2.0` library (C# 7.3 by default):

```csharp
switch (kind)                      // switch-pattern: "should be a pattern-matching switch expression" (C# 8)
{
    case 1: return "a";
    default: return "b";
}

if (order is Order) { ... }        // redundant-type-test: "write `order is not null`" (C# 9)
```

Plan 24a gave API advice a gate ("every target of the project has it", `TargetFrameworks.Allow`). This plan gives
syntax advice the same kind of gate: a row that suggests a C# feature first asks whether every target of the project
compiles with a C# version that has it. Where an older form of the same fix exists, the row says that instead. Where
the newer syntax is the whole fix, the row says nothing.

Acceptance:
- The 11 rows in the inventory below give advice that compiles at the project's oldest effective C# version. Red-first
  tests for each, at the versions on both sides of the feature.
- A file outside any csproj, or a project with no target framework read, gets today's advice (C# 14).
- Self-scan stays 0: qlcheck's three projects target `net10.0` (C# 14), so nothing changes for it.
- Catalog count unchanged: no Check is added or removed.

## Current state

Paths without a folder are under `src/Qlcheck/Languages/CSharp/Catalog/`.

### The gate plan 24a built

- `Queries/TargetFrameworks.cs:4-21`: `Allow(ctx, api)` is true when **every** TFM of the project has the API. An
  empty list (loose file, or no TFM read) counts as current. An unknown moniker has nothing. `ApiAvailability`
  (`Queries/ApiAvailability.cs:5-13`) holds the first .NET (Core) and .NET Standard versions.
- Five rows call it at the top of their pattern, not through row metadata: `use-unix-epoch` (`UnixEpochPattern.cs:43`),
  `timezone-id-direct` (`TimeZoneConverterPattern.cs:26`), `prefer-char-overload` (`CharOverloadPattern.cs:26`, which
  rewords rather than skips), `prefer-range` (`PreferRangePattern.cs:26`) and `prefer-string-create`
  (`StringCreatePattern.cs:30`).
- `ProjectFacts` (`ProjectFacts.cs:6-11`) carries the TFMs and every unconditioned build property, `LangVersion`
  included. `CatalogRun` builds it once per project (`CatalogRun.cs:26`) and passes it to each walk
  (`CatalogRun.cs:33`, `WalkContext.cs:51-54`). `CompilationContext` gets only `HasNullableAnnotatedTarget`
  (`CompilationContext.cs:15-22`, `CatalogRun.cs:41-42`), not `ProjectFacts`.
- `MatchFixtures.Context` (`tests/Qlcheck.Tests/Catalog/Match/MatchFixtures.cs:26-47`) takes `targetFrameworks` and
  `properties`, so pattern tests can already state a project's TFMs and `<LangVersion>`.

### The language version after plan 33

- `ProjectSettings.LanguageVersion` (`ProjectSettings.cs:109-111`) is the version files are **parsed** with:
  `<LangVersion>` (`:280-288`; `default`, `latest`, `latestMajor` and unparsable values give C# 14), else the default
  of `ParseFramework`, else C# 14. `ParseFramework` is the TFM with the **highest** default (`:139`, plan 33 D1). The
  defaults live in a private `DefaultLanguageVersion` (`:291-298`): 7.3 for `net4x`, `netstandard2.0`, `netcoreapp2.x`
  and unknown monikers; 8 for `netcoreapp3.x` and `netstandard2.1`; 9 + (X − 5) for `netX.0`.
- So `ctx.Tree.Options` is the wrong gate for a multi-targeting project with no `<LangVersion>`.
  `netstandard2.0;net8.0` parses as C# 12, but its `netstandard2.0` build compiles shared code as C# 7.3. Advice
  checked against C# 12 breaks that build.
- **No row reads the language version today.** Searching `Catalog/` for `LanguageVersion` and `ParseOptions` finds
  only `CommentedCodePattern.cs:18` (its own fixed `Latest`, for comment text) and `RedundantNullForgivingPattern.cs:52`
  (keeps a tree's options on a copy).
- **Rows that are already safe by construction:**
  - `escape-field-keyword` matches `FieldExpressionSyntax`, which exists only in a C# 14 parse
    (`FieldKeywordPattern.cs:8-11`, `:26`). Its fix, `@field`, compiles in every version.
  - `prefer-linked-list-ends` adds `!` to its replacement only where nullable warnings are on
    (`LinkedListEndsPattern.cs:33`), so only at C# 8 or later.
  - `no-delegate-begin-invoke` has its own framework premise check (`DelegateBeginInvokePattern.cs:19`). It does not
    use `TargetFrameworks.Allow`.
- **The catalog carries id and message only:** `RowDto(string Id, string Message)` (`CheckCatalog.cs:48`, `:34`).
  Row metadata that is not text lives in C#: the opt-in set (`CatalogCheck.cs:8-13`), the rows themselves
  (`*Engine.cs`). Full messages held in a pattern already exist (`CorsPattern.cs:27-29`).
- **The compiler's CS8618 text always offers `required`.** Roslyn 5.9's resources hold two forms: "Consider adding the
  'required' modifier or declaring the {0} as nullable" and a variant naming `field`. Neither depends on the language
  version. `NullablePattern` appends the compiler text to the row message (`NullablePattern.cs:37`), so
  `non-nullable-uninitialized` repeats `required` even where C# 8–10 cannot compile it.
- **`init` and `required` need compiler-support types, not just a version.** `init` needs
  `System.Runtime.CompilerServices.IsExternalInit` (.NET 5+). `required` needs `RequiredMemberAttribute` and
  `CompilerFeatureRequiredAttribute` (.NET 7+). Otherwise the project must declare them in source. Compilations bind
  against qlcheck's net10 references, so a symbol lookup always finds them (plan 24a: "an overload exists" is not a
  symbol test). A `netstandard2.0` project with `<LangVersion>latest</LangVersion>` passes a version-only gate, then
  fails on `init` with CS0518.

### Inventory: rows whose advice needs a C# version

The messages in `checks.json` (440 rows) and every detail, message and replacement string in the patterns were read
(every backticked string literal, every `ReportWith` and `ReportCustom`). "Row" is the engine line; "Advice" is where
the text is. **Gated** means the row is changed by this plan.

| Id | Suggests | Min C# | Row | Advice at | Gate |
|---|---|---|---|---|---|
| `switch-pattern` | switch expression | 8 | `SyntaxEngine.cs:169` | `checks.json:1564`; reported `SwitchPatternCandidate.cs:18` | skip |
| `redundant-type-test` | `x is not null`; `x is { } t` | 9; 8 | `SymbolEngine.cs:165` | `checks.json:1392`; detail `RedundantTypeTestPattern.cs:77-83` | reword |
| `redundant-empty-guard` | `if (E is not null) foreach ...` | 9 | `SymbolEngine.cs:158` | detail `RedundantEmptyGuardPattern.cs:40` | reword |
| `prefer-linq` | collection expression `[.. source]` | 12 | `SyntaxEngine.cs:143` | detail `PreferLinqPattern.cs:46` | reword |
| `no-thread-static-initializer` | `counter ??= ...` | 8 | `SyntaxEngine.cs:121` | `checks.json:1044`; reported `ThreadStaticPatterns.cs:40` | reword |
| `null-forgiving-needs-nullable` | turn nullable on (`<Nullable>`, `#nullable enable`) | 8 | `SymbolEngine.cs:133` | `checks.json:1144`; reported `NullForgivingNeedsNullablePattern.cs:28` | reword |
| `equatable-sealed` | "make it a record" | 9 | `SymbolEngine.cs:47` | `checks.json:304`; reported `EqualityPatterns.cs:151` | reword |
| `hashcode-immutable` | `init`-only members | 9 + `IsExternalInit` | `SymbolEngine.cs:59` | `checks.json:424`; reported `MutableHashCodePattern.cs:32` | reword |
| `readonly-collection-property` | make it `init` | 9 + `IsExternalInit` | `SymbolEngine.cs:155` | `checks.json:1328`; reported `ReadonlyCollectionPropertyPattern.cs:42` | reword |
| `non-nullable-uninitialized` | mark them `required` | 11 + `RequiredMemberAttribute` | `CompilationEngine.cs:28-32` | `checks.json:1128`; reported `NullablePattern.cs:37` | reword |
| `required-value-input` | mark it `required` | 11 + `RequiredMemberAttribute` | `CompilationEngine.cs:57-62` | `checks.json:1424`; reported `RequiredValueInputPattern.cs:30` | reword |

**11 rows gated.** Notes:
- `redundant-type-test` also offers `x is null` (C# 7) for a negated test. A test written as `is not T` already needs
  C# 9, and a file with errors gives nothing (`RedundantTypeTestPattern.cs:19-27`).
- `null-forgiving-needs-nullable` judges files with errors, and `x!` itself is an error below C# 8. So the row reports
  there, and "turn nullable on" cannot be done.
- `non-nullable-uninitialized` and the other nullable rows report only at C# 8 or later. `required` is still wrong for
  `netcoreapp3.1`, `net5.0` and `net6.0` (C# 8–10).

**At or below the C# 7.3 floor, not gated (D6).** Every SDK default is at least 7.3. These matter only for an explicit
`<LangVersion>` of 7.2 or lower:

| Id | Suggests | Min C# | Advice at |
|---|---|---|---|
| `prefer-nameof` | `nameof(...)` (replacement) | 6 | `PreferNameofPattern.cs:19` |
| `argument-exception-name` | `nameof(...)` | 6 | `checks.json:28` |
| `no-explicit-caller-info` | `nameof(Member)` | 6 | `checks.json:792` |
| `string-concat` | interpolated string (replacement) | 6 | `checks.json:1532`; `StringConcatPattern.cs:221` |
| `vague-lookup-exception` | `$"Order {orderId} not found"` | 6 | `checks.json:1720` |
| `auto-property` | auto-property with the field's initializer | 6 | `checks.json:60` |
| `no-duplicate-cast` | declaration pattern `x is T t` | 7 | `checks.json:740` |
| `double-dictionary-lookup` | `TryGetValue(k, out var value)` | 7 | `DoubleDictionaryLookupPattern.cs:129` |
| `validate-before-yield` | local function iterator | 7 | `checks.json:1728` |
| `digit-separator` | `1_000_000` | 7.0 | `checks.json:228` |

**Features no row suggests:** `default` literal, ranges and indices, `using` declarations, target-typed `new()`,
file-scoped namespaces, raw strings, primary constructors and the `field` keyword. `prefer-range` suggests
`AsSpan(...)`, an API (gated by 24a), not range syntax.

### Inventory: rows whose advice needs a framework API (24a's gate)

| Id | API | First available | Gated? |
|---|---|---|---|
| `use-unix-epoch` | `DateTime.UnixEpoch` | .NET Core 2.1, .NET Standard 2.1 | yes, `UnixEpochPattern.cs:43` |
| `prefer-char-overload` | `char` overloads of `string` | .NET Core 2.1, .NET Standard 2.1 | yes (rewords), `CharOverloadPattern.cs:26` |
| `prefer-range` | `ReadOnlySpan<char>` overloads | .NET Core 3.0 | yes, `PreferRangePattern.cs:26` |
| `prefer-string-create` | `string.Create(provider, ...)` | .NET 6 | yes, `StringCreatePattern.cs:30` |
| `timezone-id-direct` | IANA ids in `TimeZoneInfo` | .NET 6 | yes, `TimeZoneConverterPattern.cs:26` |
| `no-delegate-begin-invoke` | (premise: throws on .NET Core) | n/a | own check, `DelegateBeginInvokePattern.cs:19` |
| `datetime-kind` | `DateOnly`, `TimeOnly` | .NET 6 | no; the message says "need .NET 6+" (`checks.json:212`) |
| `testable-clock` | `TimeProvider` | .NET 8 or a package | no; the message says so (`checks.json:1588`) |
| `double-dictionary-lookup` | `GetValueOrDefault(key, fallback)` | .NET Core 2.0, .NET Standard 2.1 | **no**: chosen by a symbol lookup against net10 references (`DoubleDictionaryLookupPattern.cs:142-146`), which always succeeds |
| `redundant-contains-guard` | `TryAdd` (replacement) | .NET Core 2.0, .NET Standard 2.1 | **no**: same symbol lookup (`RedundantContainsGuardPattern.cs:89-97`) |
| `prefer-linq` | `ToHashSet()` | .NET Framework 4.7.2, .NET Core 2.0, .NET Standard 2.1 | no (one of the options, `PreferLinqPattern.cs:46`) |
| `no-weak-hash` | `SHA256.HashData` | .NET 5 | no ("for example", `checks.json:1100`) |
| `password-salt`, `unpredictable-iv` | `RandomNumberGenerator.GetBytes(16)` | .NET 6 | no (`checks.json:1224`, `:1640`; `unpredictable-iv` also offers `GenerateIV()`) |
| `no-plaintext-password` | `Rfc2898DeriveBytes.Pbkdf2` | .NET 6 | no (`checks.json:948`; also offers `PasswordHasher<TUser>`) |
| `secure-cipher-mode`, `robust-cipher` | `AesGcm` | .NET Core 3.0, .NET Standard 2.1 | no (both also offer CBC or `Aes.Create()`) |
| `strong-crypto-key` | `RSA.Create(3072)` | not .NET Standard 2.0 (to confirm) | no (`checks.json:1544`) |
| `no-weak-tls` | `SslProtocols.Tls13` | .NET Core 3.0, .NET Framework 4.8 | no (`checks.json:1112`) |
| `no-xxe` | `XmlResolver.ThrowingResolver` | .NET 7 | no; also offers "leave it unset" (`checks.json:1124`) |
| `no-unsafe` | `Span<T>`, `Memory<T>`, `MemoryMarshal` | .NET Core 2.1, .NET Standard 2.1, or `System.Memory` | no (`checks.json:1080`) |
| `required-value-input` | `[JsonRequired]` | .NET 7 | no; **rewritten in this plan** with `required` (design 3) |

Package versions, which neither gate can see: `dynamic-sql` (`FromSql`/`ExecuteSql`, EF Core 7; `SqlQuery`, EF Core
7/8), `single-key-attribute` (`[PrimaryKey]`, EF Core 7), `options-validate-on-start` (`ValidateOnStart`,
Microsoft.Extensions.Options 6), `no-expected-exception` (`Assert.ThrowsExactly`, MSTest 3.8, to confirm).

## Design

### 1. The project's C# version (D3, D4)

- **`ProjectFacts.LanguageVersion`**, computed from what `ProjectFacts` already holds, so `MatchFixtures` needs no
  change:
  1. An unconditioned `<LangVersion>` in `Properties` goes through the same parse as `ProjectSettings`
     (`LanguageVersionFacts.TryParse`, `MapSpecifiedToEffectiveVersion`; unparsable gives C# 14). It applies to every
     target.
  2. Otherwise, the **lowest** default over `TargetFrameworks` (D3). Every inner build compiles the shared code.
  3. Otherwise (loose file, or no TFM read), C# 14, as the parse does (D4).
- The defaults move out of `ProjectSettings` (`:291-298`) so both read one table. `DefaultLanguageVersion` becomes an
  `internal static` on `TargetFramework`, next to `Parse` (`TargetFramework.cs:25`). The `<LangVersion>` parse
  (`ProjectSettings.cs:280-288`) is shared as `ProjectSettings.ExplicitLanguageVersion(string?)`. `ProjectSettings`
  keeps using both for its parse version (highest), so `ProjectSettingsTests` stays green unchanged.
- `#if` regions are not judged apart, as in 24a D4.

### 2. The gate: `Queries/CSharpFeatures.cs` (D2, D7)

A sibling of `Queries/TargetFrameworks.cs`. It is named for C# and not "language", because a *Language* in
`CONTEXT.md` is a kind of file.

```csharp
// A C# feature a row may suggest: the version that has it and, for features the compiler lowers onto a
// framework type, the first framework with that type (or the project declares it in source).
internal sealed record CSharpFeature(LanguageVersion Version, ApiAvailability? Support = null, string? SupportType = null);

internal static class CSharpFeatures
{
    public static CSharpFeature SwitchExpression { get; }        // 8
    public static CSharpFeature RecursivePattern { get; }        // 8: `is { } t`
    public static CSharpFeature NullCoalescingAssignment { get; } // 8: `??=`
    public static CSharpFeature NullableReferenceTypes { get; }   // 8
    public static CSharpFeature NotPattern { get; }               // 9
    public static CSharpFeature Records { get; }                  // 9
    public static CSharpFeature InitAccessor { get; }             // 9 + IsExternalInit (TargetFrameworks.Net5)
    public static CSharpFeature RequiredMembers { get; }          // 11 + RequiredMemberAttribute (TargetFrameworks.Net7)
    public static CSharpFeature CollectionExpression { get; }     // 12

    public static bool Allow(WalkContext ctx, CSharpFeature feature);
    public static bool Allow(CompilationContext ctx, CSharpFeature feature);
}
```

- `Allow` is true when `ctx.Project.LanguageVersion >= feature.Version`. If the feature has a support type, it also
  needs every target to have it (`TargetFrameworks.Allow(project.TargetFrameworks, feature.Support)`), or the
  compilation's own source to declare it: `compilation.Assembly.GetTypeByMetadataName(SupportType)`, which searches
  the source assembly, not the net10 references.
- `TargetFrameworks` gains `Net5` and `Net7` (`ApiAvailability`, no .NET Standard).
- `CompilationContext` gains `ProjectFacts Project` (default `ProjectFacts.None`). `CatalogRun` passes the `project` it
  already builds (`CatalogRun.cs:26`, `:42`).
- Each row asks at its report site, as 24a's rows do (D2). No row metadata, no engine change.

### 3. What each row says below the version (D1, D5)

The json message stays the newest wording. Below the version, the pattern reports an older message or detail, held as
a const beside the gate (D5), through `ReportCustom`. The wording below follows `checks.json`'s style.

| Id | Below | Reports |
|---|---|---|
| `switch-pattern` | C# 8 | nothing |
| `redundant-type-test` | C# 9 | detail `Here it is a null check: write \`!(x is null)\`.`; declared form below C# 8: `write \`!(x is null)\` and use \`x\` for \`t\`.` Json message drops its parenthesis "(`is not null`)", since the detail always names the exact test (D5) |
| `redundant-empty-guard` | C# 9 | detail `Keep only the null check: \`if (E != null) foreach ...\`.` |
| `prefer-linq` | C# 12 | detail lists `ToList()` and `ToHashSet()` only |
| `no-thread-static-initializer` | C# 8 | message with `(\`if (counter == null) counter = ...;\`)` in place of `(\`counter ??= ...\`)` |
| `null-forgiving-needs-nullable` | C# 8 | message without the "turn nullable on" sentence; adds "C# {version} has no nullable reference types, so the `!` does not compile here." |
| `equatable-sealed` | records | message ends "If it is meant to be subclassed, make `Equals` return false when `GetType()` differs." in place of "make it a record" |
| `hashcode-immutable` | `init` | "Make the members it reads `readonly`, or hash only members that never change." |
| `readonly-collection-property` | `init` | "... or make it `private set`." |
| `non-nullable-uninitialized` | `required` | "... initialize them or make them nullable. The compiler text below suggests `required`, which this project cannot use (C# 11 and .NET 7)." |
| `required-value-input` | `required` | message without "mark it `required`". `[JsonRequired]` is dropped too below .NET 7 (`TargetFrameworks.Net7`), because it is the same sentence |

`NullablePattern` already treats CS8618 on its own (`NullablePattern.cs:14`, `:28`). The message choice goes there,
so the four other nullable rows are untouched.

### Messages

One json message changes for every project: `redundant-type-test` (above). The rest change only below the version.

## Decisions

Agreed 2026-12-09 (user): every open decision below with its recommendation, except D8, where the user chose the alternative (step 6 gates the two APIs here).

- **D1. Skip the Finding or reword the advice (changes what a Check reports).** Recommended: reword wherever the defect
  stands without the newer syntax (10 rows: a redundant test, an unsealed type, a mutable hash input are defects in
  C# 7.3 too); skip only `switch-pattern`, whose whole advice is the syntax. 24a's `prefer-char-overload` already
  rewords rather than skips (`CharOverloadPattern.cs:26`). Alternative: skip all 11 below their version. Simpler, but
  it hides real defects from C# 7.3 to 10 projects.
- **D2. Where the gate lives.** Recommended: a query, `CSharpFeatures.Allow(ctx, feature)`, called in each pattern,
  the sibling of `TargetFrameworks.Allow`. Ten of the 11 rows reword, which only the pattern can do, and 24a's rows
  call their gate the same way. Alternative: `MinLanguageVersion` on `WalkRow` and `CompilationRow`, checked in the
  engines. It serves only skips (one row) and splits the gate in two places.
- **D3. Which version a row gates on (changes what a Check reports).** Recommended: the oldest any target compiles
  with. That is `<LangVersion>` when set, else the lowest default over the TFMs. It matches 24a D4 ("every target must
  have the API"), and `netstandard2.0;net8.0`, the common library shape, compiles shared code as C# 7.3.
  Alternative: the tree's parse version (`ctx.Tree.Options`, the highest, plan 33 D1). It is one line, but it gives C#
  12 advice to that library.
- **D4. Unknown version (no csproj, or no TFM read).** Recommended: current (C# 14). That is how such files are parsed
  (plan 33) and how 24a treats a loose file. Alternative: assume the 7.3 floor and reword everywhere. That makes
  loose files and single-file scans noisier, for projects qlcheck cannot see.
- **D5. Whether `checks.json` carries the version or the older wording.** Recommended: no. The json keeps id and the
  newest message (`CheckCatalog.cs:48`), and the older wording is a const in the pattern beside its gate
  (`CorsPattern.cs:27-29` precedent). One exception: `redundant-type-test`'s json drops "(`is not null`)", because its
  detail already names the test to write (changes what a Check reports). Alternative: an optional
  `"before": { "languageVersion": "9", "message": "..." }` per row, read by `CheckCatalog`, with `ctx.Message(id)`
  picking by `ProjectFacts`. That keeps all text in one file, but it changes the catalog schema and both contexts'
  `Message`, for 7 rows.
- **D6. Features at or below C# 7.3.** Recommended: not gated. No SDK default is below 7.3, and only an explicit
  `<LangVersion>` of 7.2 or lower reaches the 10 rows listed. Recorded here. Alternative: gate them too. That is ten
  more consts and tests for projects that pin C# 6.
- **D7. `init` and `required` need framework types (changes what a Check reports).** Recommended: the feature needs
  the version and also either every target having the type (.NET 5 for `IsExternalInit`, .NET 7 for
  `RequiredMemberAttribute`), or a source declaration in the compilation. A polyfill from a source generator
  (PolySharp) is not run (ADR 0015), so such a project gets the older wording, which still compiles. Alternative: the
  version alone, which gives `init` advice to a `netstandard2.0` project with `<LangVersion>latest</LangVersion>`,
  where it fails with CS0518.
- **D8. The framework-API advice this inventory found ungated.** **Chosen (user, 2026-12-09): the alternative**, a step here for `double-dictionary-lookup` and `redundant-contains-guard` (step 6); the other ungated messages stay a follow-up. Was recommended: a follow-up plan, a 24a gate round 2,
  except `[JsonRequired]`, which is in a sentence this plan rewrites anyway. Most crypto messages already offer an
  older alternative. The two real bugs are `double-dictionary-lookup`'s `GetValueOrDefault` and
  `redundant-contains-guard`'s `TryAdd` replacement: each is picked by a symbol test that is always true against net10
  references. Alternative: add a step here for those two (`TargetFrameworks.NetCore20` plus a call each). That is
  small, but it is API scope in a syntax plan. The follow-up is [plan 40](40-framework-gate-2.md): the other ungated
  messages, and the index of framework APIs that replaced `TargetFrameworks.NetCore20` and its sibling constants.

## Implementation steps (one commit each, test-first)

1. **The project's C# version and `CSharpFeatures`.**
   - Red (`ProjectFactsTests`, new): `LanguageVersion` is 7.3 for `netstandard2.0`, `net48` and an unknown moniker;
     8 for `netstandard2.1`; 12 for `net8.0`; 7.3 for `netstandard2.0;net8.0` (D3); 12 for `netstandard2.0` with
     `LangVersion` `12`; 14 for `latest`, `default` and `bogus`; `Preview` for `preview`; 14 with no TFM (D4).
   - Red (`CSharpFeaturesTests`, new, beside `TargetFrameworksTests`): `NotPattern` denied at 8, allowed at 9;
     `InitAccessor` denied on `netstandard2.0` with `LangVersion` `latest`, allowed there when the source declares
     `IsExternalInit`, allowed on `net5.0`; `RequiredMembers` denied on `net6.0` with `LangVersion` `11`, allowed on
     `net7.0`; everything allowed for `ProjectFacts.None`.
   - Green: `TargetFramework.DefaultLanguageVersion`, `ProjectSettings.ExplicitLanguageVersion` (the
     `ProjectSettingsTests` language rows stay green), `ProjectFacts.LanguageVersion`, `CSharpFeature`,
     `Queries/CSharpFeatures.cs`, `TargetFrameworks.Net5`/`Net7`, `CompilationContext.Project` passed by `CatalogRun`.
     No row uses it yet. Self-scan 0.
2. **`switch-pattern` skips below C# 8.**
   - Red (`SwitchPatternCandidateTests`): the candidate switch gives nothing for `netstandard2.0` and for
     `netstandard2.0;net8.0`, and is reported for `netstandard2.0` with `LangVersion` `8.0`, for `netcoreapp3.1` and
     with no TFM.
   - Red, end to end (`LanguageVersionRunTests`): a temp `netstandard2.0` csproj's switch gets no `switch-pattern`,
     and the same file in a `net8.0` csproj does, so the facts reach the row.
   - Green: the gate in `SwitchPatternCandidate.Apply`. Self-scan 0.
3. **Null tests: `redundant-type-test` and `redundant-empty-guard`.**
   - Red (`RedundantTypeTestPatternTests`): `o is Order` on C# 8 gets `!(o is null)`, and on 9 gets `o is not null`;
     `o is Order x` on 7.3 gets `!(o is null)` with `x`, on 8 `o is { } x`; the json message has no "(`is not null`)".
   - Red (`RedundantEmptyGuardPatternTests`): `items != null && items.Count > 0` on 7.3 gets `if (items != null)`,
     and on 9 `is not null`.
   - Green: the detail switches in both patterns; the json message. Self-scan 0.
4. **C# 8, 9 and 12 wording: `no-thread-static-initializer`, `null-forgiving-needs-nullable`, `equatable-sealed`,
   `prefer-linq`.**
   - Red (`ThreadStaticPatternTests`, `NullForgivingNeedsNullablePatternTests`, `EquatableSealedTests`,
     `PreferLinqPatternTests`): each row's older text below its version and today's text at it (7.3/8, 7.3/8, 8/9,
     11/12).
   - Green: an older-message const and the gate in each pattern. Self-scan 0.
5. **`init` and `required`: `hashcode-immutable`, `readonly-collection-property`, `non-nullable-uninitialized`,
   `required-value-input`.**
   - Red (`MutableHashCodePatternTests`, `ReadonlyCollectionPropertyPatternTests`): the `init` wording on `net5.0`,
     and the older wording on `netstandard2.0` with `LangVersion` `latest`, unless the source declares
     `IsExternalInit` (D7).
   - Red (`NullablePatternTests`, temp projects as `NullablePatternTests` already builds them): CS8618 on `net6.0`
     gets the older sentence, and on `net8.0` today's. The other four nullable rows are unchanged.
   - Red (`RequiredValueInputPatternTests`): on `net6.0` neither `required` nor `[JsonRequired]` is named; on
     `net8.0` both are.
   - Green: the gates and consts; `NullablePattern` picks the CS8618 message. Self-scan 0.
6. **Framework gate for two replacements (D8, the alternative): `double-dictionary-lookup`'s `GetValueOrDefault` and
   `redundant-contains-guard`'s `TryAdd`.**
   - Red (`DoubleDictionaryLookupPatternTests`, `RedundantContainsGuardPatternTests`): on `netstandard2.0` and `net48`
     (and `netstandard2.0;net8.0`) the advice names `TryGetValue`, not `GetValueOrDefault`, and `redundant-contains-guard`
     does not offer `TryAdd`; on `netcoreapp2.0`+ and with no TFM, today's advice.
   - Green: `TargetFrameworks.NetCore20` (an `ApiAvailability` like 24a's) and one `TargetFrameworks.Allow` call in
     each pattern, beside the symbol test that always passes against net10 references. Self-scan 0.
7. **Self-scan and docs.**
   - Run `./run .`: expect 0, as today (C# 14, `net10.0`).
   - README "Compilations mirror the build" (`README.md:347-350`): one sentence saying advice fits every target. A row
     that suggests an API or a C# feature first checks the project's frameworks and language version.
   - Plan 33 D3 and plan 24a D4: point to this plan as the language-version sibling.
   - The plans index row (36; depends on 33, 24a; ADR none) is added by the orchestrator. Mark this plan done.

## Risks

- **Rewording is wider than needed in some projects.** A polyfill from a generator or a package's source files, a
  `<LangVersion>` in `Directory.Build.targets` or under a condition, or one target dropped from a multi-target list
  in Release: each makes the gate see an older project than the build does. The older advice still compiles, so this
  fails safe.
- **Multi-target projects get the oldest target's advice** (D3), even in files under `#if NET8_0_OR_GREATER`.
  Accepted, as 24a D4.
- **The CS8618 compiler text still says `required`.** The row's own sentence says the project cannot use it, but an
  agent reading only the compiler text may still try it.
- **Hand-written older wording drifts from the json message** when one is edited without the other. The tests in
  steps 3–5 assert both texts.

## Effort

About 1.5 days: step 1 half a day, steps 2–5 an hour or two each, docs an hour.
