# Plan 14: checker precision on test code

Status: Done 2026-11-14 (agreed 2026-11-14) · Depends on: 13

## Progress

- **Step 1, `dispose-created`** (2026-11-14, branch `self-scan-cleanup`): 167 → 100, no `dispose-created` left.
  `ReleasesNothing` compares the resolved type's full name with `StringWriter`, `StringReader` and `MemoryStream`;
  the by-name `MemoryStream` match is gone. The catalog fixture uses a `FileStream` and compiles, so its line left
  `FixturesCompile.txt`.
- **Step 2, braces:** 100 → 72. `HasBraceLiteral` skips a `+` chain or `string.Concat` call with a brace-bearing
  string literal part. This also cleared the `SymbolPatternsTests` join, whose literal holds C# source. Change from
  the design: no literal with braces reaches `TryInterpolation` any more, so its `{{`/`}}` escaping was dead code and
  is removed, and `Escapes_special_characters_in_the_suggested_replacement` no longer puts braces in its literal.
- **Step 3, nothing to interpolate:** 72 → 71, no `string-concat` left. `HasValuePart` requires a part that is
  neither a string literal nor an interpolated string. `Reports_concatenation_with_an_interpolated_segment_without_a_replacement`
  now joins `$"x{a}"` to a parameter rather than to a literal, which is no longer reported.
- **Step 4, `magic-literal`:** 71 → 4, as estimated. Literals group by kind, value and enclosing test method (or
  none); the first argument of `Assert.X(...)` is not counted; messages say "in this test" or "in this file" through
  `MagicLiteralPattern.Scope`. The `Assert` skip is in `MagicLiteralPattern` only, since `LiteralContext.IsCandidate`
  is shared with `magic-literal-shared`.
- **Step 5, result:** 4 → 0. `WalkContextTests` names the id it stores and looks up in a local const; `CatalogTests`
  names `CatalogFolder`, shared by the source folder and the test folder that mirrors it. `./run .` reports no
  Findings and exits 0. Tests: 1,942 unit (1,922 before the plan) and 9 architecture.

## Goal

Plan 13's triage left 167 self-scan Findings, all in `tests/`, and traced them to four checker changes (plan 13,
"Plan 14 candidates"). This plan makes those changes, so the self-scan reports what is worth fixing:

1. `dispose-created` stops reporting `StringWriter`, `StringReader` and `MemoryStream`, whose `Dispose` releases
   nothing (67 Findings).
2. `string-concat` stops suggesting interpolation when a literal part contains `{` or `}` (27).
3. `string-concat` stops reporting concatenations with no value to interpolate (2).
4. `magic-literal` counts a literal's uses per test method inside test methods, and skips the expected value passed to
   `Assert.*` (69).

Acceptance:
- Each change has red-first tests, and the rows' catalog fixtures and guards stay green.
- The `dispose-created` fixture compiles, and its line is gone from `Baseline/FixturesCompile.txt`.
- The self-scan has 0 Findings, or each one left is listed in Progress with a reason.
- The self-scan count after the plan is recorded in Progress and in `docs/plans/README.md`.

## Current state

Counts are from the 167-Finding self-scan at the end of plan 13 (2026-11-14).

### `dispose-created` (67)

`Patterns.DisposeCreated` reports an `ObjectCreationExpression` when `IsCreatedDisposable` holds and the object is
neither in a `using` nor handed on (`EscapesOwnership`):

```csharp
private static bool IsCreatedDisposable(WalkContext ctx, SyntaxNode node) =>
    Symbols.IsDisposable(ctx, node) || Names.Creation(node) == MemoryStreamName;
```

All 67 Findings are `StringWriter`s handed to `QlcheckApp.Run`, `ReportWriter.Write` and similar. A `StringWriter`
is disposable only because `TextWriter` is; its `Dispose` marks it closed and releases nothing. `StringReader` and
`MemoryStream` are the same.

The by-name `MemoryStream` match arrived with the row (`7aed340`), together with a catalog fixture that writes
`new MemoryStream()` without `using System.IO`. That fixture does not compile (`dispose-created` is listed in
`Baseline/FixturesCompile.txt`), so `Symbols.IsDisposable` cannot resolve the type, and the by-name match is what makes
its bad case fire. It is a workaround for the fixture, not a decision that a `MemoryStream` must be disposed. Plan 13
read it as a deliberate choice; this corrects that.

The two `DisposeCreated` tests in `PatternsTests` use `MemoryStream` as their example of a disposable.

### `string-concat` (29)

`StringConcatPattern` reports the outermost `+` chain with a string operand, and `string.Concat` calls, and suggests
an interpolated string built by `TryInterpolation`, which escapes `{` and `}` as `{{` and `}}`.

- 27 Findings add a fixture const to a literal of C# source, as in
  `LoggerInterface + "\nclass C { void M(ILogger logger) { } }"` (`LogPatternsTests` 21, `ResourcePatternsTests` 6).
  The suggestion doubles every brace, which is harder to read than the concatenation. The same holds in production
  code for JSON or format templates built by concatenation.
- 2 Findings only split a long literal over two lines: `"using System.Linq; " + "class C { }"`
  (`SymbolPatternsTests`) and `"var creds = ...; " + $"// qlcheck-ignore: ... {today}\n"` (`SuppressionsTests`).
  No operand is a value to put in an interpolation hole.

### `magic-literal` (71)

`MagicLiteralPattern` groups every candidate literal in a file by kind and value and reports each group of two or more
(`Thresholds.MagicLiteralRepeats`). The message says "is used N times in this file". Literals inside attributes, enum
members and const declarations are already skipped (`LiteralContext.IsIgnoredContext`).

Of the 71 Findings, 69 are test inputs and expected values repeated across independent tests: `Expression("1")` as
the "not a match" input in eight `NamesTests` tests, `Assert.Equal("int", ...)`, `Assert.Equal(2, ...)` counts, the
argument under test in `CreateMatchTests`, `InvokeMatchTests` and `RowTests`. A shared const would tie together tests
that should each read on their own. The other 2 are `"Catalog"` in `CatalogTests.EngineDir` and `CatalogDir`.

## Design

### 1. `dispose-created`: types whose `Dispose` releases nothing

```csharp
private static readonly HashSet<string> NothingToRelease = new(StringComparer.Ordinal)
{
    "System.IO.StringWriter", "System.IO.StringReader", "System.IO.MemoryStream",
};

private static bool IsCreatedDisposable(WalkContext ctx, SyntaxNode node) =>
    Symbols.IsDisposable(ctx, node) && !ReleasesNothing(ctx, node);
```

- `ReleasesNothing` resolves the created type and compares its full name (namespace and name) with the set. Only the
  exact types are skipped: a type derived from one of them may hold resources of its own.
- The by-name `MemoryStream` match is removed, so an unresolved type is never reported by name. That is the same rule
  as every other disposable.
- The fixture's bad case becomes `new FileStream("data.bin", FileMode.Open)` with `using System.IO;`, and its good case
  the same in a `using`. Both compile, so `dispose-created` leaves `Baseline/FixturesCompile.txt`, which is
  shrink-only.

### 2. `string-concat`: literal parts with braces

`IsConcatCandidate` and `IsConcatCallCandidate` skip the expression when any string-literal part (after `Flatten`, or
any argument of `string.Concat`) contains `{` or `}`. Only literal parts count: an interpolated part already has holes.
`TryInterpolation` keeps its brace escaping for code paths it still reaches, and the row's message does not change.

A raw interpolated string (`$$"""..."""`) would avoid the escaping, but it reads well only for multi-line text and
changes the string's layout. Skipping is the smaller, predictable rule (D3).

### 3. `string-concat`: nothing to interpolate

The same two predicates also require at least one part that is neither a string literal nor an interpolated string.
`"a" + "b"`, `"a" + $"b{x}"` and `string.Concat("a", "b")` are no longer reported; `"a" + name` still is. A
concatenation of literals only is a line break in the source, and the compiler joins it anyway.

### 4. `magic-literal`: per test method in test methods

- **Test method:** a method with an attribute whose name, without an `Attribute` suffix, is in
  `TestMethods.AttributeNames` (`Fact`, `Theory`, `Test`, `TestCase`, `TestMethod`, `DataTestMethod`). This is
  syntax only, since the row is `CheckClass.Syntax`, through `Names.Attribute`.
- **Grouping:** the key becomes `(kind, value, enclosing test method or none)`. A literal inside a test method counts
  only with the same literal in the same test method; every other literal in the file still counts per file, as
  today. Local functions and lambdas count with their enclosing test method.
- **Expected values:** the first argument of a call whose receiver is the simple name `Assert` (`Assert.Equal`,
  `Assert.Contains`, NUnit and MSTest `Assert.AreEqual`) is not counted, anywhere in the file. It is the
  specification the test checks, not a value to name.
- **Message:** a group inside a test method says "in this test" instead of "in this file":
  `NumberMessage(literal, count, scope)` and `StringMessage(literal, count, scope)`, with the scope as an enum, not a
  free string.
- **Cost, accepted (D2):** repeats that span several tests are no longer reported. Of the 38 real repeats plan 13
  fixed, only 6 would still be caught: those outside test methods (`Baseline.cs`, a `CatalogTests` helper) or inside
  one test. Check ids, paths and git commands repeated across tests (`"magic-literal"`, `"src/App.cs"`, `"Usage:"`)
  would not. `magic-literal-shared` still reports a literal that repeats an existing const where it can tell.

An estimate from the plan 13 scan (line-based, so approximate): 71 → 4 Findings. The 4 are `"Catalog"` ×2 in
`CatalogTests` helpers and `"id"` ×2 in one `WalkContextTests` test.

## Implementation steps (one commit each, test-first)

1. **`dispose-created`.** Red in `PatternsTests`: `StringWriter`, `StringReader` and `MemoryStream` are not reported;
   a `FileStream` is; a type derived from `MemoryStream` is; an unresolved `new MemoryStream()` without
   `using System.IO` is not. Move the two existing `DisposeCreated` tests to `FileStream`. Green: `ReleasesNothing`,
   drop `MemoryStreamName`. Fix the fixture, delete its `FixturesCompile.txt` line.
2. **`string-concat`, braces.** Red in `StringConcatPatternTests`: `Fixture + "class C { }"` and
   `string.Concat(x, "{ }")` are not reported, and `"Hello " + name` still is. Green: the brace test in both
   predicates.
3. **`string-concat`, nothing to interpolate.** Red: `"a" + "b"`, `"a" + $"b{x}"` and `string.Concat("a", "b")` are
   not reported; `"a" + name + "b"` still is. Green: the non-string operand test.
4. **`magic-literal`.** Red in `MagicLiteralPatternTests`: one literal in each of two `[Fact]` methods is not reported;
   twice in one `[Fact]` is, saying "in this test"; twice in one `[Theory]` is; twice across two ordinary methods still
   is, saying "in this file"; `Assert.Equal("x", a); Assert.Equal("x", b);` is not; `Assert.Equal(y, "x")` twice is.
   Green: the grouping key, the `Assert` skip and the scoped messages.
5. **Self-scan and leftovers.** Run `./run .`; fix or suppress what is left (the estimate says `"Catalog"` ×2 and
   `"id"` ×2), record the count in Progress and in `docs/plans/README.md`, and mark the plan done.

## Files touched

- `src/Qlcheck/Languages/CSharp/Catalog`: `Patterns.cs` (`IsCreatedDisposable`), `StringConcatPattern.cs`,
  `MagicLiteralPattern.cs`, possibly `Queries/LiteralContext.cs` or a small helper for the test-method and `Assert`
  tests
- `tests/Qlcheck.Tests/Catalog`: `PatternsTests.cs`, `StringConcatPatternTests.cs`, `MagicLiteralPatternTests.cs`,
  `fixtures.json`, `Baseline/FixturesCompile.txt`; whatever the step 5 leftovers touch
- Docs: this plan, `docs/plans/README.md`

## ADR needed?

No. These narrow three existing rows; none changes how Checks are found, run or configured.

## Risks

- **`magic-literal` gets quieter in tests than plan 13 assumed.** Repeated ids and paths across tests go unreported
  (design 4). Accepted (D2); a later plan can catch values that name a domain concept, such as check ids, if it
  matters.
- **The brace skip hides real cases in production code**, for example JSON built by concatenation. Those are better as
  a serializer call or a raw string than as an interpolation, which the row cannot suggest well either.
- **Matching types by full name** misses a `StringWriter` the compiler cannot resolve. It is then not reported at all,
  the same as any other unresolved disposable.

## Effort

About 1 day: `dispose-created` 2 hours, `string-concat` 2 hours, `magic-literal` half a day, self-scan an hour.

## Decisions (resolved)

- **D1. `dispose-created` skips `StringWriter`, `StringReader` and `MemoryStream`** by resolved type, and the by-name
  `MemoryStream` match goes. It was there only so the uncompiled fixture fired.
- **D2. `magic-literal` counts per test method inside test methods** and skips `Assert.*` expected values, accepting
  that repeats across tests go unreported. Chosen over per-file counting with only the `Assert` skip (71 → 43 left,
  28 of 38 real repeats caught), a `tests/.qlcheck_disable` entry (none caught), and no change.
- **D3. `string-concat` skips brace-bearing literals** instead of suggesting a raw interpolated string.
