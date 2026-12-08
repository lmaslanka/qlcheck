# Plan 24: expressions, casts, regex and the clock

Status: Draft 2026-12-08 · Depends on: 23 (previous in the revival chain); 03 (the taint engine `regex-timeout` adds a
sink condition to); 11 (SDK generators: `[GeneratedRegex]` members bind, which `valid-regex` and `regex-timeout` read)

## Progress

Not started.

## Goal

Revive the 16 Checks the revival review kept from `01-placeholders/expressions.md` (rows #18-33). Each catches an
expression that compiles but does something other than what it says: a cast that can never succeed, a regex that throws
when it is built, `IndexOf(...) > 0` that misses index 0, `new Guid()` that is `Guid.Empty`, local time stored as an
instant, elapsed time read from the wall clock, a regex run on untrusted input with no timeout. A few are cheaper forms
of the same code (`AsSpan`, `char` overloads, `string.Create`, `UnixEpoch`).

```csharp
if (name.IndexOf("admin") > 0) { Grant(); }          // indexof-not-positive: "admin..." is not found
order.CreatedAt = DateTime.Now;                        // datetime-utc: local time stored as an instant
var r = new Regex("[a-z");                             // valid-regex: throws RegexParseException at runtime
var ok = Regex.IsMatch(Request.Query["q"], Pattern);  // regex-timeout: untrusted input, no matchTimeout
```

Acceptance:
- Red-first tests for every reported and skipped shape below; compiling bad and good fixtures for all 16 rows
  (stubs for `TimeZoneConverter` and the ASP.NET request where needed).
- Counts +16: Syntax +1 (`regular-number-pattern`), Taint +1 (`regex-timeout`), Symbol +14. Catalog +16, enabled +15:
  `testable-clock` is opt-in (D6 of plan 01).
- Self-scan recorded: expected 0 for the default rows (checked by search, see Current state); `--check testable-clock`
  on qlcheck expected 1 (`Run/Suppressions.cs:36`, `DateTime.UtcNow`), recorded, not fixed.
- The open decision D1 may split this plan in two before work starts.

## Current state

All 16 ids are free (not in `checks.json`, the engines or the tests). No Drop or Defer rows in this theme;
`prefer-datetimeoffset` stays out (plan 01 D6) and `redundant-cast` was revived by plan 19. Checked 2026-12-08:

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
| `indexof-not-positive` | `Symbols.Is` (`Queries/Symbols.cs:65`) | none |
| `no-datetime-now-timing` | the clock query of step 10 | none; `QlcheckApp.cs:55` already uses `Stopwatch` |
| `no-duplicate-cast` | `LookupGuards.IsStable`/`Same` (`Queries/LookupGuards.cs:49,59`), `LocalFacts.WrittenBetween` | `redundant-cast` (identity casts only), `redundant-type-test`, `no-null-and-is`: different shapes |
| `no-nan-compare` | none | **`float-equality`** (`EqualityPatterns.cs:19-31`) reports every `==`/`!=` on `double`/`float`, `x == double.NaN` included, with "compare with a tolerance" (D8) |
| `no-new-guid` | none | none |
| `prefer-char-overload` | none | `string-culture` covers only `ToLower` (`SymbolPatterns.cs:309`); `prefer-string-comparison` only `string.Equals` (`StylePatterns.cs:788`) |
| `prefer-range` | speculative binding | `prefer-format-provider` reports the outer `int.Parse(...)` (different node) |
| `prefer-string-create` | none | none |
| `regex-timeout` | `regex-dos`'s sink list and sources; `Regex.Escape` clears all taint (`TaintModel.cs:272`), so escaped input is not reported | `regex-dos` on the same call when both arguments are tainted (D14) |
| `regular-number-pattern` | none | `digit-separator` (`StylePatterns.cs:71`, `:322`) skips any literal with `_`, so they never meet |
| `safe-cast` | `Compilation.ClassifyConversion` | `no-explicit-foreach-cast` (`SymbolPatterns.cs:333`) reports any `Cast<T>()` in a `foreach` header; the SDK's CA2021 warns on the `Cast`/`OfType` half by default (D11) |
| `testable-clock` | `CatchHidesFailurePattern.IsEntryPoint`'s `Main`/top-level test (`:95-111`) | `datetime-utc`, `no-datetime-now-timing` (D3) |
| `timezone-id-direct` | `ProjectSettings.Properties` (`InvariantGlobalization`) | none |
| `use-unix-epoch` | none | `datetime-kind` on `new DateTime(1970, 1, 1)` without a kind; both lead to `UnixEpoch` |
| `valid-regex` | `[StringSyntax]` metadata | `format-string-valid` is the same idea for composite formats |

Theme-file claims now wrong: `indexof-not-positive`, `no-new-guid` (target-typed `new()` needs the model) and
`timezone-id-direct` are Symbol rows, `regex-timeout` a Taint row (review). `valid-regex` no longer covers
`[GeneratedRegex]`. "An overload exists" is not a symbol test under qlcheck's reference pack (D4).

Self-scan search: no `DateTime.Now`, `new Guid()`, NaN comparison, one-character string argument, `_` separator,
`FormattableString`, impossible cast or `IndexOf(...) > 0` in `src/` or `tests/`. The two `Regex`es built without a
timeout (`IgnorePatterns.cs:137`, `LogPatterns.cs:28`) match paths and code text, which are not sources.

## Design

Shared: every row skips generated files (`GeneratedFiles.IsGenerated`, D18) and includes test files except
`testable-clock`. Types are resolved by symbol (`Symbols.Is`/`QualifiedName`), never by name. A row that suggests an API
first asks `TargetFrameworks.Allow(ctx, api)` (D4): every TFM of the project has it; a loose file (no csproj, no TFM)
is taken as current, like `HasNullableAnnotatedTarget`.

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

### 2. `indexof-not-positive`

`IndexOf(...) > 0`, `IndexOf(...) >= 1`, and the mirrored `0 < IndexOf(...)`, `1 <= IndexOf(...)` (constant operand),
where the call resolves to `string.IndexOf`, `List<T>.IndexOf`, `Array.IndexOf`/`Array.IndexOf<T>` or
`MemoryExtensions.IndexOf` (spans). Not `LastIndexOf`, `IndexOfAny`, `IList<T>.IndexOf` or user methods; not a stored
index (`var i = s.IndexOf(x); if (i > 0)`), which is how "not at the start" is written on purpose. Finding on the
comparison; no replacement.

### 3. `no-datetime-now-timing`

A `-` (or `.Subtract(...)`) whose left operand is a clock read (`Now`/`UtcNow` of either type) and whose right operand
is a local initialised from a clock read in the same body and not written again (D6). Finding on the subtraction.
Skipped when `testable-clock` is selected (D3).

### 4. `no-duplicate-cast`

`(T)E` where `E` is a stable expression already tested for `T` (D12): inside the then-branch of `if (E is T)`, the
right side of `E is T && ...`, or the true arm of `E is T ? ... : ...`; or later in the same block as `var y = E as T;`.
`T` is the same type symbol; `E` is the same by `LookupGuards.Same`, with no write to it in between. Not: `E is T t`
(already a pattern), the early-return form, a different type. Finding on the cast; no replacement.

### 5. `no-nan-compare`

`==`, `!=`, `<`, `<=`, `>`, `>=` with an operand that is the field `double.NaN` or `float.NaN`. Not `x is double.NaN`
or `x.Equals(double.NaN)`, which work. Finding on the comparison. `float-equality` stops reporting a NaN operand (D8).

### 6. `no-new-guid`

`new Guid()` and a target-typed `new()` whose type is `System.Guid`, with no arguments. Not `default(Guid)`,
`Guid.Empty`, `new Guid(bytes)`. Finding on the creation; no replacement (`NewGuid()` or `Empty` is the author's call).

### 7. `prefer-char-overload`

`StartsWith`, `EndsWith`, `IndexOf`, `Contains` or `Split` on `string` whose only argument is a constant string of
length 1 (a literal or a named constant, D10), where a `char` overload exists on the target (D4: `IndexOf`/`Split`
everywhere, the others .NET Core 2.1+/.NET Standard 2.1). Calls with a `StringComparison` are skipped (as planned).
Finding on the argument; replacement the `char` literal when the argument is a literal.

### 8. `prefer-range`

`s.Substring(...)` used directly as an argument of a method call, where re-binding the call with `s.AsSpan(...)` in its
place (speculative binding) picks an overload whose parameter there is `ReadOnlySpan<char>` (CA1846). Methods only, not
constructors; target .NET Core 3.0+ (D4). Finding on the `Substring` call; replacement `s.AsSpan(<same arguments>)`.

### 9. `prefer-string-create`

`FormattableString.Invariant($"...")` and `((FormattableString)$"...").ToString(provider)` with an interpolated string
literal argument, on .NET 6+ (D4); the detail gives `string.Create(CultureInfo.InvariantCulture, $"...")` or
`string.Create(provider, $"...")`. `FormattableString.CurrentCulture($"...")` gets the detail "use the interpolated
string itself". No replacement: `System.Globalization` may not be imported.

### 10. `regex-timeout` (Taint)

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

### 11. `regular-number-pattern` (Syntax)

A decimal integer or real literal with `_` in its integer part, whose groups are not 1-3 digits followed by groups of
exactly 3 (`1_00_000`, `1_0000`, `1000_000` (D9), `1__000`). Fraction and exponent parts are not checked; hex and
binary literals are skipped. Finding on the token; replacement the literal regrouped in threes, suffix kept.

### 12. `safe-cast`

A cast or `as` that can never succeed, judged on the operand's *source* type `S`: the type under a wrapping
`(object)`/`as object`, or a type parameter by its constraints (`struct`; a class constraint acts as that class); plus
`Enumerable.Cast<T>()`/`OfType<T>()` whose element type `S` can never be `T` (D11). As at runtime: a boxed value type
`S` unboxes only to `S`, `S?` or an enum with the same underlying type, or converts to its base types and interfaces
(so `(long)(object)n` for `int n` is reported); a sealed class or array must be `T` or derive from or implement it; a
non-sealed class must be related to `T` by inheritance or `T` an interface; an interface fails only against a sealed
class or struct that does not implement it. `object`, `dynamic`, `ValueType`, `Enum`, unconstrained type parameters and
non-generic `IEnumerable` are not judged. Finding on the conversion; detail "always throws", "is always null" or "is
always empty".

### 13. `testable-clock` (opt-in)

Every clock read (`Clock.Read`) in non-test code, except (D7): the composition root (top-level statements, a static
`Main`, a type named `Program` or `Startup`) and clock implementations (a type deriving from `System.TimeProvider`, or a
member returning `DateTime`/`DateTimeOffset` whose whole body is the read). Off by default (`OptInIds`); turned on as
D2 decides. When it is selected, `datetime-utc` and `no-datetime-now-timing` stay silent (D3), and its own detail names
the fix that fits: `GetUtcNow()` for a recorded `DateTime.Now`, `GetTimestamp()`/`GetElapsedTime()` for timing.

### 14. `timezone-id-direct`

A call to a member of `TimeZoneConverter.TZConvert` that has a BCL equivalent (`GetTimeZoneInfo`,
`TryGetTimeZoneInfo`, `IanaToWindows`, `WindowsToIana`, `TryIanaToWindows`, `TryWindowsToIana`), when every target is
.NET 6+ and the project does not set `InvariantGlobalization` (D17). Finding on the call.

### 15. `use-unix-epoch`

`new DateTime(1970, 1, 1)` with zero time components and kind `Utc` or `Unspecified` (D19), and
`new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)`, target-typed `new(...)` too; arguments by constant value.
Target .NET Core 2.1+/.NET Standard 2.1 (D4). Finding on the creation; replacement `DateTime.UnixEpoch` or
`DateTimeOffset.UnixEpoch`.

### 16. `valid-regex`

A constant argument bound to a parameter marked `[StringSyntax(StringSyntaxAttribute.Regex)]` (D16): the `Regex`
APIs, `[RegularExpression(...)]` and user parameters marked the same way. The options come from the parameter the
attribute names; a non-constant options argument skips the call. Parsed at analysis time with `new Regex(pattern,
options & ~Compiled)`; `ArgumentException` and `NotSupportedException` are reported with the parser's text as detail.
`[GeneratedRegex]` is skipped (resolved below). Finding on the pattern argument.

### Messages

| Row | Message |
|---|---|
| `datetime-utc` | Do not record an instant with `DateTime.Now`: it is local time, so stored values shift with the server's time zone and daylight saving, and comparisons with UTC values are off by hours. Use `DateTimeOffset.UtcNow`, or `DateTime.UtcNow` when the member must stay `DateTime`. |
| `indexof-not-positive` | This test misses a match at index 0: `IndexOf` returns 0 when the value starts with what it looks for. Use `>= 0` (or `Contains`) to test for a match. If "found, but not at the start" is meant, store the index in a named local and compare that. |
| `no-datetime-now-timing` | Do not measure elapsed time with the system clock: it jumps when the clock is adjusted (and at daylight saving for `Now`) and has coarse resolution. Use `Stopwatch.StartNew()` and `Elapsed`. |
| `no-duplicate-cast` | This value was already tested for this type, so the cast repeats the test. Use a declaration pattern (`if (x is T t)`) and its variable, or the result of `as`. |
| `no-nan-compare` | A comparison with `NaN` is always false (`!=` always true), even when the value is `NaN`. Use `double.IsNaN(x)` or `float.IsNaN(x)`. |
| `no-new-guid` | `new Guid()` is `Guid.Empty`, not a new identifier. Use `Guid.NewGuid()` for a new one, or `Guid.Empty` if the empty value is meant. |
| `prefer-char-overload` | Pass a `char`, not a one-character string: the `char` overload is faster and always ordinal, while `StartsWith`, `EndsWith` and `IndexOf` with a string compare in the current culture. |
| `prefer-range` | This method has an overload that takes a `ReadOnlySpan<char>`: pass `AsSpan(...)` instead of allocating a substring. |
| `prefer-string-create` | Do not format through `FormattableString`: it allocates the format object and boxes every argument. Use `string.Create` with the culture instead. |
| `regex-timeout` | Do not run a regular expression over untrusted input without a timeout: a backtracking pattern can take exponential time on crafted input. |
| `regular-number-pattern` | Group digits in threes: separators in irregular places (`1_00_000`) make the number easy to misread. |
| `safe-cast` | This conversion can never succeed: no value of the source type can be of the target type. Fix the types or remove the conversion. |
| `testable-clock` | Do not read the system clock directly: inject a `TimeProvider` (.NET 8+, or the `Microsoft.Bcl.TimeProvider` package) and call `GetUtcNow()`, so tests can control time and instants stay in UTC. |
| `timezone-id-direct` | `TimeZoneConverter` is not needed on .NET 6+: `TimeZoneInfo.FindSystemTimeZoneById` accepts IANA and Windows ids, and `TryConvertIanaIdToWindowsId`/`TryConvertWindowsIdToIanaId` convert them. Keep it only if the app runs without ICU (globalization-invariant mode, or an older Windows). |
| `use-unix-epoch` | Use `DateTime.UnixEpoch` (or `DateTimeOffset.UnixEpoch`) instead of building the epoch by hand. To turn Unix seconds or milliseconds into a date, use `DateTimeOffset.FromUnixTimeSeconds` or `FromUnixTimeMilliseconds`. |
| `valid-regex` | This regular expression is not valid, so the call throws when it runs. Fix the pattern. |

## Decisions

Resolved:

- **The clock rows** (user, revival review 2026-12-05; plan 01 D6): `datetime-utc` and `no-datetime-now-timing` are on
  by default; `datetime-utc`'s message suggests `DateTimeOffset.UtcNow`, or `DateTime.UtcNow` when the member must stay
  `DateTime`; `no-datetime-now-timing` covers `DateTimeOffset.Now/UtcNow` too; `testable-clock` is opt-in, off by
  default, next to `coverage`, its message covers UTC so it subsumes `datetime-utc` when enabled, and it skips tests
  and the composition root; `prefer-datetimeoffset` stays dropped.
- **As planned** (user, revival review 2026-12-05): `no-duplicate-cast`, `no-nan-compare`, `prefer-char-overload`,
  `prefer-string-create`, and `use-unix-epoch` with `DateTimeOffset.FromUnixTimeSeconds` added to its message.
- **Narrowed or widened** (user, revival review 2026-12-05): `indexof-not-positive` is a Symbol row over the BCL
  `IndexOf` only (string, `List<T>`, arrays, spans), mirrored forms too, and its message says to write "not at the
  start" explicitly; `no-new-guid` covers `new Guid()` and target-typed `new()`, not `default(Guid)`; `prefer-range`
  has CA1846 semantics with the message "pass `AsSpan(...)` instead of allocating a substring" (the write-up's open
  question); `regular-number-pattern` checks decimal literals only, groups after the first 3 wide; `safe-cast` covers
  impossible casts/`as` via `object` or generics plus `Cast<T>()`/`OfType<T>()` (the write-up's "v2?");
  `timezone-id-direct` matches `TZConvert` by symbol, .NET 6+ only, with the ICU caveat in its message.
- **`regex-timeout` is a Taint row:** the `input` argument as a sink next to `regex-dos`'s `pattern`, without
  `matchTimeout`/`NonBacktracking`, covering instance calls on a `Regex` built without a timeout (user, revival review
  2026-12-05). The write-up's "constant input?" question goes away: a Taint row reports only untrusted input.
- **`valid-regex` parses constant patterns with their options and skips `[GeneratedRegex]`** (user, revival review
  2026-12-05: skip "only if the plan confirms its generator error already reaches the user"). Confirmed 2026-12-08:
  the build fails with SYSLIB1042 at the attribute (Current state).
- **S-sized Checks first** (plan 01 D9).

Open (recommendation first):

- **D1. One plan or two.** Recommended: split into 24a "the clock and regex" (`datetime-utc`,
  `no-datetime-now-timing`, `testable-clock`, `use-unix-epoch`, `timezone-id-direct`, `valid-regex`, `regex-timeout`;
  steps 1, 6, 9-13, 17, with D2-D7, D13-D17, D19) and 24b "casts, numbers and strings" (the other 9; steps 2-5, 7, 8,
  14-16), 24b after 24a for the framework gate. Each half has one theme and its own decisions; 16 rows and 18 steps is
  twice plan 19. Alternative: keep one plan; the steps are independent and it can stop after any of them.
- **D2. How `testable-clock` is turned on.** Recommended: an opt-in Check counts as disabled at the root, so
  `!testable-clock` in a `.qlcheck_disable` (ADR 0010's `!id`) turns it on for that folder tree: a lasting choice a
  human makes, like disabling. `--check testable-clock` still runs it alone; `coverage` keeps `--coverage`. Needs an
  ADR 0010 note and a glossary line; plan 31's `configure-await-false` reuses it. Alternatives: a repeatable
  `--enable <id>` (per run, an agent must remember it); or `--check` only (never runs beside the defaults).
- **D3. Avoiding double Findings.** Recommended: `WalkContext.IsSelected(id)`; `datetime-utc` and
  `no-datetime-now-timing` return early when `testable-clock` is selected, whose detail carries their fix.
  Alternatives: subsume only `datetime-utc`, as the review words it; or accept both Findings.
- **D4. Target-framework gate.** Recommended: `Queries/TargetFrameworks.cs` over the csproj TFMs; every target must
  have the API: `prefer-char-overload` (per method) and `use-unix-epoch` .NET Core 2.1+/.NET Standard 2.1,
  `prefer-range` .NET Core 3.0+, `prefer-string-create` and `timezone-id-direct` .NET 6+; `#if` regions are not judged
  apart. Alternative: gate only `timezone-id-direct`, as the review asks, and accept advice that breaks a `net48` or
  `netstandard2.0` build.
- **D5. What "records an instant" means for `datetime-utc`.** Recommended: the shapes in design 1, through a
  never-rewritten local too. Alternatives: direct uses only (misses `var now = DateTime.Now;`); or every
  `DateTime.Now` (that is `testable-clock`).
- **D6. Where a timing start can live.** Recommended: a local of the same body, with `-` or `Subtract`. Alternative:
  also a field (`_started = DateTime.UtcNow` for uptime), which needs every write to the field.
- **D7. `testable-clock` exemptions.** Recommended: the composition root and clock implementations as in design 13;
  `DateTime.Today` counts as a read. Alternative: no clock-implementation exemption (the one `TimeProvider` subclass
  gets a suppression comment).
- **D8. `no-nan-compare` and `float-equality`.** Recommended: `float-equality` skips a comparison with a NaN operand,
  whose "tolerance" advice is wrong there. Alternative: accept both Findings.
- **D9. A first group wider than 3 (`1000_000`).** Recommended: report it; `digit-separator` never will, since the
  literal has a `_`. Alternative: judge only the groups after the first, as the review's note reads literally.
  Grouped dates (`2024_12_31`) are reported either way; a suppression comment covers them.
- **D10. Named one-character constants.** Recommended: `prefer-char-overload` takes any constant string of length 1,
  replacement only for literals (qlcheck's own `magic-literal` moves literals into consts). Alternative: literals only.
- **D11. `Cast<T>`/`OfType<T>` and CA2021.** The SDK reports this half as a build warning by default (checked:
  `new List<int>().Cast<long>()` gives CA2021). Recommended: keep it, with CA2021's compatibility rules: qlcheck
  surfaces no CA warnings, and the review asked for it. The overlap with `no-explicit-foreach-cast` is accepted
  (a different fix). Alternative: drop the half and leave it to the build.
- **D12. `no-duplicate-cast` scope.** Recommended: the `if`/`&&`/`?:`/`as` shapes in design 4. Alternative: also
  `if (E is not T) return;` followed by `(T)E`, which needs "the rest of the block after an exit".
- **D13. `regex-timeout` sources.** Recommended: entry points only (no `PublicParameters`): a public helper that
  validates its argument with a regex is the norm in libraries; confirm with plan 03's D12 triage (Jellyfin,
  bitwarden/server) before the row lands. Alternative: count public parameters, like `regex-dos`.
- **D14. Receivers and explicit choices.** Recommended: an untraceable receiver (parameter, injected `Regex`, field
  set elsewhere) is not a sink; `Regex.InfiniteMatchTimeout` is not reported (a visible choice, like `HttpOnly = false`
  in review #120); `AppContext`'s `REGEX_DEFAULT_MATCH_TIMEOUT` is not read; a call `regex-dos` also reports keeps both
  Findings. Alternative: report untraceable receivers.
- **D15. Pattern risk.** Recommended: report whatever the pattern; judging catastrophic backtracking is unreliable and a
  timeout is cheap. Alternative: skip constant patterns with no quantified group inside another quantifier.
- **D16. `[StringSyntax(Regex)]` parameters.** Recommended: one rule over any parameter marked
  `[StringSyntax(StringSyntaxAttribute.Regex)]`, which the BCL uses for every case in the write-up; user helpers marked
  the same way come for free. Alternative: the `Regex` APIs and `RegularExpressionAttribute` by symbol only.
- **D17. `timezone-id-direct` scope.** Recommended: only `TZConvert` members with a BCL equivalent, and not in a project
  with `<InvariantGlobalization>true</InvariantGlobalization>`, where the BCL cannot convert ids. Alternative: every
  `TZConvert` call; the message's caveat covers the rest.
- **D18. Generated and test code.** Recommended: all rows skip `GeneratedFiles.IsGenerated` files; all but
  `testable-clock` include test files (as plans 19 and 21). Alternative: skip test files for the clock rows too.
- **D19. `use-unix-epoch` and the kind.** Recommended: report `Utc` and `Unspecified` kinds (the replacement makes an
  `Unspecified` epoch `Utc`, which is what it meant); skip `Local` (not the epoch) and a non-zero offset. Alternative:
  `Utc` only.

## Implementation steps (one commit each, test-first)

1. **Target frameworks on `WalkContext`.** Red: `net48`, `netstandard2.0`, `netcoreapp3.1`, `net6.0`, `net8.0;net48`
   and no TFM, each against .NET Core 2.1/3.0/.NET 6 requirements. Green: `Queries/TargetFrameworks.cs` (parsing moved
   from `ProjectSettings.IsAnnotated`), `CatalogRun` passes the TFMs through `CatalogWalker.Walk`.
2. **`no-nan-compare`.** Red: `x == double.NaN`, `float.NaN != x`, `x < double.NaN` reported; `x is double.NaN`,
   `x.Equals(double.NaN)`, `double.IsNaN(x)` not; `float-equality` no longer reports `x == double.NaN` but still
   `x == 0.1` (D8). Green: pattern, Symbol row, message, fixtures, counts +1.
3. **`no-new-guid`.** Red: `new Guid()`, `Guid g = new();` reported; `default(Guid)`, `Guid.Empty`,
   `new Guid(bytes)`, a user type named `Guid` not. Green: pattern, Symbol row, fixtures, counts +1.
4. **`regular-number-pattern`.** Red: `1_00_000`, `1_0000`, `1000_000` (D9), `1__000`, `10_00.5`, `1_00_000L` reported
   with the regrouped replacement; `100_000`, `1_000_000.000_1`, `0xFF_FF`, `0b1010_1`, `1000` not. Green: pattern,
   Syntax row, fixtures, counts +1.
5. **`indexof-not-positive`.** Red: `s.IndexOf("a") > 0`, `list.IndexOf(x) >= 1`, `0 < Array.IndexOf(a, x)`,
   `1 <= span.IndexOf('a')` reported; `>= 0`, `> -1`, `> 1`, a stored index, `LastIndexOf`, a user `IndexOf` not.
   Green: pattern, Symbol row, fixtures, counts +1.
6. **`use-unix-epoch`.** Red: `new DateTime(1970, 1, 1)`, with zeros and `DateTimeKind.Utc`, target-typed `new(...)`,
   `new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)` reported with the replacement; `DateTimeKind.Local`, a
   non-zero offset or time, 1971, a `net48` project not. Green: pattern, Symbol row, fixtures, counts +1.
7. **`prefer-string-create`.** Red: `FormattableString.Invariant($"{x}")`, `((FormattableString)$"{x}").ToString(c)`
   and `FormattableString.CurrentCulture($"{x}")` reported with their details; a `FormattableString` variable argument,
   a `net48` project not. Green: pattern, Symbol row, fixtures, counts +1.
8. **`prefer-char-overload`.** Red: `StartsWith("/")`, `EndsWith("\n")`, `Contains(Slash)` (a const), `Split(",")`,
   `IndexOf("x")` reported, replacement only for literals; `StartsWith("ab")`, `StartsWith("/", Ordinal)`,
   a surrogate pair, `StartsWith("/")` in a `netstandard2.0` project not; `IndexOf("x")` there is. Green: pattern,
   Symbol row, fixtures, counts +1.
9. **`timezone-id-direct`.** Red (stubbed `TimeZoneConverter.TZConvert`): `GetTimeZoneInfo`, `IanaToWindows` reported;
   `KnownIanaTimeZoneNames`, a user `TZConvert`, a `net48` project and an `InvariantGlobalization` project not. Green:
   pattern, Symbol row, fixtures, counts +1.
10. **`Clock` and `datetime-utc`.** Red: `o.CreatedAt = DateTime.Now`, an initializer, `new Order(DateTime.Now)`,
    `DateTime.Now > token.Expires`, `var now = DateTime.Now; o.At = now;` reported on the `Now` access;
    `DateTime.Now.ToString()`, `$"{DateTime.Now}"`, `DateTime.Now.Hour`, `Log(DateTime.Now)`, `DateTime.UtcNow`,
    `DateTimeOffset.Now`, `DateTime.Today`, a rewritten local, the timing shape not. Green: `Queries/Clock.cs`, pattern,
    Symbol row, fixtures, counts +1.
11. **`no-datetime-now-timing`.** Red: `var s = DateTime.Now; ...; DateTime.Now - s`, `UtcNow`, `DateTimeOffset.UtcNow`,
    `DateTime.UtcNow.Subtract(s)` reported; `DateTime.Now - order.CreatedAt`, a field start (D6), a rewritten local
    not. Green: pattern, Symbol row, fixtures, counts +1.
12. **Opt-in selection and `testable-clock`.** Red: per D2 (e.g. `!testable-clock` in a nested `.qlcheck_disable`
    turns it on only below it; absent, it does not run; `--check testable-clock` runs it alone); the five reads reported
    with the UTC or timing detail; test files, top-level statements, `Main`, `Startup`, a `TimeProvider` subclass, a
    `DateTime Now => DateTime.Now;` member not; with both selected, `datetime-utc` and `no-datetime-now-timing` report
    nothing (D3). Green: selection change, `WalkContext.IsSelected`, `OptInIds` entry, pattern, Symbol row, fixtures,
    catalog +1, enabled +0; `CheckDiscoveryTests` shows it off by default.
13. **`RegexCalls` and `valid-regex`.** Red: `new Regex("[a-z")`, `Regex.IsMatch(s, "(a")`,
    `new Regex(@"(a)\1", RegexOptions.NonBacktracking)`, `[RegularExpression("[")]`, a const pattern, a user parameter
    marked `[StringSyntax(StringSyntaxAttribute.Regex)]` reported with the parser text; valid patterns,
    `"a # ["` with `IgnorePatternWhitespace`, non-constant patterns or options, `[GeneratedRegex("[a-z")]` not. Green:
    `Queries/RegexCalls.cs` (constant pattern and options of a call), pattern, Symbol row, fixtures, counts +1.
14. **`no-duplicate-cast`.** Red: `if (s is Circle) ((Circle)s).R`, `o is int && (int)o > 0`, `x is T ? ((T)x).P : 0`,
    `var c = s as Circle; ... (Circle)s` reported; `is Circle c`, a write to `s` between, another type, an unstable
    `Get() is T`, the early-return form (D12) not. Green: pattern, Symbol row, fixtures, counts +1.
15. **`prefer-range`.** Red: `int.Parse(t.Substring(3))`, `sb.Append(t.Substring(1, 2))` reported with
    `t.AsSpan(...)`; `var x = t.Substring(3)`, a method with no span overload, a constructor argument, a `netcoreapp2.1`
    project not. Green: pattern, Symbol row, fixtures, counts +1.
16. **`safe-cast`.** Red: `(string)(object)disposable` where the source is a sealed unrelated class, `(long)(object)n`
    for `int n`, `t as string` for `T : struct`, `ints.Cast<long>()`, `ints.OfType<string>()` reported with their
    details; `(int)(object)myEnum`, `(int?)(object)n`, `(Stream)(object)disposable`, `obj as string`, `Cast<object>()`,
    an unconstrained `T`, an `ArrayList.Cast<T>()` not. Green: pattern, Symbol row, fixtures, counts +1.
17. **`regex-timeout`.** Red (taint probes): a request value into `Regex.IsMatch(input, P)`, into `r.IsMatch(input)` for
    a local `new Regex(P)`, a `static readonly` field and a `[GeneratedRegex(P)]` method, all reported; with
    `matchTimeout`, `NonBacktracking`, `InfiniteMatchTimeout`, a `[GeneratedRegex]` with a timeout, an injected
    `Regex`, constant input and a public parameter (D13) not. Triage on two repositories as plan
    03's D12; record the counts. Green: `Unbounded()` sink condition in `Sink.cs`/`TaintFlow.cs`, row in
    `TaintEngine`, message, fixtures, counts +1.
18. **Self-scan and docs.** `./run .`, expected 0; record `--check testable-clock` (expected 1). README counts +16
    (Syntax +1, Symbol +13, Taint +1, opt-in +1 with `testable-clock` beside `coverage`) and the opt-in flag row per
    D2; ADR 0010 and `CONTEXT.md` per D2; `01-placeholders/expressions.md` section headings get "- revived by plan 24";
    plans index row; plan done.
