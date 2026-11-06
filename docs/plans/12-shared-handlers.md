# Plan 12: one handler per row, for the 21 baselined groups

Status: Done 2026-11-05 (agreed 2026-11-03) · Depends on: 09

## Progress

- **Done** (2026-11-05, branch `shared-handlers`): steps 1-7. Catalog 335 → 326 (325 enabled, 329 checks run),
  `SharedHandlers.txt` deleted, and `Rows_do_not_share_a_handler` allows no sharing.
- **Self-scan:** 392 → 381. The new rows found 61 sites in qlcheck's own code, all fixed in step 7: `prefer-exists`
  24 and `prefer-trueforall` 7 (scripted from each Finding's suggested replacement), `no-hardcoded-date-format` 11
  and `format-provider-on-parse` 1 (suppression dates now parse and print with the invariant culture, through one
  `Suppressions.DateFormat`), `prefer-format-provider` 4, `static-if-no-instance` 2, `unused-parameter` 1 and
  `no-empty-default` 1 (a comment says why the `default` is empty, which `switch-default` wants kept). Fixing the date
  format also cleared 11 `magic-literal` Findings (131 → 120), which plan 13's triage counts.
- **Cost** (release build, median of 3, both binaries on this tree): full self-scan 13.95 s → 14.36 s.
- **Where the code lives:** themed files (`BranchPatterns`, `MemberShapePatterns`, `OperatorPatterns`,
  `ApiDesignPatterns`, `OverridePatterns`, `EqualityPatterns`, `FormatProviderPatterns`, `DiscardedValuePatterns`) and
  one file per larger row (`CollectionMethodPattern`, `FormatStringPattern`, `UnusedParameterPattern`,
  `UnreadPrivateFieldPattern`, `StaticCandidatePattern`, `UnusedAssignmentPattern`, `AzureFunctionPattern`,
  `InvertedBooleanPattern`), since `Patterns.cs` and `StylePatterns.cs` are over the file length limit.
  `Symbols.ImplementsInterface` is shared by the rows that skip interface members.
- **Changes from the design:**
  - `operators-consistent` reports arithmetic operators without `==` (the third part of Sonar's S4050). The design's
    "`==` without `Equals`/`GetHashCode`" is what CS0660 and CS0661 already warn about, the reason
    `equals-and-hashcode` was removed. Its message says so now.
  - One site, one Finding: `no-duplicate-condition` (kept handler) now skips `else if` conditions, which are
    `identical-if-condition`'s; `identical-branch` leaves a lone `if`/`else` pair to `identical-branches`;
    `no-nested-block` skips empty blocks (`no-empty-block`'s); `prefer-exists` skips `prefer-contains`' shape;
    `prefer-format-provider` skips the calls `format-provider-on-parse` and `no-hardcoded-date-format` report;
    `unused-assignment` skips locals never named again (`unused-local`'s).
  - `prefer-trueforall` covers arrays (`Array.TrueForAll`) as well as `List<T>`, like `prefer-exists`.
  - `unused-parameter` and `static-if-no-instance` also skip members other assemblies can call: changing their
    signature breaks callers. Both stay on by default (1 and 2 self-scan Findings, all real).
  - `static-if-no-instance` counts a primary constructor parameter as instance data; without that it reported
    `BodyGraphs.Owner` and `JsonSettingsReader.Position`.
  - `prefer-format-provider` stays on by default, narrowed instead: `ToString` of string, char, bool, Guid and enums,
    and interpolated strings without a formattable hole, take no culture.
  - `no-hardcoded-date-format` skips calls that pass an IFormatProvider: the format is then chosen for that culture.
  - `unread-private-field` skips fields of disposable types (often kept only to stay alive, like a timer).
  - `unused-assignment` exempts declarations initialized to a trivial default (`null`, `0`, `""`...), like Sonar's
    S1854, and treats query expressions like lambdas.
- **Checker bug for plan 13 (candidate plan 14):** `loop-more-than-once` (`StylePatterns.ForAtMostOne`) reports any
  `for` whose condition compares with the literal `0`, so every countdown loop (`i >= 0; i--`) is reported. The
  liveness pass first hit it; its loops now use `Reverse()` instead.

## Goal

Plan 09 gave three rows their own code and baselined the other 21 groups of rows that share a handler
(`tests/Qlcheck.Tests/Catalog/Baseline/SharedHandlers.txt`, 61 rows). An audit on 2026-11-03 read every handler and
every row's message and fixtures:

- **15 rows match** their handler. Most are narrower than their message, but what they report is what they say.
- **45 rows mismatch:** they report what another row tests. Every hit is reported once per row in the group, 2 to 8
  times.
- **1 row duplicates** another (`format-string-args` and `format-string-valid`).
- **3 handlers are broken:**
  - `StylePatterns.AnyEquals` fires only when the receiver's text is `items`, a rule fitted to the fixture.
  - `NarrowOverride` (`private override`) only matches code the compiler rejects (CS0621/CS0507).
  - `EqualsNoNotEquals` (`==` without `!=`) also only matches rejected code (CS0216).

This plan gives every well-defined row its own code, and removes or merges the rows that are vague, niche, or already
covered elsewhere. At the end the baseline is empty and is deleted: no handler serves two rows.

Acceptance:
- `SharedHandlers.txt` is deleted, and `CatalogTests.Rows_do_not_share_a_handler` has no exemptions.
- Every row in the 21 groups either reports what its message says, with a fixture of its own, or is removed.
- The catalog goes from 335 to 326 rows (9 removed or merged); `docs/plans/README.md` and any count docs agree.
- No two rows give the same Finding at the same site for the same reason.

## Current state

- **Guard:** plan 09's `CatalogTests.Rows_do_not_share_a_handler` reads the `*Engine.cs` tables and compares shared
  groups with the shrink-only baseline.
- **Fixtures:** every row in a group has the same bad and good fixture text, so `fixtures.json` cannot tell them apart.
  Each row given new code needs new fixtures.
- **Dataflow:** plan 03's `Dataflow/BodyGraph` gives each body's Roslyn `ControlFlowGraph`, which a liveness pass can
  use for `unused-assignment`.

## Design

### 1. Rows removed or merged (9; catalog 335 → 326)

| Row | Why |
|---|---|
| `format-string-args` | Merged into `format-string-valid`, which checks indexes, braces and argument counts. |
| `no-base-equals-for-reference` | Merged into `no-base-equals`: "calling `base.Equals`/`GetHashCode` where the base uses reference equality". |
| `no-params-on-override` | Merged into `params-on-override`: "an override's `params` must match the base". |
| `no-gratuitous-boolean` | Needs constant analysis over flow; `reachable-branch` already reports dead branches. |
| `simplest-condition` | Its message is vague; the part that is clear is `redundant-boolean`. |
| `no-ambiguous-params` | Needs reasoning about overload resolution, the idea is vague, and the case is rare. |
| `no-colliding-interface-inherit` | Niche and of low value. |
| `equals-and-hashcode` | The compiler already warns (CS0659, CS0661). |
| `no-redundant-initializer` | Needs analysis over all constructor paths for little value. |

A merged row's message is rewritten to cover both; the kept id stays, so existing suppressions keep working. A removed
id that appears in a suppression comment or `.qlcheck` config keeps today's behaviour for unknown ids.

### 2. Which row keeps the handler

In each group, the MATCH row keeps the handler, renamed if needed. In groups with no MATCH row (`FormatStringCall`,
`ParameterlessGetInvocation`, `EqualsNoNotEquals`, `NarrowOverride`, `ParamsAndOverride`), the old handler is deleted
and every kept row gets new code.

### 3. Rows that get their own code (37)

S = small, M = medium. "Syntax" needs no model; "model" resolves symbols or types.

**Syntax, small (14):** `no-nested-block` (any bare nested block), `identical-branch` (two identical branches among
three or more, in else-if chains or switch sections), `prefer-property` (a parameterless `GetX()` declaration that
returns a value), `property-not-get-method` (property `X` beside a method `GetX`), `azure-function-error-handling`
(function entry point whose body is not wrapped in try/catch), `operators-consistent` (an overloaded `==` without
`Equals`/`GetHashCode` overrides), `no-equality-on-reference` (a class that declares `operator ==`),
`no-inverted-boolean` (`!(a == b)`), `no-empty-default` (`default:` holding only `break;`),
`no-empty-fallthrough-case` (a `case` label in the same section as `default:`), `identical-if-condition` (a repeated
condition in one if/else-if chain), `override-does-more` (an override that only calls `base.Same(same args)`),
`tostring-not-null` (a `ToString()` override returning `null`), `use-created-object` (`new Foo();` as a statement).

**Model, small (13):** `prefer-exists` (`Any(pred)` on `List<T>` or an array), `prefer-trueforall` (`All(pred)` on
`List<T>`), `float-equality`, `format-provider-on-parse`, `no-base-equals` (merged), `prefer-isnullorempty`,
`typed-equals-interface`, `interface-method-callable` (narrowed to unsealed visible types with no alternative),
`extension-own-namespace`, `override-keeps-defaults`, `params-on-override` (merged), `no-public-static-mutable`
(`public static readonly` of a mutable collection type), `no-hardcoded-date-format`.

**Medium (10):** `format-string-valid` (parse the format string; placeholders against arguments), `unused-parameter`
(skip overrides, interface implementations, event handlers and `_` discards), `unused-assignment` (a backwards
liveness pass over `BodyGraph`), `unread-private-field` (written but never read), `use-equals-not-operator`,
`no-narrow-visibility` (a `new` member that hides with less visibility), `static-if-no-instance` (like CA1822; skip
virtual, override and interface members), `prefer-format-provider`, `use-return-value` (ignored result of a pure API,
from a listed set), `unused-return` (a private method whose every caller ignores its result).

### 4. Broken and narrow handlers kept

- **`prefer-contains`:** drop the `items` test; report `Any(x => x == v)` and `Any(x => v == x)` when the receiver has
  `Contains` (resolved), with `v` not depending on `x`.
- Narrow MATCH rows (for example `redundant-tostring` only for literals, `no-default-initializer` only for `= 0`) are
  not widened here. They report correctly; widening them is separate work.

### 5. Defaults

New code keeps each row's current `CheckClass` and default-on state. A row that is noisy on the self-scan
(`prefer-format-provider`, `static-if-no-instance`) is decided in its step: tighten it, or make it default-off, and
record the choice in Progress.

## Implementation steps (test-first, one commit each)

Each step removes the group's lines from `SharedHandlers.txt` and gives each row a fixture of its own.

1. **Remove and merge.** Red: catalog-count tests expect 326; the merged rows' tests cover both former shapes. Green:
   delete the 9 rows (`SyntaxEngine.cs`/`SymbolEngine.cs`, `checks.json`, `fixtures.json`), rewrite the 3 merged
   messages, and update the baseline and README counts.
2. **`prefer-contains` and the `AnyEquals` group** (`prefer-exists`, `prefer-trueforall`).
3. **Small rows, one commit per group:** `EmptyBlock`, `IdenticalBranch`, `ParameterlessGetInvocation`,
   `AzureState`, `EqualsNoNotEquals`, `BoolCompare`, `DefaultMiddle`, `SameIf`, `ExplicitInterface`,
   `ExtensionObject`, `ParamsAndOverride`, `PublicStaticField`, `NarrowOverride` (`override-does-more`,
   `override-keeps-defaults`), the 5 small rows of `EqualsWithoutComparison`, and the 3 small rows of `StringToString`
   (`tostring-not-null`, `use-created-object`, `no-hardcoded-date-format`).
4. **Medium rows:** one commit each: `format-string-valid`, `unused-parameter`, `unread-private-field`,
   `use-equals-not-operator`, `no-narrow-visibility`, `static-if-no-instance`, `prefer-format-provider`,
   `use-return-value`, `unused-return`.
5. **`unused-assignment`** on `BodyGraph` liveness. Red: an overwritten store, a store never read, a store read on one
   branch only (no Finding), a `ref`/`out` argument (no Finding), and a captured variable (no Finding). Green: the pass.
6. **Delete the baseline.** `SharedHandlers.txt` is empty; delete it and the guard's baseline branch.
7. **Self-scan.** Run `./run .` against plan 11's count. New rows will add Findings in qlcheck's own code. Fix the
   clear ones in the same commit; hand the rest to plan 13. Record counts in Progress and README.

## Files touched

- Catalog: `SyntaxEngine.cs`, `SymbolEngine.cs`, `checks.json`, `Patterns.cs`, `QuietPatterns.cs`, `StylePatterns.cs`,
  new pattern files for medium rows (one per row, like `SimplifyLinqPattern.cs`), `Queries/` helpers as needed
- Tests: `CatalogTests.cs`, `Baseline/SharedHandlers.txt` (deleted), `fixtures.json`, `PatternsTests.cs`,
  `QuietPatternsTests.cs`, `StylePatternsTests.cs`, new test files beside new pattern files
- Docs: this plan, `docs/plans/README.md`

## ADR needed?

No. Removing rows and giving rows their own code follows ADR 0007 (every Check is a catalog row) and plan 01's
precedent of removing rows that cannot be implemented honestly.

## Risks

- **Size.** 37 rows of new code is the largest plan since 01. The steps are independent, so the plan can stop after
  any step with the baseline smaller and the guard still green.
- **New Findings everywhere.** Several rows (`unused-parameter`, `static-if-no-instance`, `use-return-value`) are broad.
  Tests cover the usual exemptions (overrides, interface implementations, event handlers, test methods, entry points).
  The self-scan in step 7 is the reality check.
- **Removed ids in users' suppressions** become unknown ids. That is the same as plan 01's removals.
- **`unused-assignment` and the CFG.** Captured variables, `ref` locals and `using` declarations complicate liveness.
  The tests name each; anything unclear stays silent.

## Effort

About 6–7 days: removals ½ day, small syntax rows 1½ days, small model rows 2 days, medium rows 2½ days,
`unused-assignment` ½–1 day.

## Decisions (resolved)

- **D1. Implement and prune:** give the 37 well-defined rows real code, in phases from small to medium, and remove or
  merge the 9 listed above. `unused-assignment` and `unused-return` are kept and implemented (`BodyGraph` makes
  liveness practical).
- **D2. Fix the broken handlers** (`AnyEquals`, `NarrowOverride`, `EqualsNoNotEquals`) as part of their groups.
- **D3. Narrow MATCH rows are not widened** in this plan.
