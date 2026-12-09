# Plan 24a: the clock and regex

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 23 (previous in the revival chain); 03 (the taint engine
`regex-timeout` adds a sink condition to); 11 (SDK generators: `[GeneratedRegex]` members bind, which `valid-regex` and
`regex-timeout` read)

## Progress

- **Step 1, target frameworks on `WalkContext`:** `TargetFramework.Parse` (`Languages/CSharp/TargetFramework.cs`,
  family and version, platform suffix dropped) is now the one TFM reader: `ProjectSettings.IsAnnotated`,
  `DefaultLanguageVersion` and `FrameworkSymbols.For` use it (their tests unchanged and green). `Queries/
  TargetFrameworks.Allow` (D4) with `NetCore21`, `NetCore30`, `Net6` (`ApiAvailability`); `CatalogRun` passes
  `settings.TargetFrameworks` through `CatalogWalker.Walk` to `WalkContext.TargetFrameworks` (empty for a loose
  file); `MatchFixtures.Context` takes them. Self-scan 0.
- **Step 2, `use-unix-epoch`:** `UnixEpochPattern` (Symbol) reads the `IObjectCreationOperation` of `DateTime` and
  `DateTimeOffset` (target-typed too): every argument, by parameter name, holds its part of the epoch (`kind` `Utc` or
  `Unspecified`, D19; `offset` `TimeSpan.Zero`). Replacement `DateTime.UnixEpoch`/`DateTimeOffset.UnixEpoch`; gated on
  `TargetFrameworks.NetCore21`. `LanguageVersionRunTests` shows a csproj's `net48` reaching the row end to end.
  Self-scan 0.
- **Step 3, `timezone-id-direct`:** `TimeZoneConverterPattern` (Symbol) reports calls of the six `TZConvert`
  members with a BCL equivalent, by symbol, gated on `TargetFrameworks.Net6` and skipped when the project sets
  `InvariantGlobalization` (D17). Addition to step 1: `WalkContext` now carries `ProjectFacts` (target frameworks and
  build properties, `IsTrue`), built by `CatalogRun` from `ProjectSettings`; `ctx.TargetFrameworks` forwards to it.
  Self-scan 0.
- **Step 4, `Clock` and `datetime-utc`:** `Queries/Clock.cs`: `Read` (the five clock properties by symbol, as
  `ClockRead`) and `Traced` (a read, or a local declared from one and not written before the use,
  `LocalFacts.WrittenBetween`). `DateTimeUtcPattern` (Symbol) reports a `DateTime.Now` access whose value (directly or
  through such a local) is assigned to a field or property, initializes one, goes to a constructor, or meets a
  non-clock `DateTime` in a comparison or `-`. The `testable-clock` silence (D3) comes with step 6. Self-scan 0.
- **Step 5, `no-datetime-now-timing`:** `NowTimingPattern` (Symbol) reports `-` and one-argument `.Subtract` whose
  left side reads `Now`/`UtcNow` (either type) and whose right side is a local `Clock.Traced` to such a read (D6;
  fields, parameters, rewritten locals and `Today` not). Self-scan 0.
- **Step 6, opt-in selection and `testable-clock`:** D2: `DisableFiles.Load` takes the opt-in ids
  (`CheckDiscovery.OptIn`) as disabled at the root, and `CheckDiscovery.WithOptedIn` selects an opt-in Check named by
  any `!id` line (not with `--check`). D3: `RunInputs` carries the `DisableFiles`; `CatalogRun` gives each file's walk
  only the rows not disabled there (`DisableFiles.DisabledAt`), and `WalkContext.IsSelected` reads that per-file set.
  Refinement of the plan's design, same intent: `datetime-utc` and `no-datetime-now-timing` go silent only where
  `testable-clock` runs, so a folder outside the `!testable-clock` tree keeps their Findings (`OptInRunTests`).
  `CatalogRun.Execute` takes `RunInputs` in place of `ArchitectureFiles` (parameter count). `TestableClockPattern`
  (Symbol) reports every `Clock.Read` outside test files, top-level statements, static `Main`, `Program`/`Startup`,
  `TimeProvider` subclasses and whole-body clock members (D7); the detail is the `GetUtcNow()` or `GetTimestamp()`
  fix from `DateTimeUtcPattern.IsRecorded` / `NowTimingPattern.Timings`. `Clock.Outermost` shared. Catalog +1,
  enabled +0. Self-scan 0; `--check testable-clock` finds 1 (`Run/Suppressions.cs:36`).
- **Step 7, `RegexCalls` and `valid-regex`:** `Queries/RegexCalls.cs`: `Calls` (invocations, object creations and
  attributes through `IAttributeOperation`, with target and arguments) and `Constants` (a constant string bound to a
  `[StringSyntax("Regex")]` parameter, with the options from the parameter the attribute names; a non-constant options
  argument drops it), as `RegexPattern`. `ValidRegexPattern` (Symbol) parses each with `Compiled` dropped and reports
  `ArgumentException`/`NotSupportedException` text as the detail; `[GeneratedRegex]` skipped. `MatchFixtures.ColumnOfLast`
  shared by tests. Self-scan 0.
- **Step 8, `regex-timeout`:** Taint row over the `input` parameter of `Regex`'s matching methods,
  `.Without("matchTimeout").Unbounded()`. `Sink.Unbounded`/`BoundMatches` call `RegexCalls.IsUnbounded`, which reads
  the call again from the body's model (graph operations carry none and spill receivers into captures): a static call
  with constant options without `NonBacktracking`, or a receiver traced through unwritten locals and read-only fields
  to such a `new Regex(...)` or to a `[GeneratedRegex]` member without a timeout. `TaintFlow.Check` takes the call in
  place of its receiver. 11 probes (4 reported, 7 not). D13 triage (shallow clones, 2026-12-08): entry points only,
  0 Findings on Jellyfin and 0 on bitwarden/server; with public parameters counted, 8 and 6, all public string
  helpers and validators taking their text on purpose (`StripHtml`, `RemoveDiacritics`, email and domain
  validators), which confirms D13. Self-scan 0.
- **Step 9, self-scan and docs:** self-scan 0; `--check testable-clock` finds 1 (`Run/Suppressions.cs:36`, as
  expected). README 371 checks (Symbol 135, Taint 28, opt-in 2 with `testable-clock` beside `coverage`) and the `!id`
  opt-in under "Disabling checks"; ADR 0010 and `CONTEXT.md` ("Opt-in check") per D2; the seven headings in
  `01-placeholders/expressions.md` marked; plans index row. Plan done.

## Goal

Revive the 7 Checks about the clock and regular expressions that the revival review kept from
`01-placeholders/expressions.md` (rows #18-33; plan 24b revives the other 9). Each catches code that compiles but does
something other than what it says: local time stored as an instant, elapsed time read from the wall clock, a regex that
throws when it is built, a regex run on untrusted input with no timeout. Two are simpler forms of the same code
(`UnixEpoch`, the BCL's own time zone conversion), and `testable-clock` (opt-in) asks for an injected `TimeProvider`.
The plan also brings the target-framework gate every API-suggesting row of both halves asks, and the way an opt-in
Check is turned on.

```csharp
order.CreatedAt = DateTime.Now;                        // datetime-utc: local time stored as an instant
var elapsed = DateTime.Now - started;                  // no-datetime-now-timing: use a Stopwatch
var r = new Regex("[a-z");                             // valid-regex: throws RegexParseException at runtime
var ok = Regex.IsMatch(Request.Query["q"], Pattern);  // regex-timeout: untrusted input, no matchTimeout
```

Acceptance:
- Red-first tests for every reported and skipped shape below; compiling bad and good fixtures for all 7 rows
  (stubs for `TimeZoneConverter` and the ASP.NET request where needed).
- Counts +7: Taint +1 (`regex-timeout`), Symbol +6. Catalog +7, enabled +6: `testable-clock` is opt-in (D6 of plan
  01), turned on per D2.
- Self-scan recorded: expected 0 for the default rows (checked by search, see Current state); `--check testable-clock`
  on qlcheck expected 1 (`Run/Suppressions.cs:36`, `DateTime.UtcNow`), recorded, not fixed.

## Current state

All 7 ids are free (not in `checks.json`, the engines or the tests). No Drop or Defer rows in this theme;
`prefer-datetimeoffset` stays out (plan 01 D6). Checked 2026-12-08:

- **Opt-in.** `CatalogCheck.OptInIds` holds only `coverage` (`Catalog/CatalogCheck.cs:7-11`, read at `:25`). Default
  selection is `EnabledByDefault || enableIds` (`Run/CheckDiscovery.cs:40`), and only `--coverage` fills `enableIds`
  (`Cli/Cli.cs:101-103`). `--check <id>` runs only the named Checks (`CheckDiscovery.cs:64`). `!id` in
  `.qlcheck_disable` re-enables a *disabled* Check (`Scan/DisableFiles.cs:4`) but cannot select an opt-in one, since
  selection comes first (`QlcheckApp.cs:23`, `:85-95`). Today an opt-in Symbol row runs only through `--check`.
- **Selected set.** `messages` holds only the selected Checks (`CatalogRun.cs:21-22`); `WalkContext` keeps it private
  (`WalkContext.cs:11`). No row asks whether another is selected.
- **Target framework.** Compilations bind against qlcheck's own reference pack (`SharedFrameworks.cs:47-51`;
  `ProjectSettings.cs:76`, "qlcheck's net10 references"), so an overload found by symbol may not exist on the project's
  target. `ProjectSettings.TargetFrameworks` (`:14`) has the TFMs and `IsAnnotated` (`:186`) parses them; `WalkContext`
  has no project settings.
- **Generator errors.** `CSharpCompilations.RunGenerators` discards generator diagnostics (`CSharpCompilations.cs:87`,
  `out _`). With SDK 11.0.100, `[GeneratedRegex("[a-z")]` fails `dotnet build` with `error SYSLIB1042: The specified
  regex is invalid` at the attribute (and CS8795); qlcheck reports nothing there. The error reaches the user through
  every build, not through qlcheck.
- **Regex metadata** (reflection on net10): every `pattern` parameter of `Regex` (constructors and the static calls),
  `RegularExpressionAttribute` and `GeneratedRegexAttribute` carries `[StringSyntax(StringSyntaxAttribute.Regex)]`,
  most naming `options`. Parsing throws `RegexParseException` (an `ArgumentException`), `NotSupportedException`
  (`NonBacktracking` with a backreference) or `ArgumentOutOfRangeException` (`ECMAScript | Singleline`).
- **Taint.** `regex-dos` sinks the `pattern` of the constructor and static calls, `.Without("matchTimeout")`, public
  parameters counted (`TaintEngine.cs:192-203`; plan 03 D1). Sink conditions are `Shell`/`NotShell`, `On`, `OfType`,
  `Without`, `Unresolved` (`Dataflow/Sink.cs`), checked per argument in `TaintFlow.Check` (`TaintFlow.cs:550`) after a
  per-call fact (`StartsShell`, `:482`); the receiver arrives as `instance`. None reads another argument's constant or
  where a receiver was built. Probes: `Dataflow/taint-probes.json:357-373`.

| Check | Reuses | Overlaps with live rows |
|---|---|---|
| `datetime-utc` | `LocalFacts.WrittenBetween` (`Queries/LocalFacts.cs:51`) | `datetime-kind` (`Patterns.cs:361`) reports `new DateTime(...)` without a kind, never `DateTime.Now` |
| `no-datetime-now-timing` | the clock query of step 4 | none; `QlcheckApp.cs:55` already uses `Stopwatch` |
| `regex-timeout` | `regex-dos`'s sink list and sources; `Regex.Escape` clears all taint (`TaintModel.cs:272`), so escaped input is not reported | `regex-dos` on the same call when both arguments are tainted (D14) |
| `testable-clock` | `CatchHidesFailurePattern.IsEntryPoint`'s `Main`/top-level test (`:95-111`) | `datetime-utc`, `no-datetime-now-timing` (D3) |
| `timezone-id-direct` | `ProjectSettings.Properties` (`InvariantGlobalization`) | none |
| `use-unix-epoch` | none | `datetime-kind` on `new DateTime(1970, 1, 1)` without a kind; both lead to `UnixEpoch` |
| `valid-regex` | `[StringSyntax]` metadata | `format-string-valid` is the same idea for composite formats |

Theme-file claims now wrong: `timezone-id-direct` is a Symbol row, `regex-timeout` a Taint row (review). `valid-regex`
no longer covers `[GeneratedRegex]`. "An overload exists" is not a symbol test under qlcheck's reference pack (D4).

Self-scan search: no `DateTime.Now` in `src/` or `tests/`. The two `Regex`es built without a timeout
(`IgnorePatterns.cs:137`, `LogPatterns.cs:28`) match paths and code text, which are not sources.

## Design

Shared: every row skips generated files (`GeneratedFiles.IsGenerated`, D18) and includes test files except
`testable-clock`. Types are resolved by symbol (`Symbols.Is`/`QualifiedName`), never by name. A row that suggests an API
first asks `TargetFrameworks.Allow(ctx, api)` (D4): every TFM of the project has it; a loose file (no csproj, no TFM)
is taken as current, like `HasNullableAnnotatedTarget`. Here that is `use-unix-epoch` and `timezone-id-direct`; plan
24b's `prefer-char-overload`, `prefer-range` and `prefer-string-create` ask the same gate.

### Clock reads (`Queries/Clock.cs`)

`Clock.Read(model, expression)`: a property read of `DateTime.Now`, `DateTime.UtcNow`, `DateTime.Today`,
`DateTimeOffset.Now` or `DateTimeOffset.UtcNow`, returning which one. Shared by the three clock rows.

### 1. `datetime-utc`

A `DateTime.Now` read that records an instant (D5): assigned to a field or property (assignment, `??=`, object or
`with` initializer, field/property initializer), passed to a constructor, or an operand of a comparison or a `-` with
another `DateTime` that is not itself a clock read. Directly, or through a local initialised from `DateTime.Now` and
not written again (the `var now = DateTime.Now;` idiom). Not reported: formatting, interpolation, component reads
(`.Hour`, `.Date`), method arguments (logging, display), `DateTime.Today`, `UtcNow`, `DateTimeOffset.Now` (it keeps the
offset, so the instant is right). A subtraction of two clock reads is `no-datetime-now-timing`'s. Skipped when
`testable-clock` is selected (D3). Finding on the `DateTime.Now` access; no replacement (the value changes).

### 2. `no-datetime-now-timing`

A `-` (or `.Subtract(...)`) whose left operand is a clock read (`Now`/`UtcNow` of either type) and whose right operand
is a local initialised from a clock read in the same body and not written again (D6). Finding on the subtraction.
Skipped when `testable-clock` is selected (D3).

### 3. `regex-timeout` (Taint)

A new row beside `regex-dos`: `Sink.Call(Regex, "IsMatch|Match|Matches|Replace|Split|Count|EnumerateMatches|
EnumerateSplits", "input").Without("matchTimeout").Unbounded()`, static and instance overloads alike. `Unbounded()` is
a new sink condition, computed per call like `StartsShell` by `Queries/RegexCalls.cs`:
- static call: the `options` argument, if any, is constant and lacks `NonBacktracking`;
- instance call: the receiver traces to where the `Regex` was built, and that build has no `matchTimeout` and no
  `NonBacktracking`: a local initialised once with `new Regex(...)`; a `readonly` field or getter-only property with
  an initializer (any file of the compilation); a call of a `[GeneratedRegex]` partial method or property, read from
  its attribute (`matchTimeoutMilliseconds`, `options`). A receiver that cannot be traced is not a sink (D14).

An explicit `Regex.InfiniteMatchTimeout` is a visible choice and is not reported (D14). Any pattern counts (D15).
Sources: entry points only, decided by a triage like plan 03's D12 (D13). Hint: "Pass a `matchTimeout` where the
`Regex` is built or called, or use `RegexOptions.NonBacktracking`."

### 4. `testable-clock` (opt-in)

Every clock read (`Clock.Read`) in non-test code, except (D7): the composition root (top-level statements, a static
`Main`, a type named `Program` or `Startup`) and clock implementations (a type deriving from `System.TimeProvider`, or a
member returning `DateTime`/`DateTimeOffset` whose whole body is the read). Off by default (`OptInIds`); turned on by
`!testable-clock` in a `.qlcheck_disable` (D2) or `--check testable-clock`. When it is selected, `datetime-utc` and
`no-datetime-now-timing` stay silent (D3), and its own detail names the fix that fits: `GetUtcNow()` for a recorded
`DateTime.Now`, `GetTimestamp()`/`GetElapsedTime()` for timing.

### 5. `timezone-id-direct`

A call to a member of `TimeZoneConverter.TZConvert` that has a BCL equivalent (`GetTimeZoneInfo`,
`TryGetTimeZoneInfo`, `IanaToWindows`, `WindowsToIana`, `TryIanaToWindows`, `TryWindowsToIana`), when every target is
.NET 6+ (D4) and the project does not set `InvariantGlobalization` (D17). Finding on the call.

### 6. `use-unix-epoch`

`new DateTime(1970, 1, 1)` with zero time components and kind `Utc` or `Unspecified` (D19), and
`new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)`, target-typed `new(...)` too; arguments by constant value.
Target .NET Core 2.1+/.NET Standard 2.1 (D4). Finding on the creation; replacement `DateTime.UnixEpoch` or
`DateTimeOffset.UnixEpoch`.

### 7. `valid-regex`

A constant argument bound to a parameter marked `[StringSyntax(StringSyntaxAttribute.Regex)]` (D16): the `Regex`
APIs, `[RegularExpression(...)]` and user parameters marked the same way. The options come from the parameter the
attribute names; a non-constant options argument skips the call. Parsed at analysis time with `new Regex(pattern,
options & ~Compiled)`; `ArgumentException` and `NotSupportedException` are reported with the parser's text as detail.
`[GeneratedRegex]` is skipped (resolved below). Finding on the pattern argument.

### Messages

| Row | Message |
|---|---|
| `datetime-utc` | Do not record an instant with `DateTime.Now`: it is local time, so stored values shift with the server's time zone and daylight saving, and comparisons with UTC values are off by hours. Use `DateTimeOffset.UtcNow`, or `DateTime.UtcNow` when the member must stay `DateTime`. |
| `no-datetime-now-timing` | Do not measure elapsed time with the system clock: it jumps when the clock is adjusted (and at daylight saving for `Now`) and has coarse resolution. Use `Stopwatch.StartNew()` and `Elapsed`. |
| `regex-timeout` | Do not run a regular expression over untrusted input without a timeout: a backtracking pattern can take exponential time on crafted input. |
| `testable-clock` | Do not read the system clock directly: inject a `TimeProvider` (.NET 8+, or the `Microsoft.Bcl.TimeProvider` package) and call `GetUtcNow()`, so tests can control time and instants stay in UTC. |
| `timezone-id-direct` | `TimeZoneConverter` is not needed on .NET 6+: `TimeZoneInfo.FindSystemTimeZoneById` accepts IANA and Windows ids, and `TryConvertIanaIdToWindowsId`/`TryConvertWindowsIdToIanaId` convert them. Keep it only if the app runs without ICU (globalization-invariant mode, or an older Windows). |
| `use-unix-epoch` | Use `DateTime.UnixEpoch` (or `DateTimeOffset.UnixEpoch`) instead of building the epoch by hand. To turn Unix seconds or milliseconds into a date, use `DateTimeOffset.FromUnixTimeSeconds` or `FromUnixTimeMilliseconds`. |
| `valid-regex` | This regular expression is not valid, so the call throws when it runs. Fix the pattern. |

## Decisions

D-numbers are plan 24's, kept so references from other plans resolve.

Resolved:

- **The clock rows** (user, revival review 2026-12-05; plan 01 D6): `datetime-utc` and `no-datetime-now-timing` are on
  by default; `datetime-utc`'s message suggests `DateTimeOffset.UtcNow`, or `DateTime.UtcNow` when the member must stay
  `DateTime`; `no-datetime-now-timing` covers `DateTimeOffset.Now/UtcNow` too; `testable-clock` is opt-in, off by
  default, next to `coverage`, its message covers UTC so it subsumes `datetime-utc` when enabled, and it skips tests
  and the composition root; `prefer-datetimeoffset` stays dropped.
- **As planned** (user, revival review 2026-12-05): `use-unix-epoch`, with `DateTimeOffset.FromUnixTimeSeconds` added
  to its message.
- **Narrowed** (user, revival review 2026-12-05): `timezone-id-direct` matches `TZConvert` by symbol, .NET 6+ only,
  with the ICU caveat in its message.
- **`regex-timeout` is a Taint row:** the `input` argument as a sink next to `regex-dos`'s `pattern`, without
  `matchTimeout`/`NonBacktracking`, covering instance calls on a `Regex` built without a timeout (user, revival review
  2026-12-05). The write-up's "constant input?" question goes away: a Taint row reports only untrusted input.
- **`valid-regex` parses constant patterns with their options and skips `[GeneratedRegex]`** (user, revival review
  2026-12-05: skip "only if the plan confirms its generator error already reaches the user"). Confirmed 2026-12-08:
  the build fails with SYSLIB1042 at the attribute (Current state).
- **S-sized Checks first** (plan 01 D9).

Agreed with the recommendation (user, 2026-12-08):

- **D1. One plan or two:** plan 24 is split into this plan (the clock and regex, 7 Checks) and plan 24b (casts,
  numbers and strings, 9 Checks), 24b after 24a for the framework gate.
- **D2. How `testable-clock` is turned on:** an opt-in Check counts as disabled at the root, so `!testable-clock` in a
  `.qlcheck_disable` (ADR 0010's `!id`) turns it on for that folder tree: a lasting choice a human makes, like
  disabling. `--check testable-clock` still runs it alone; `coverage` keeps `--coverage`. Needs an ADR 0010 note and a
  glossary line; plan 31's `configure-await-false` reuses it.
- **D3. Avoiding double Findings:** `WalkContext.IsSelected(id)`; `datetime-utc` and `no-datetime-now-timing` return
  early when `testable-clock` is selected, whose detail carries their fix.
- **D4. Target-framework gate:** `Queries/TargetFrameworks.cs` over the csproj TFMs; every target must have the API.
  It gates all five API-suggesting rows: `use-unix-epoch` .NET Core 2.1+/.NET Standard 2.1 and `timezone-id-direct`
  .NET 6+ here; plan 24b's `prefer-char-overload` (per method) .NET Core 2.1+/.NET Standard 2.1, `prefer-range` .NET
  Core 3.0+ and `prefer-string-create` .NET 6+. `#if` regions are not judged apart. Its language-version sibling is
  [plan 36](36-language-version-gate.md)'s `CSharpFeatures.Allow`, which also gates `double-dictionary-lookup`'s
  `GetValueOrDefault` and `redundant-contains-guard`'s `TryAdd` with `TargetFrameworks.NetCore20`.
- **D5. What "records an instant" means for `datetime-utc`:** the shapes in design 1, through a never-rewritten local
  too.
- **D6. Where a timing start can live:** a local of the same body, with `-` or `Subtract`; not a field.
- **D7. `testable-clock` exemptions:** the composition root and clock implementations as in design 4; `DateTime.Today`
  counts as a read.
- **D13. `regex-timeout` sources:** entry points only (no `PublicParameters`): a public helper that validates its
  argument with a regex is the norm in libraries; confirmed with plan 03's D12 triage (Jellyfin, bitwarden/server)
  before the row lands (step 8).
- **D14. Receivers and explicit choices:** an untraceable receiver (parameter, injected `Regex`, field set elsewhere)
  is not a sink; `Regex.InfiniteMatchTimeout` is not reported (a visible choice, like `HttpOnly = false` in review
  #120); `AppContext`'s `REGEX_DEFAULT_MATCH_TIMEOUT` is not read; a call `regex-dos` also reports keeps both Findings.
- **D15. Pattern risk:** reported whatever the pattern; judging catastrophic backtracking is unreliable and a timeout
  is cheap.
- **D16. `[StringSyntax(Regex)]` parameters:** one rule over any parameter marked
  `[StringSyntax(StringSyntaxAttribute.Regex)]`, which the BCL uses for every case in the write-up; user helpers
  marked the same way come for free.
- **D17. `timezone-id-direct` scope:** only `TZConvert` members with a BCL equivalent, and not in a project with
  `<InvariantGlobalization>true</InvariantGlobalization>`, where the BCL cannot convert ids.
- **D18. Generated and test code:** all rows skip `GeneratedFiles.IsGenerated` files; all but `testable-clock` include
  test files (as plans 19 and 21).
- **D19. `use-unix-epoch` and the kind:** `Utc` and `Unspecified` kinds are reported (the replacement makes an
  `Unspecified` epoch `Utc`, which is what it meant); `Local` (not the epoch) and a non-zero offset are skipped.

## Implementation steps (one commit each, test-first)

1. **Target frameworks on `WalkContext`.** Red: `net48`, `netstandard2.0`, `netcoreapp3.1`, `net6.0`, `net8.0;net48`
   and no TFM, each against .NET Core 2.1/3.0/.NET 6 requirements. Green: `Queries/TargetFrameworks.cs` (parsing moved
   from `ProjectSettings.IsAnnotated`), `CatalogRun` passes the TFMs through `CatalogWalker.Walk`.
2. **`use-unix-epoch`.** Red: `new DateTime(1970, 1, 1)`, with zeros and `DateTimeKind.Utc`, target-typed `new(...)`,
   `new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)` reported with the replacement; `DateTimeKind.Local`, a
   non-zero offset or time, 1971, a `net48` project not. Green: pattern, Symbol row, fixtures, counts +1.
3. **`timezone-id-direct`.** Red (stubbed `TimeZoneConverter.TZConvert`): `GetTimeZoneInfo`, `IanaToWindows` reported;
   `KnownIanaTimeZoneNames`, a user `TZConvert`, a `net48` project and an `InvariantGlobalization` project not. Green:
   pattern, Symbol row, fixtures, counts +1.
4. **`Clock` and `datetime-utc`.** Red: `o.CreatedAt = DateTime.Now`, an initializer, `new Order(DateTime.Now)`,
   `DateTime.Now > token.Expires`, `var now = DateTime.Now; o.At = now;` reported on the `Now` access;
   `DateTime.Now.ToString()`, `$"{DateTime.Now}"`, `DateTime.Now.Hour`, `Log(DateTime.Now)`, `DateTime.UtcNow`,
   `DateTimeOffset.Now`, `DateTime.Today`, a rewritten local, the timing shape not. Green: `Queries/Clock.cs`, pattern,
   Symbol row, fixtures, counts +1.
5. **`no-datetime-now-timing`.** Red: `var s = DateTime.Now; ...; DateTime.Now - s`, `UtcNow`, `DateTimeOffset.UtcNow`,
   `DateTime.UtcNow.Subtract(s)` reported; `DateTime.Now - order.CreatedAt`, a field start (D6), a rewritten local
   not. Green: pattern, Symbol row, fixtures, counts +1.
6. **Opt-in selection and `testable-clock`.** Red: per D2, `!testable-clock` in a nested `.qlcheck_disable` turns it
   on only below it; absent, it does not run; `--check testable-clock` runs it alone. The five reads reported with the
   UTC or timing detail; test files, top-level statements, `Main`, `Startup`, a `TimeProvider` subclass, a
   `DateTime Now => DateTime.Now;` member not; with both selected, `datetime-utc` and `no-datetime-now-timing` report
   nothing (D3). Green: selection change, `WalkContext.IsSelected`, `OptInIds` entry, pattern, Symbol row, fixtures,
   catalog +1, enabled +0; `CheckDiscoveryTests` shows it off by default.
7. **`RegexCalls` and `valid-regex`.** Red: `new Regex("[a-z")`, `Regex.IsMatch(s, "(a")`,
   `new Regex(@"(a)\1", RegexOptions.NonBacktracking)`, `[RegularExpression("[")]`, a const pattern, a user parameter
   marked `[StringSyntax(StringSyntaxAttribute.Regex)]` reported with the parser text; valid patterns,
   `"a # ["` with `IgnorePatternWhitespace`, non-constant patterns or options, `[GeneratedRegex("[a-z")]` not. Green:
   `Queries/RegexCalls.cs` (constant pattern and options of a call), pattern, Symbol row, fixtures, counts +1.
8. **`regex-timeout`.** Red (taint probes): a request value into `Regex.IsMatch(input, P)`, into `r.IsMatch(input)` for
   a local `new Regex(P)`, a `static readonly` field and a `[GeneratedRegex(P)]` method, all reported; with
   `matchTimeout`, `NonBacktracking`, `InfiniteMatchTimeout`, a `[GeneratedRegex]` with a timeout, an injected
   `Regex`, constant input and a public parameter (D13) not. Triage on two repositories as plan 03's D12; record the
   counts. Green: `Unbounded()` sink condition in `Sink.cs`/`TaintFlow.cs`, row in `TaintEngine`, message, fixtures,
   counts +1.
9. **Self-scan and docs.** `./run .`, expected 0; record `--check testable-clock` (expected 1). README counts +7
   (Symbol +5, Taint +1, opt-in +1 with `testable-clock` beside `coverage`) and the opt-in flag row per D2; ADR 0010
   and `CONTEXT.md` per D2; the seven section headings in `01-placeholders/expressions.md` get "- revived by plan
   24a"; plans index row; plan done.
