# Plan 13: self-scan cleanup

Status: Done 2026-11-14 (agreed 2026-11-03) · Depends on: 10, 11, 12

## Progress

- **Step 1, baseline** (2026-11-14, branch `self-scan-cleanup`): 381 Findings after plans 10–12, the count plan 12
  recorded. `magic-literal` 120, `unchanged-is-const` 95, `dispose-created` 68, `string-concat` 36; the other 62 are
  in the tables below, re-mapped to their current lines. Plans 10–12 removed nothing from the tables; new since the
  plan was written: `prefer-linq` at `CheckRunTests.cs:172` and the six `magic-literal-shared` sites.
- **Step 2, mechanical fixes:** 381 → 365. Nine unused usings removed (the test ones repeated a `global using`;
  `global using Qlcheck;` was redundant inside `namespace Qlcheck.Tests`), the nested ternary and the `switch` statement
  became switch expressions, `CSharpFile` moved to its own file, `Baseline.DumpDirectoryVariable` became private and
  `MatchFixtures`' members internal.
- **Step 3, complexity and function length:** 365 → 358. `UrlSinks` became one method per kind of sink (calls,
  `HttpRequestMessage` creations, `RequestUri` assignments). `ListInPublicApi`, `EscapesOwnership` and
  `LiteralNeverWritten` each lost a predicate to a helper; `CheckDiscoveryTests` became a theory; the SSRF regression
  test became three tests over two shared sources.
- **Step 4, duplication:** 358 → 337. `MetricMatch`'s per-node metrics share one `ReportOver(nodes, score,
  threshold)`, which also absorbed `ReportTypeArity`/`ReportMethodArity`; `InvokeMatch.Report` and `MemberMatch.Report`
  delegate to a new `NamedNodeMatch`; `NoBlockingAsyncFunction` and `ReportHashAlgorithmComputeHash` share
  `ReportCallsOnReceiver`, kept apart from `ReportCallsNamed` because it matches the receiver's type, not the resolved
  method's. Tests: `CatalogTests` uses `RepoPaths.Root`, the two coverage-snippet tests became one theory and
  `DisableFilesTests` gained `LoadPair`. Five large-group Findings went with the merged code (`magic-literal`,
  `unchanged-is-const` 2 each, `dispose-created` 1).
- **Step 5, file length:** 337 → 334, no file over 1,000 lines. `Patterns.cs` 1,118 → 822 (`ExceptionPatterns`,
  `TestPatterns`), `SymbolPatterns.cs` 1,062 → 675 (`LogPatterns`, `AssertPatterns`), and `PatternsTests.cs`
  1,963 → 370, its tests moved to one file per class under test (`SymbolPatternsTests`, `ExceptionPatternsTests`,
  `LogPatternsTests`, `AssertPatternsTests`, `TestPatternsTests`, and the existing `ResourcePatternsTests`). Shared
  helpers the splits needed: `KindMatch.Where` (replacing the identical private `Report(kind, match)` in `Patterns` and
  `StylePatterns`), `Shapes.HasAttribute`, `Symbols.IsCallNamed` and `TestPatterns.HasTestAttribute`. The line
  references in the dated `docs/fixes/` notes were already stale and are left as written.
- **Step 6, user cache folder:** 334 → 329, no `no-public-temp-file` left. `UserCache` (next to its only user, in
  `Checks/Coverage`) has `Folder(name)`, which only computes the path, and `Create(folder)`; `Root` takes the platform,
  the environment and the home folder, so `UserCacheTests` covers Linux, macOS and Windows without touching the real
  cache. The plan's `UserCache.Directory` is named `Folder`, since `Directory` would hide `System.IO.Directory` in the
  class. The red test found that `Directory.CreateDirectory(path, mode)` gives the mode to the last folder only, so
  `Create` makes each missing folder itself. The cache and coverlet's output now live in `<user cache>/coverage`;
  `CoverageMapTests` uses a made-up absolute folder. The old `/tmp/qlcheck-coverage` is no longer used and nothing
  deletes it.
- **Step 7, suppressions:** 329 → 323. `no-path-resolution` ×3 and `no-blocking-async` ×2 carry
  `qlcheck-ignore: <id> checked-on:2026-11-14` on the line above, with the reason in a comment above that, so they come
  back for review on 2027-11-14. `else-required` in `ProjectReferences.AddLibs` was restructured instead: the project
  case comes first and `continue`s, so no `else if` is left.
- **Step 8, leftovers:** 323 → 311. `MetricScores` uses `UnionWith`, and the test language's `Execute` is one
  `SelectMany`. The shared test literals live in a new `Support/TestFiles` (`EmptyProject`, `CSharpExtension`); the
  other two use the existing `CoverageCheck.CheckId` and `MagicLiteral` consts. Only the four large groups are left:
  `magic-literal` 115, `unchanged-is-const` 93, `dispose-created` 67, `string-concat` 36.
- **Step 9, triage of the large groups:** 311 → 167. Every Finding was read, `magic-literal` included (no sample).

  | Group | Findings | Real, fixed | Checker bug | Test-only judgement | Left as is |
  |---|---|---|---|---|---|
  | `unchanged-is-const` | 93 | 93 | 0 | 0 | 0 |
  | `magic-literal` | 115 → 109 | 38 | 0 | 69 | 2 |
  | `dispose-created` | 67 | 0 | 67 (candidate 1) | 0 | 0 |
  | `string-concat` | 36 | 7 | 29 (candidates 2, 3) | 0 | 0 |

  - `unchanged-is-const`: string locals (mostly raw-string fixtures) never written again. They became `const string`
    with their names kept, as in the existing `const string text` locals.
  - `magic-literal`: six went with the step 8 and `string-concat` fixes (115 → 109). The 38 real ones were repeated
    check ids, paths, the usage text and the add-and-commit git sequence; they use named consts, the existing
    `MagicLiteral` and `CoverageCheck.CheckId`, or `TestGit.CommitAll`. The 69 test-only ones are test inputs and
    expected values repeated across independent tests (candidate 4). The 2 left are `"Catalog"` in `CatalogTests`,
    naming two different folders that happen to share a name.
  - `dispose-created`: all 67 are `StringWriter`s passed to `QlcheckApp.Run`, `ReportWriter.Write` and the like.
  - `string-concat`: the 7 real ones (`"tests/" + DisableFile`, `prefix + "."`) are interpolated. 27 add a fixture
    const to a literal of C# source full of braces, and 2 only break a long literal over two lines.
- **Step 10, result:** 381 → 167 Findings, all in `tests/`: `magic-literal` 71, `dispose-created` 67,
  `string-concat` 29. Each is a plan 14 candidate below, or one of the two coincidental `"Catalog"` literals. Build
  and tests green: 1,922 unit tests (1,905 at the start; the new ones are `UserCacheTests` and the theories from steps
  3 and 4) and 9 architecture tests.

## Plan 14 candidates

Checker changes the triage found. None is made here (D1).

1. **`dispose-created` on types whose `Dispose` releases nothing** (67 self-scan Findings, checker bug or design
   choice). `var stdout = new StringWriter(); QlcheckApp.Run(args, stdout, new StringWriter());` is reported, but
   `StringWriter.Dispose` (like `StringReader`'s) only marks the writer closed; there is nothing to release.
   Proposed rule: skip `StringWriter` and `StringReader`. Decide at the same time whether `MemoryStream` should stay:
   `IsCreatedDisposable` in `Patterns.cs` adds it by name today, and its `Dispose` releases nothing either. (Plan 14
   found the by-name match exists only so the row's uncompiled catalog fixture fires, and skips all three.)
2. **`string-concat` when a literal part contains braces** (27, checker bug). `LoggerInterface + "\nclass C { void
   M() { } }"` is reported, and the suggested `$"..."` must escape every `{` and `}` as `{{` and `}}`, which is
   harder to read than the concatenation. Proposed rule: skip when any string literal operand contains `{` or `}`, or
   suggest a raw interpolated string (`$$"""..."""`) instead.
3. **`string-concat` with no value to interpolate** (2, checker bug). `"using System.Linq; " + "class C { }"` and
   `"a; " + $"b {x}"` only split a long literal over lines; there is no non-string expression to put in a hole.
   Proposed rule: report only when at least one operand is neither a string literal nor an interpolated string.
4. **`magic-literal` in tests** (69, test-only judgement). The same input or expected value repeated across
   independent tests, for example `Expression("1")` as the "not a match" input in eight `NamesTests` tests, or
   `Assert.Equal(2, ...)` counts. Each test is its own specification, so a shared const ties together tests that
   should not depend on each other. Proposed rule: in a class with test methods (`TestMethods.AttributeNames`),
   count a literal's uses per test method rather than per file, and skip the expected-value argument of `Assert.*`
   calls. The alternative needs no checker change: a `tests/.qlcheck_disable` file with `magic-literal` (ADR 0010),
   which would also drop the real repeats this step fixed.

## Goal

The `output.txt` review (plan 09) found 14 valid and 5 weak Findings in qlcheck's own code, and plan 09 kept others as
deliberate. None has been fixed. Plans 10–12 change the checker, so this plan runs last, on the checker as it will be:

1. Fix the valid Findings in qlcheck's own code.
2. Suppress the deliberate ones with a dated suppression comment and a reason, so the self-scan stops repeating them.
3. Move the coverage cache out of the shared temp folder.
4. Triage the four large groups that nobody has reviewed: `magic-literal` (120 after plan 12), `unchanged-is-const` (95),
   `dispose-created` (68) and `string-concat` (36), all of them in `tests/`. Fix the real ones, and write the checker
   bugs found there up as plan 14 candidates.

Counts below are from the 447-Finding self-scan of 2026-11-02; plans 10–12 will change them, so step 1 re-takes the
baseline.

Acceptance:
- Every Finding listed under "Fix" below is gone, by a code change rather than a suppression.
- Every Finding listed under "Suppress" has a `// qlcheck-ignore: <id> checked-on:<date>` comment (ADR 0008) with the
  reason in a comment beside it.
- The coverage cache and coverlet's output live under the per-user cache folder; `no-public-temp-file` gives nothing
  in `src`.
- Each of the four large groups has a written verdict in Progress: how many were real and fixed, and how many were
  checker bugs, each bug written up as a plan 14 candidate.
- The self-scan count after the plan is recorded in Progress and README.

## Current state

### Fix (valid)

| Finding | Where | Fix |
|---|---|---|
| `unused-using` ×3 | `FlowEngine.cs:2`, `TaintEngine.cs:3`, `MetricEngine.cs:2` | Remove. Plan 09's review confirmed the build passes without them. |
| `unused-using` ×6 | `SuppressionsTests.cs:2-3`, `SymbolsTests.cs:2,4`, `CSharpLanguageTests.cs:3`, `GlobalUsings.cs:1` | Most repeat a `global using`. Confirm each by building, then remove. |
| `method-complexity`/`cognitive-complexity` | `SsrfPatterns.cs:63` `UrlSinks` (18/17) | Split into one method per kind of sink. |
| `method-complexity` | `Patterns.cs:253`, `:828`, `QuietPatterns.cs:557` (11–12), `CheckDiscoveryTests.cs:9` (15) | Extract a guard or a helper each. |
| `file-length` | `Patterns.cs` (1,118), `SymbolPatterns.cs` (1,086), `PatternsTests.cs` (1,963) | Split by theme into separate classes (for example `TestPatterns`, `NamingPatterns`), with tests split to match. |
| `function-length` | `CatalogTests.cs:416` (90 lines) | Split the test. |
| `no-nested-ternary` | `StylePatterns.cs:715` | A switch expression or an `if`. |
| `switch-pattern` | `SymbolPatterns.cs:894` | A switch expression. |
| `duplicate-code` | `MetricMatch.cs:196`/`213` (`ReportTypeArity`, `ReportMethodArity`); `ReportTests.cs:86`/`110`; `DisableFilesTests.cs:40`/`56` | Extract a shared method each. |
| `identical-method` | `InvokeMatch.Report`/`MemberMatch.Report`; 4× `MetricMatch` (`Parameters`, `FunctionLength`, `CaseLength`, `Logs`); `SymbolPatterns.cs:783`/`974`; `CatalogTests.RepoRoot`/`RepoPaths.Root` | Exact copies: one calls the other. Renamed copies: one shared method that takes the differences. |
| `prefer-linq` | `MetricScores.cs:103`, `:116`, `CheckRunTests.cs:172` | Follow plan 10's advice (`UnionWith`/`AddRange`). |
| `one-type-per-file` | `ArchitectureTests/Support/Sources.cs:54` | Move `CSharpFile` to its own file. |
| `no-public-const`/`no-public-field`/`member-not-more-visible` | `Baseline.cs:27`, `MatchFixtures.cs:7` | Make the members internal or private where nothing outside needs them. |
| `magic-literal-shared` | `"<Project></Project>"` in `CatalogRunTests.cs:15`/`ProjectReferencesTests.cs:198`; `".cs"` in `IgnoreTreeTests.cs:70`/`SourceScanTests.cs:20`; `"coverage"` in `CSharpLanguageTests.cs:20` (`CoverageCheck.CheckId`); `"magic-literal"` in `QlcheckAppTests.cs:118` (`MagicLiteral`) | Use or extract the const. |

### Suppress (deliberate)

| Finding | Where | Reason to record |
|---|---|---|
| `no-path-resolution` | `GitChanges.cs:115`, `CoverageRunner.cs:266`, `Support/TestGit.cs:36` | qlcheck is a CLI that runs the user's own `git`/`dotnet` from `PATH`, as the user's shell would. |
| `no-blocking-async` ×2 | `CoverageRunner.cs:276-277` | Both streams are read after `WaitForExit` in a synchronous CLI; there is no caller to unblock. |
| `else-required` | `ProjectReferences.cs:107` | The final `else` would be empty; or restructure if a clearer form exists. |

### Move (design)

- `no-public-temp-file`: `CoverageCache.cs:43` and `CoverageRunner.cs:110` put the cache and coverlet's output under
  `Path.GetTempPath()`.
- `no-public-temp-file` in tests: `CoverageMapTests.cs:24`, `:51`, `:66` only build paths. Use fixed fake paths that
  never touch the temp folder.

### Large groups (all in `tests/`)

`magic-literal` 131, `unchanged-is-const` 95, `dispose-created` 68, `string-concat` 36. They have not been reviewed. A
quick look suggests test-specific patterns, such as expected values in `Assert.Equal` and `StringWriter`s left for the
GC, where the rows may be too strict for tests, or simply right.

## Design

### 1. The per-user cache folder

`CoverageCache` and `CoverageRunner` use one helper, `UserCache.Directory("coverage")`:

- Linux: `$XDG_CACHE_HOME/qlcheck`, else `~/.cache/qlcheck`.
- macOS: `~/Library/Caches/qlcheck`.
- Windows: `%LOCALAPPDATA%\qlcheck\cache`.

The folder is created with user-only permissions where the platform allows it (`UnixFileMode` 0700). Coverlet's output
is written there under a unique name and deleted after it is read, as today. The cache key does not change.

### 2. Suppressions

Use the existing dated comment, `// qlcheck-ignore: <id> checked-on:<YYYY-MM-DD>` (ADR 0008), on the flagged line or the
line above, with the reason in a plain comment beside it. No new mechanism. Each suppression expires after a year, so the
choice is reviewed again, as ADR 0008 intends.

### 3. Triage of the large groups

For each group, read every Finding (or, for `magic-literal`, a stratified sample of at least 40), and sort them into:

- **Real:** fix it in this plan.
- **Checker bug:** the row is wrong for this code. Write it up in a "Plan 14 candidates" section of this plan: the
  shape, a minimal example and a proposed rule. Do not change the checker here.
- **Test-only judgement:** the row is right in production code but arguably not in tests (for example
  `dispose-created` on a `StringWriter`). Write it up as a plan 14 candidate for a test-aware rule, and leave the
  Finding.

## Implementation steps (one commit each; test-first where behaviour changes)

1. **Baseline.** Run `./run .` after plans 10–12 and save the scan. Re-map this plan's tables to the new lines, and drop
   rows that the earlier plans already removed.
2. **Unused usings, ternary, switch, one type per file, visibility.** Mechanical fixes; the build and tests stay green.
3. **Complexity and function length.** `UrlSinks` split, the four methods over 10, the long test.
4. **Duplication.** `duplicate-code` and `identical-method` pairs.
5. **File length.** Split `Patterns.cs`, `SymbolPatterns.cs` and `PatternsTests.cs`. Rows move with their handlers;
   `SyntaxEngine.cs` references change, and catalog guards stay green. One commit per file.
6. **User cache folder.** Red, `UserCacheTests`: the folder follows `XDG_CACHE_HOME`, falls back to `~/.cache`, and is
   created 0700 on Unix. `CoverageCache.PathFor` returns a path under it. Green: `UserCache`, then use it in both
   places. Replace the test temp paths.
7. **Suppressions** with reasons for the "Suppress" table.
8. **`prefer-linq` and `magic-literal-shared` leftovers.**
9. **Triage the large groups.** Fix the real Findings (one commit per group), and write the plan 14 candidates.
10. **Self-scan and docs.** Record the final count in Progress and README; mark the plan done.

## Files touched

- `src/Qlcheck`: `FlowEngine.cs`, `TaintEngine.cs`, `MetricEngine.cs`, `SsrfPatterns.cs`, `Patterns.cs` (split),
  `SymbolPatterns.cs` (split), `QuietPatterns.cs`, `StylePatterns.cs`, `Match/MetricMatch.cs`, `Match/InvokeMatch.cs`,
  `Match/MemberMatch.cs`, `Match/MetricScores.cs`, `ProjectReferences.cs`, `Scan/GitChanges.cs`,
  `Checks/Coverage/CoverageCache.cs`, `Checks/Coverage/CoverageRunner.cs`, new `UserCache.cs`, `SyntaxEngine.cs`/
  `SymbolEngine.cs` (references after splits)
- `tests/`: the test files named in the tables, `PatternsTests.cs` (split), `UserCacheTests.cs` (new), the
  architecture test support files
- Docs: this plan, `docs/plans/README.md`

## ADR needed?

No. Moving the cache is a small, reversible implementation choice; suppressions follow ADR 0008.

## Risks

- **File splits touch many lines** and conflict with any open work. Do them last within the plan, one file per commit.
- **Triage finds many checker bugs.** They go to plan 14 rather than growing this plan.
- **The user cache folder** differs between machines and CI. Tests set `XDG_CACHE_HOME` to a temp folder rather than
  writing to the real one.

## Effort

About 3 days: fixes and suppressions 1 day, file splits 1 day, cache folder ½ day, triage ½–1 day.

## Decisions (resolved)

- **D1. Scope:** the review's Findings plus a triage of the four large groups. Checker bugs found there become plan 14
  candidates, not fixes here.
- **D2. The coverage cache moves to the per-user cache folder** (`XDG_CACHE_HOME`/`~/.cache`, `~/Library/Caches`,
  `%LOCALAPPDATA%`), rather than a folder in the repo or a suppression.
- **D3. Deliberate Findings are suppressed in code** with ADR 0008's dated comment and a reason beside it.
