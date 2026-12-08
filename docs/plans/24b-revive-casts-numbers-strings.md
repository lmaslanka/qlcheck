# Plan 24b: casts, numbers and strings

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 24a (previous in the revival chain; its
`Queries/TargetFrameworks.cs` gate is used by `prefer-char-overload`, `prefer-range`, `prefer-string-create`); 34 (D8:
the `float-equality` NaN branch `no-nan-compare` takes over)

## Progress

- **Step 1, `no-nan-compare`:** `NanComparePattern` (Symbol) takes `float-equality`'s NaN branch (`FloatOperandType`,
  `IsNan`, the `IsNaN` replacement) and adds the four relational operators without a replacement. `FloatEquality`
  now skips a comparison with a NaN operand (D8); its NaN tests moved to `NanComparePatternTests`. Self-scan 0.
- **Step 2, `no-new-guid`:** `NewGuidPattern` (Symbol) reports an explicit or target-typed creation with no
  arguments and no initializer whose type is `System.Guid` by symbol. Self-scan 0.
- **Step 3, `regular-number-pattern`:** `RegularNumberPattern` (Syntax) reads the integer part of each decimal
  numeric token (hex and binary skipped); one with `_` whose groups are not 1-3 then 3s is reported on the literal with
  the digits regrouped in threes and the rest (fraction, exponent, suffix) kept. Self-scan 0.
- **Step 4, `indexof-not-positive`:** `IndexOfPositivePattern` (Symbol) reports `> 0`/`>= 1` and the mirrored
  `0 <`/`1 <=` whose call side (through parentheses) is `IndexOf` on `string`, `List<T>`, `Array` or
  `MemoryExtensions`, by the containing type's original definition. `Clock.Unwrapped`/`Outermost` moved to `Shapes`.
  Self-scan 0.
- **Step 5, `prefer-string-create`:** `StringCreatePattern` (Symbol) reports `FormattableString.Invariant`/
  `CurrentCulture` of an interpolated literal and `((FormattableString)$"...").ToString(provider)`, gated on
  `TargetFrameworks.Net6`; the detail spells out the `string.Create` call (or "the interpolated string itself").
  Self-scan 0.
- **Step 6, `prefer-char-overload`:** `CharOverloadPattern` (Symbol) reports the single argument of an instance
  `string` call whose constant value has length 1: `IndexOf`/`Split` everywhere, `StartsWith`/`EndsWith`/`Contains`
  only when every target has `TargetFrameworks.NetCore21`. Replacement `SymbolDisplay.FormatLiteral` of the char for
  a literal argument, none for a named constant (D10). Self-scan 0.
- **Step 7, `no-duplicate-cast`:** `DuplicateCastPattern` (Symbol) walks a stable cast's ancestors for earlier
  tests: the `&&` conjuncts of an `if` condition (then-branch only), of the left side of `&&`, of a `?:` condition
  (true arm only), and the `as` initializers of earlier statements in each enclosing block. A test matches when its
  operand is `LookupGuards.Same`, its type is the same symbol, and `LocalFacts.WrittenBetween` finds no write.
  Self-scan 0.
- **Step 8, `prefer-range`:** `PreferRangePattern` (Symbol) takes a `string.Substring` call that is a positional
  argument of a method call and binds the call again speculatively with
  `global::System.MemoryExtensions.AsSpan(s, <same arguments>)` in its place (qualified, so the file's usings do not
  matter); reported when the chosen overload's parameter at that position is `ReadOnlySpan<char>`. Gated on
  `TargetFrameworks.NetCore30`; replacement `s.AsSpan(...)`. Self-scan 0.
- **Step 9, `safe-cast`:** `Queries/RuntimeConversions.cs` (`CanBe`): value types by the unboxing rules (itself, an
  enum with the same underlying type, or a boxing conversion), reference types by `CSharpCompilation.ClassifyConversion`
  without user-defined conversions, a `struct`- or class-constrained type parameter by its constraint; `object`,
  `dynamic`, `ValueType`, `Enum`, open type parameters and error types not judged. `SafeCastPattern` (Symbol) judges
  casts and `as` whose operand is `(object)x`/`x as object` or a type parameter, and `Enumerable.Cast`/`OfType` by
  the single `IEnumerable<T>` element type. One test expectation was mine to fix: `(Operand)(object)token` with a
  user-defined `Token -> Operand` operator always throws (operators do not run on `object`), so it is reported.
  Self-scan 0.
- **Step 10, self-scan and docs:** self-scan 0. README 380 checks (Syntax 168, Symbol 143); the nine headings in
  `01-placeholders/expressions.md` marked; plans index row. Plan done.

## Goal

Revive the other 9 Checks the revival review kept from `01-placeholders/expressions.md` (rows #18-33; plan 24a revives
the clock and regex rows). Each catches an expression that compiles but does something other than what it says: a cast
that can never succeed, a cast that repeats a type test, `IndexOf(...) > 0` that misses index 0, `new Guid()` that is
`Guid.Empty`, a comparison with `NaN` that is always false, digit separators in irregular places. Three are cheaper
forms of the same code (`AsSpan`, `char` overloads, `string.Create`).

```csharp
if (name.IndexOf("admin") > 0) { Grant(); }          // indexof-not-positive: "admin..." is not found
var id = new Guid();                                   // no-new-guid: this is Guid.Empty
if (ratio < double.NaN) { }                            // no-nan-compare: always false
var s = (string)(object)stream;                        // safe-cast: always throws
```

Acceptance:
- Red-first tests for every reported and skipped shape below; compiling bad and good fixtures for all 9 rows.
- Counts +9: Syntax +1 (`regular-number-pattern`), Symbol +8. Catalog +9, enabled +9.
- Self-scan recorded: expected 0 (checked by search, see Current state).

## Current state

All 9 ids are free (not in `checks.json`, the engines or the tests). No Drop or Defer rows in this theme;
`redundant-cast` was revived by plan 19. Checked 2026-12-08:

- **Target framework.** Compilations bind against qlcheck's own reference pack (`SharedFrameworks.cs:47-51`;
  `ProjectSettings.cs:76`, "qlcheck's net10 references"), so an overload found by symbol may not exist on the project's
  target. Plan 24a step 1 adds `Queries/TargetFrameworks.cs` (D4), which the three API-suggesting rows here ask.
- **`float-equality` and NaN.** Today `float-equality` reports every `==`/`!=` on `double`/`float`, `x == double.NaN`
  included, with "compare with a tolerance". Plan 34 (design 3, step 3, its D8) gives a NaN operand its own message
  and an `IsNaN` replacement in `EqualityPatterns.FloatEquality`; `no-nan-compare` takes that branch over (D8).

| Check | Reuses | Overlaps with live rows |
|---|---|---|
| `indexof-not-positive` | `Symbols.Is` (`Queries/Symbols.cs:65`) | none |
| `no-duplicate-cast` | `LookupGuards.IsStable`/`Same` (`Queries/LookupGuards.cs:49,59`), `LocalFacts.WrittenBetween` (`Queries/LocalFacts.cs:51`) | `redundant-cast` (identity casts only), `redundant-type-test`, `no-null-and-is`: different shapes |
| `no-nan-compare` | plan 34's NaN branch of `float-equality` | **`float-equality`** (`EqualityPatterns.cs:19-31`) on `==`/`!=` with a NaN operand, until this row takes it over (D8) |
| `no-new-guid` | none | none |
| `prefer-char-overload` | none | `string-culture` covers only `ToLower` (`SymbolPatterns.cs:309`); `prefer-string-comparison` only `string.Equals` (`StylePatterns.cs:788`) |
| `prefer-range` | speculative binding | `prefer-format-provider` reports the outer `int.Parse(...)` (different node) |
| `prefer-string-create` | none | none |
| `regular-number-pattern` | none | `digit-separator` (`StylePatterns.cs:71`, `:322`) skips any literal with `_`, so they never meet |
| `safe-cast` | `Compilation.ClassifyConversion` | `no-explicit-foreach-cast` (`SymbolPatterns.cs:333`) reports any `Cast<T>()` in a `foreach` header; the SDK's CA2021 warns on the `Cast`/`OfType` half by default (D11) |

Theme-file claims now wrong: `indexof-not-positive` and `no-new-guid` (target-typed `new()` needs the model) are Symbol
rows (review). "An overload exists" is not a symbol test under qlcheck's reference pack (D4).

Self-scan search: no `new Guid()`, NaN comparison, one-character string argument, `_` separator, `FormattableString`,
impossible cast or `IndexOf(...) > 0` in `src/` or `tests/`.

## Design

Shared: every row skips generated files (`GeneratedFiles.IsGenerated`) and includes test files (D18). Types are
resolved by symbol (`Symbols.Is`/`QualifiedName`), never by name. A row that suggests an API (`prefer-char-overload`,
`prefer-range`, `prefer-string-create`) first asks plan 24a's `TargetFrameworks.Allow(ctx, api)` (D4): every TFM of the
project has it; a loose file (no csproj, no TFM) is taken as current, like `HasNullableAnnotatedTarget`.

### 1. `indexof-not-positive`

`IndexOf(...) > 0`, `IndexOf(...) >= 1`, and the mirrored `0 < IndexOf(...)`, `1 <= IndexOf(...)` (constant operand),
where the call resolves to `string.IndexOf`, `List<T>.IndexOf`, `Array.IndexOf`/`Array.IndexOf<T>` or
`MemoryExtensions.IndexOf` (spans). Not `LastIndexOf`, `IndexOfAny`, `IList<T>.IndexOf` or user methods; not a stored
index (`var i = s.IndexOf(x); if (i > 0)`), which is how "not at the start" is written on purpose. Finding on the
comparison; no replacement.

### 2. `no-duplicate-cast`

`(T)E` where `E` is a stable expression already tested for `T` (D12): inside the then-branch of `if (E is T)`, the
right side of `E is T && ...`, or the true arm of `E is T ? ... : ...`; or later in the same block as `var y = E as T;`.
`T` is the same type symbol; `E` is the same by `LookupGuards.Same`, with no write to it in between. Not: `E is T t`
(already a pattern), the early-return form, a different type. Finding on the cast; no replacement.

### 3. `no-nan-compare`

`==`, `!=`, `<`, `<=`, `>`, `>=` whose operator takes `float` or `double` and where one operand has a constant value
that is NaN (`Model.GetConstantValue`: `double.NaN`, `float.NaN`, `0.0 / 0.0`, a user `const double Missing =
double.NaN`). The `==`/`!=` half is plan 34's `float-equality` NaN branch (its design 3 and D8), moved here unchanged:
the same message, replacement `double.IsNaN(x)` for `==` and `!double.IsNaN(x)` for `!=` (`float.IsNaN` when the
operator takes `float`, `x` the other operand's text; none when both operands are constant). The relational operators
are new and get no replacement: the comparison is always false, and what was meant is the author's call. Not
`x is double.NaN` or `x.Equals(double.NaN)`, which work. Finding on the comparison. From then on `float-equality` skips
a comparison with a NaN operand (D8).

### 4. `no-new-guid`

`new Guid()` and a target-typed `new()` whose type is `System.Guid`, with no arguments. Not `default(Guid)`,
`Guid.Empty`, `new Guid(bytes)`. Finding on the creation; no replacement (`NewGuid()` or `Empty` is the author's call).

### 5. `prefer-char-overload`

`StartsWith`, `EndsWith`, `IndexOf`, `Contains` or `Split` on `string` whose only argument is a constant string of
length 1 (a literal or a named constant, D10), where a `char` overload exists on the target (D4: `IndexOf`/`Split`
everywhere, the others .NET Core 2.1+/.NET Standard 2.1). Calls with a `StringComparison` are skipped (as planned).
Finding on the argument; replacement the `char` literal when the argument is a literal.

### 6. `prefer-range`

`s.Substring(...)` used directly as an argument of a method call, where re-binding the call with `s.AsSpan(...)` in its
place (speculative binding) picks an overload whose parameter there is `ReadOnlySpan<char>` (CA1846). Methods only, not
constructors; target .NET Core 3.0+ (D4). Finding on the `Substring` call; replacement `s.AsSpan(<same arguments>)`.

### 7. `prefer-string-create`

`FormattableString.Invariant($"...")` and `((FormattableString)$"...").ToString(provider)` with an interpolated string
literal argument, on .NET 6+ (D4); the detail gives `string.Create(CultureInfo.InvariantCulture, $"...")` or
`string.Create(provider, $"...")`. `FormattableString.CurrentCulture($"...")` gets the detail "use the interpolated
string itself". No replacement: `System.Globalization` may not be imported.

### 8. `regular-number-pattern` (Syntax)

A decimal integer or real literal with `_` in its integer part, whose groups are not 1-3 digits followed by groups of
exactly 3 (`1_00_000`, `1_0000`, `1000_000` (D9), `1__000`). Fraction and exponent parts are not checked; hex and
binary literals are skipped. Finding on the token; replacement the literal regrouped in threes, suffix kept.

### 9. `safe-cast`

A cast or `as` that can never succeed, judged on the operand's *source* type `S`: the type under a wrapping
`(object)`/`as object`, or a type parameter by its constraints (`struct`; a class constraint acts as that class); plus
`Enumerable.Cast<T>()`/`OfType<T>()` whose element type `S` can never be `T` (D11). As at runtime: a boxed value type
`S` unboxes only to `S`, `S?` or an enum with the same underlying type, or converts to its base types and interfaces
(so `(long)(object)n` for `int n` is reported); a sealed class or array must be `T` or derive from or implement it; a
non-sealed class must be related to `T` by inheritance or `T` an interface; an interface fails only against a sealed
class or struct that does not implement it. `object`, `dynamic`, `ValueType`, `Enum`, unconstrained type parameters and
non-generic `IEnumerable` are not judged. Finding on the conversion; detail "always throws", "is always null" or "is
always empty".

### Messages

| Row | Message |
|---|---|
| `indexof-not-positive` | This test misses a match at index 0: `IndexOf` returns 0 when the value starts with what it looks for. Use `>= 0` (or `Contains`) to test for a match. If "found, but not at the start" is meant, store the index in a named local and compare that. |
| `no-duplicate-cast` | This value was already tested for this type, so the cast repeats the test. Use a declaration pattern (`if (x is T t)`) and its variable, or the result of `as`. |
| `no-nan-compare` | A comparison with `NaN` is always false (`!=` always true), even when the value is `NaN`. Use `double.IsNaN(x)` or `float.IsNaN(x)`. |
| `no-new-guid` | `new Guid()` is `Guid.Empty`, not a new identifier. Use `Guid.NewGuid()` for a new one, or `Guid.Empty` if the empty value is meant. |
| `prefer-char-overload` | Pass a `char`, not a one-character string: the `char` overload is faster and always ordinal, while `StartsWith`, `EndsWith` and `IndexOf` with a string compare in the current culture. |
| `prefer-range` | This method has an overload that takes a `ReadOnlySpan<char>`: pass `AsSpan(...)` instead of allocating a substring. |
| `prefer-string-create` | Do not format through `FormattableString`: it allocates the format object and boxes every argument. Use `string.Create` with the culture instead. |
| `regular-number-pattern` | Group digits in threes: separators in irregular places (`1_00_000`) make the number easy to misread. |
| `safe-cast` | This conversion can never succeed: no value of the source type can be of the target type. Fix the types or remove the conversion. |

The `no-nan-compare` message is the one plan 34 gives `float-equality`'s NaN branch, so the moved Findings read the
same.

## Decisions

D-numbers are plan 24's, kept so references from other plans resolve.

Resolved:

- **As planned** (user, revival review 2026-12-05): `no-duplicate-cast`, `no-nan-compare`, `prefer-char-overload`,
  `prefer-string-create`.
- **Narrowed or widened** (user, revival review 2026-12-05): `indexof-not-positive` is a Symbol row over the BCL
  `IndexOf` only (string, `List<T>`, arrays, spans), mirrored forms too, and its message says to write "not at the
  start" explicitly; `no-new-guid` covers `new Guid()` and target-typed `new()`, not `default(Guid)`; `prefer-range`
  has CA1846 semantics with the message "pass `AsSpan(...)` instead of allocating a substring" (the write-up's open
  question); `regular-number-pattern` checks decimal literals only, groups after the first 3 wide; `safe-cast` covers
  impossible casts/`as` via `object` or generics plus `Cast<T>()`/`OfType<T>()` (the write-up's "v2?").
- **S-sized Checks first** (plan 01 D9).

Agreed with the recommendation (user, 2026-12-08):

- **D1. One plan or two:** plan 24 is split into plan 24a (the clock and regex, 7 Checks) and this plan (casts,
  numbers and strings, 9 Checks), 24b after 24a for the framework gate.
- **D4. Target-framework gate** (decided in plan 24a): every target must have the suggested API.
  `prefer-char-overload` (per method) needs .NET Core 2.1+/.NET Standard 2.1, `prefer-range` .NET Core 3.0+,
  `prefer-string-create` .NET 6+.
- **D8. `no-nan-compare` and `float-equality`:** `no-nan-compare` takes over `float-equality`'s NaN branch (plan 34)
  and adds the relational operators; `float-equality` then skips a comparison with a NaN operand, whose "tolerance"
  advice is wrong there. Plan 34 D8 (agreed) has `float-equality` report NaN `==`/`!=` with the NaN message and an
  `IsNaN` replacement until this row lands, so a NaN comparison is never unreported between plans.
- **D9. A first group wider than 3 (`1000_000`):** reported; `digit-separator` never will, since the literal has a
  `_`. Grouped dates (`2024_12_31`) are reported too; a suppression comment covers them.
- **D10. Named one-character constants:** `prefer-char-overload` takes any constant string of length 1, replacement
  only for literals (qlcheck's own `magic-literal` moves literals into consts).
- **D11. `Cast<T>`/`OfType<T>` and CA2021:** the SDK reports this half as a build warning by default (checked:
  `new List<int>().Cast<long>()` gives CA2021). Kept, with CA2021's compatibility rules: qlcheck surfaces no CA
  warnings, and the review asked for it. The overlap with `no-explicit-foreach-cast` is accepted (a different fix).
- **D12. `no-duplicate-cast` scope:** the `if`/`&&`/`?:`/`as` shapes in design 2; not `if (E is not T) return;`
  followed by `(T)E`, which needs "the rest of the block after an exit".
- **D18. Generated and test code:** all rows skip `GeneratedFiles.IsGenerated` files and include test files (as plans
  19 and 21).

## Implementation steps (one commit each, test-first)

1. **`no-nan-compare`.** Red: the shapes plan 34 step 3 gave `float-equality` (`x == double.NaN` with
   `double.IsNaN(x)`, `x != double.NaN` with `!double.IsNaN(x)`, `f == float.NaN` with `float.IsNaN(f)`, `x == Missing`
   with `const double Missing = double.NaN`, `double.NaN == x`; `double.NaN == double.NaN` with no replacement) are
   reported by `no-nan-compare` with the same message and replacements, and `x < double.NaN`, `float.NaN >= f`,
   `x > 0.0 / 0.0` without one; `x is double.NaN`, `x.Equals(double.NaN)`, `double.IsNaN(x)` not; `float-equality`
   reports none of them but still `x == 0.1` with the tolerance detail (D8). Green: the NaN branch moved from
   `EqualityPatterns.FloatEquality` into the pattern, Symbol row, message, fixtures, counts +1.
2. **`no-new-guid`.** Red: `new Guid()`, `Guid g = new();` reported; `default(Guid)`, `Guid.Empty`,
   `new Guid(bytes)`, a user type named `Guid` not. Green: pattern, Symbol row, fixtures, counts +1.
3. **`regular-number-pattern`.** Red: `1_00_000`, `1_0000`, `1000_000` (D9), `1__000`, `10_00.5`, `1_00_000L` reported
   with the regrouped replacement; `100_000`, `1_000_000.000_1`, `0xFF_FF`, `0b1010_1`, `1000` not. Green: pattern,
   Syntax row, fixtures, counts +1.
4. **`indexof-not-positive`.** Red: `s.IndexOf("a") > 0`, `list.IndexOf(x) >= 1`, `0 < Array.IndexOf(a, x)`,
   `1 <= span.IndexOf('a')` reported; `>= 0`, `> -1`, `> 1`, a stored index, `LastIndexOf`, a user `IndexOf` not.
   Green: pattern, Symbol row, fixtures, counts +1.
5. **`prefer-string-create`.** Red: `FormattableString.Invariant($"{x}")`, `((FormattableString)$"{x}").ToString(c)`
   and `FormattableString.CurrentCulture($"{x}")` reported with their details; a `FormattableString` variable argument,
   a `net48` project not. Green: pattern, Symbol row, fixtures, counts +1.
6. **`prefer-char-overload`.** Red: `StartsWith("/")`, `EndsWith("\n")`, `Contains(Slash)` (a const), `Split(",")`,
   `IndexOf("x")` reported, replacement only for literals; `StartsWith("ab")`, `StartsWith("/", Ordinal)`,
   a surrogate pair, `StartsWith("/")` in a `netstandard2.0` project not; `IndexOf("x")` there is. Green: pattern,
   Symbol row, fixtures, counts +1.
7. **`no-duplicate-cast`.** Red: `if (s is Circle) ((Circle)s).R`, `o is int && (int)o > 0`, `x is T ? ((T)x).P : 0`,
   `var c = s as Circle; ... (Circle)s` reported; `is Circle c`, a write to `s` between, another type, an unstable
   `Get() is T`, the early-return form (D12) not. Green: pattern, Symbol row, fixtures, counts +1.
8. **`prefer-range`.** Red: `int.Parse(t.Substring(3))`, `sb.Append(t.Substring(1, 2))` reported with
   `t.AsSpan(...)`; `var x = t.Substring(3)`, a method with no span overload, a constructor argument, a `netcoreapp2.1`
   project not. Green: pattern, Symbol row, fixtures, counts +1.
9. **`safe-cast`.** Red: `(string)(object)disposable` where the source is a sealed unrelated class, `(long)(object)n`
   for `int n`, `t as string` for `T : struct`, `ints.Cast<long>()`, `ints.OfType<string>()` reported with their
   details; `(int)(object)myEnum`, `(int?)(object)n`, `(Stream)(object)disposable`, `obj as string`, `Cast<object>()`,
   an unconstrained `T`, an `ArrayList.Cast<T>()` not. Green: pattern, Symbol row, fixtures, counts +1.
10. **Self-scan and docs.** `./run .`, expected 0. README counts +9 (Syntax +1, Symbol +8); the nine section headings
    in `01-placeholders/expressions.md` get "- revived by plan 24b"; plans index row; plan done.
