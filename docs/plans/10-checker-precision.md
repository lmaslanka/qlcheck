# Plan 10: checker precision, round 2

Status: Done 2026-11-03 (agreed 2026-11-03) · Depends on: 09

## Progress

- **Done** (2026-11-03, branch `checker-precision`): steps 1-7. Catalog counts unchanged.
- **Changes from the design:**
  - The new code lives in its own files, `CommentedCodePattern.cs`, `TestAssertionPattern.cs` and
    `PreferLinqPattern.cs`, rather than growing `Patterns.cs` and `StylePatterns.cs`, which are already over the file
    length limit. `FileFacts.IsCodeComment`, `Patterns.TestAssert` and `StylePatterns.ForeachAdd` are gone.
  - `magic-literal-shared`: measuring the self-scan showed distinct-value counts alone cannot separate sinks from
    concepts: `Assert.Equal<T>`'s `expected` received only 4 distinct values (2, 3, 4, ...) and `Diagnostic.Id` 3. So a
    parameter typed by a type parameter is no target at all, and the threshold is 5, not 8. Above 5 sat
    `Assert.Equal(string, string)` (23), `Directory.CreateTempSubdirectory` (18), `Path.Combine` (13) and
    `JsonElement.GetProperty` (6); at or below it, `ConfigText.PositionOf` (4) and `Diagnostic.Id` (3).
  - `test-has-assertion`: the architecture tests assert through `Baseline.Check`, which fails by
    `throw new XunitException(...)`, not by calling `Assert`. Throwing an exception from `Xunit.Sdk`, `NUnit.Framework`
    or MSTest's namespace now counts. A call that binds *outside* the compilation also counts when named like an
    assertion, as an unresolved call does.
  - `prefer-linq`: a fresh empty local comes before a bulk add (`ToList()` beats `AddRange` into an empty list). A long
    or multi-line element is shown as `Select(...)`. The message now reads "A loop that only adds items should be one
    bulk add or a collection built from its source."
  - `disposable-pattern`: 3 of the 5 self-scan Findings were on *unsealed* test classes, which the rule rightly
    reports; step 7 sealed `QlcheckAppTests`, `IgnoreTreeTests` and `DisableFilesTests`.
- **Self-scan:** 447 → 392. Removed: 5 `disposable-pattern`, 9 `test-has-assertion`, 38 `magic-literal-shared`,
  `no-nested-generic-signature` `MetricScores.cs:140`, and `prefer-linq` on `CoverageRunner.cs:258` and
  `TestGit.cs:31`. Changed: the other 3 `prefer-linq` now give `UnionWith`/`AddRange` advice. Left for plan 13: those
  3 `prefer-linq` and 6 `magic-literal-shared` Findings, all valid.

## Goal

Plan 09 recorded checker bugs it noticed but did not fix ("Noticed in passing"), and its review of `output.txt` marked
some Findings weak. Each comes from a row that guesses from text where the compiler could answer, or that ignores a
case its own rule exempts. The self-scan shows them:

- `commented-code` treats prose containing `;` and the letters `if`, `class` or `return` as code. Plan 09 reworded two
  of its own comments to get past it.
- `disposable-pattern` asks sealed classes with no finalizer to call `GC.SuppressFinalize` (5 Findings on test
  classes). It skips expression-bodied `Dispose()` and reports `Dispose(bool)`.
- `magic-literal-shared` tells code to use another class's `private const` (for example `2` →
  `ArchitectureEngineTests.TwoReferences`), which cannot compile. It also treats `Assert.Equal`'s `expected` and
  `Path.Combine`'s `path2` as one concept (most of its 44 Findings).
- `test-has-assertion` reports 9 architecture tests that assert through a helper (`Baseline.Check(...)`), because it
  only searches the test body's text for `Assert` and `Verify`.
- `no-nested-generic-signature` reports a private helper (`MetricScores.cs:140`); it ignores visibility, like the rows
  plan 08 fixed.
- `prefer-linq` says "use LINQ" for `foreach (var x in xs) set.Add(x)`, where the fix is `UnionWith`, and for
  `ProcessStartInfo.ArgumentList`, where neither LINQ nor a bulk add exists.

Acceptance:
- `// Keep the modifier; if it is specific, return early.` gives no `commented-code`; `// var x = Load(path);` and a
  run of `//` lines holding a commented-out method give one Finding each.
- A sealed `IDisposable` class without a finalizer gives no `disposable-pattern`; an unsealed one without
  `SuppressFinalize` in `Dispose()` gives one, also when `Dispose()` is expression-bodied; `Dispose(bool)` is never
  reported.
- `magic-literal-shared` never names a const that is inaccessible at the use site, and stays silent for a target that
  receives many different literal values.
- A `[Fact]` whose only statement calls a source method that calls `Assert.Equal` gives no `test-has-assertion`; a
  `[Fact]` that only calls `Console.WriteLine` gives one.
- `no-nested-generic-signature` reports only methods visible outside the assembly.
- `prefer-linq` suggests `AddRange`/`UnionWith` when the target has it, suggests building the collection from the
  source when the target is a fresh empty local, and is silent otherwise.
- Self-scan: the 5 `disposable-pattern`, 9 `test-has-assertion`, `MetricScores.cs:140` and the inaccessible-const
  `magic-literal-shared` Findings are gone.

## Current state

- **`commented-code`:** `Patterns.Commented` → `ReportComments(ctx, id, FileFacts.IsCodeComment)`. `IsCodeComment`
  (`Queries/FileFacts.cs:19`) is `text.Contains(';') && HasKeyword(text)`, and `HasKeyword` uses substring matches
  for `return`, `class` and `if`. Each comment trivia is judged alone, so a commented-out method spread over several
  `//` lines is judged line by line.
- **`disposable-pattern`:** `ResourcePatterns.DisposablePattern` (`ResourcePatterns.cs:187`). Candidates come from
  `IsDisposeMethodOnDisposableType`: any method named `Dispose` with a block body, in a class that implements
  `IDisposable`. That reports `Dispose(bool)`, skips `void Dispose() => ...` and ignores `sealed`. The message
  (S3881, "`IDisposable` should be implemented correctly") and CA1816 both exempt sealed types without a finalizer.
- **`magic-literal-shared`:** `MagicLiteralSharedPattern.Apply` (compilation row). When an existing const has the same
  (target, value) key it reports `ExistingMessage` whether or not `use.Model.IsAccessible(position, constant)`; only the
  replacement is dropped. Targets are keyed by `LiteralContext.TargetOf`, so every `Assert.Equal<T>(T, T)` `expected`
  argument in the compilation shares one key.
- **`test-has-assertion`:** `Patterns.TestAssert` → `MissingAssert` (`Patterns.cs:1040`): a `[Fact]`/`[Test]`
  method whose body text contains neither `Assert` nor `Verify`. No calls are resolved.
- **`no-nested-generic-signature`:** `Patterns.NestedGenericSignature` (`Patterns.cs:292`) reports every method; the
  helper `Symbols.IsVisibleOutsideAssembly(ctx, declaration)` from plan 08 is not used.
- **`prefer-linq`:** `StylePatterns.ForeachAdd` → `OnlyAdds` (narrowed in plan 09 to a single `Add` expression
  statement). The detail is always the row's message.

## Design

### 1. `commented-code` parses the comment

- **Blocks:** adjacent `//` comments (not `///`) on consecutive lines, at the same column, form one block; each
  `/* */` comment is a block of its own. The comment markers are stripped.
- **Code test:** parse the block's text as a script (`SourceCodeKind.Script`, so statements and members parse at the
  top level). It is code when the parse has no errors and the text contains a `;`, `{` or `}` token. Prose almost
  never parses: `Keep the modifier; if it is specific, return early.` fails at `the`.
- **One Finding per block**, at its first comment. Today a commented-out method of five lines can give up to five.
- `FileFacts.IsCodeComment` goes; `IsEmptyComment` and `ReportComments`' other users do not change.

### 2. `disposable-pattern` follows the dispose pattern's exemptions

- Candidates: a parameterless `Dispose()` that implements `IDisposable.Dispose` (resolved with the model), with a
  block or an expression body.
- Skipped: the type is `sealed` and declares no finalizer. `Dispose(bool)` is not a candidate.
- The `SuppressFinalize` search reads the expression body too.

### 3. `magic-literal-shared` suggests only usable consts, and skips generic sinks

- **Accessible only:** when the const is not accessible at the use, the use is treated as if no const existed (it may
  still count towards "used in N files").
- **Generic sinks:** a target that receives more than `Thresholds.SharedLiteralSinkValues` distinct literal values in
  the compilation is not a single concept (`Assert.Equal`'s `expected`, `Path.Combine`'s `path2`,
  `File.WriteAllText`'s `contents`). Uses of such a target are skipped. The threshold starts at 8 and is set in step 3
  from the self-scan's distribution, recorded in Progress.
- `magic-literal` (the single-file row) does not change.

### 4. `test-has-assertion` resolves calls

A test asserts when its body contains:

- **A framework assertion:** a call whose method resolves to a type in a known test or mocking library: `Xunit.Assert`,
  `NUnit.Framework.Assert` and its `*Assert` siblings, `Microsoft.VisualStudio.TestTools.UnitTesting.Assert` and its
  siblings, FluentAssertions (`Should()`), Shouldly (`Should*` extension methods), Moq's `Verify*` and NSubstitute's
  `Received*`.
- **A helper that asserts:** a call to a method declared in source in this compilation whose body asserts by the same
  rule. Helpers are followed transitively up to depth 3, with cycles cut.
- **An unresolved call** named `Assert*`, `Verify*` or `Should*`: when the model cannot bind it, the row assumes it
  asserts. Staying silent is the safe direction (ADR 0003).

The row moves from text to the model; it stays `CheckClass.Syntax` and keeps reading `ctx.Model`, like other syntax
rows.

### 5. `no-nested-generic-signature` checks visibility

Match the shape first, then report only when `Symbols.IsVisibleOutsideAssembly(ctx, method)`, as plan 08 did for
`no-list-in-public-api`.

### 6. `prefer-linq` gives a fix that exists

For a loop that only adds to a collection (`target.Add(e)`, where `e` is the loop variable or an expression of it):

- **The target has a bulk add** (`AddRange(IEnumerable<T>)` or `UnionWith(IEnumerable<T>)`, resolved on its type):
  report with the detail "Use `target.AddRange(source)`" (or `UnionWith`). When `e` is not the loop variable itself,
  the detail reads "`target.AddRange(source.Select(x => e))`".
- **The target is a local initialised to an empty collection** (`new List<T>()`, `new()`, `[]`) in the statement
  directly before the loop: report with the detail "Initialise the local from the source (`source.ToList()`,
  `ToHashSet()` or `[.. source]`)".
- **Otherwise:** no Finding. Adding to an existing collection without a bulk add has no LINQ equivalent.

## Implementation steps (test-first, one commit each)

1. **`commented-code`.** Red, `PatternsTests.cs`: prose with `;` and `if` gives nothing; `// var x = Load(path);`
   gives one; a commented-out method over five `//` lines gives one; two separate blocks give two; `/// <summary>`
   gives nothing. Green: blocks and the parse; delete `FileFacts.IsCodeComment`. Update the fixture if needed.
2. **`disposable-pattern`.** Red, `ResourcePatternsTests.cs`: the acceptance cases above. Green: candidates and
   exemptions.
3. **`magic-literal-shared`.** Red, `MagicLiteralSharedPatternTests.cs`: a private const in another class is never
   named; a target fed 9 distinct values is skipped; a target fed 2 values in 2 files still reports. Green: both rules,
   then measure the self-scan's per-target distinct-value counts and set the threshold.
4. **`test-has-assertion`.** Red, `PatternsTests.cs`: framework assertion, helper one and three levels deep, recursive
   helper, unresolved `AssertValid()`, and a test that only writes output. Green: the resolver.
5. **`no-nested-generic-signature`.** Red: a private method and a public method of an internal class give nothing; a
   public method of a public class gives one. Green: the visibility test. Make the fixture's bad case a `public class`.
6. **`prefer-linq`.** Red, `StylePatternsTests.cs`: `List<T>` target → `AddRange`; `HashSet<T>` → `UnionWith`;
   transformed element → `AddRange(source.Select(...))`; fresh empty local → initialise from the source;
   `ProcessStartInfo.ArgumentList` → nothing. Green: the three cases.
7. **Self-scan.** Run `./run .` and diff against the 447 baseline. Expect the Findings named in Acceptance to go, and
   `prefer-linq`'s details to change. Explain any Finding that appears. Record the count in Progress.

## Files touched

- Catalog: `Patterns.cs`, `Queries/FileFacts.cs`, `ResourcePatterns.cs`, `MagicLiteralSharedPattern.cs`,
  `Thresholds.cs`, `StylePatterns.cs`
- Tests: `PatternsTests.cs`, `ResourcePatternsTests.cs`, `MagicLiteralSharedPatternTests.cs`, `StylePatternsTests.cs`,
  `fixtures.json`
- Docs: this plan, `docs/plans/README.md`

## ADR needed?

No. Each change narrows a row towards its own message; none is hard to reverse.

## Risks

- **`commented-code` may miss short code fragments** that do not parse alone, such as `foo(bar,` split across lines.
  Joining adjacent lines covers most of them; missing a fragment is the safe direction.
- **Script parsing accepts some prose**, such as `Done;`. That is rare, and a Finding there is still arguable.
- **The sink threshold is a tuning value.** A real concept fed by many values in a large compilation (an enum-like
  `Status` string) could be skipped. The threshold is recorded and has a test at its boundary.
- **The list of assertion libraries is closed.** A project using another library gets the unresolved-name fallback, or
  a Finding when the call binds to an unknown type. The list lives in one place.

## Effort

About 2 days: `commented-code` ½ day, `test-has-assertion` ½ day, the other four ½ day each at most.

## Decisions (resolved)

- **D1. `commented-code` parses the comment** as C# script and reports blocks that parse cleanly with at least one
  `;`, `{` or `}`, rather than refining the keyword test.
- **D2. `magic-literal-shared` suggests only accessible consts and skips generic sinks**, rather than only the
  accessibility fix.
- **D3. `test-has-assertion` follows helpers** in the same compilation, rather than guessing from method names. An
  unresolved call named like an assertion counts.
- **D4. `disposable-pattern`, `no-nested-generic-signature` and `prefer-linq`** follow their own rules (sealed-type
  exemption, plan 08's visibility, a fix that exists), so they need no separate decision.
