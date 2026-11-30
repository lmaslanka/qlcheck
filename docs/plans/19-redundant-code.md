# Plan 19: redundant code, round 2

Status: Done 2026-11-30 (agreed 2026-11-30, drafted 2026-11-29) · Depends on: 16 (the stable-expression rule in `Queries/LookupGuards.cs`)

## Progress

- **Step 1, `redundant-empty-guard`** (2026-11-30): `RedundantEmptyGuardPattern` reads the `if` condition as an
  emptiness test on the loop's collection (`Count`/`Length` by property symbol, `Count()`/`Any()` on
  `System.Linq.Enumerable` with no argument), alone, after a `&&`-joined null check, or through `?.`. Both `foreach`
  forms count (`foreach (var (a, b) in ...)` too). The replacement is the loop, its later lines moved left by the extra
  indent a braced branch added. Catalog 333, enabled 332. Self-scan 0.
- **Step 2, `redundant-type-test`:** `RedundantTypeTestPattern` reads `IIsTypeOperation` and `IIsPatternOperation`
  (type, negated type and non-`var` declaration patterns) rather than syntax, since `x is not T` can parse either way.
  Redundant means an identity or implicit reference conversion (`Compilation.ClassifyConversion`), or `Nullable<T>`
  tested for `T`. Change from the design: `i is not int` on a non-nullable `int` is a compile error (CS8518), so the
  value-type detail only ever says "always true". Self-scan found 2, both declaration patterns on an already typed
  value (`ConstantUsage`, `is ISymbol symbol`; `StringEmptyPattern`, `bool?` tested `is bool result`), now `is { } x`.
  Catalog 334, enabled 333.
- **Step 3, `redundant-task-wrap`:** `RedundantTaskWrapPattern` resolves the awaited operand (parentheses removed):
  `FromResult` and `CompletedTask` on `Task` or `ValueTask` by qualified name, and the `ValueTask<T>` constructor whose
  one parameter is the `T`, so `new ValueTask<T>(task)` passes. `Task.Run` with a non-`async` lambda is reported when
  the nearest enclosing function is a public instance method, not `[NonAction]`, of a type deriving from
  `Microsoft.AspNetCore.Mvc.ControllerBase`; its detail replaces the "already complete" reason. Catalog 335, enabled
  334. Self-scan 0.
- **Step 4, `redundant-null-forgiving`:** Changes from the design. The Finding is on the whole `x!`, not the `!` token,
  because the replacement (`x`) replaces the reported node. The semantic model gives the operand of `!` the state after
  the `!` (always NotNull), so `RedundantNullForgivingPattern` judges each `!` on a copy of the file with only that `!`
  removed: the operand must be NotNull there, and the enclosing member must get no new warning. The second rule keeps
  a `!` that silences a nested mismatch (`List<string> strict = loose!` for a `List<string?>`, which records no
  conversion to compare). One copy per `!`, not one with all removed: after a warning on `Take(maybe)` the compiler
  treats `maybe` as not null, which hid that a later `maybe!.Length` still needed its `!` (a false positive the
  self-scan found in `DependencyExtractor`). Self-scan 1, the third `directive.Name!` in `DependencyExtractor.Usings`,
  after a suppressed dereference of the same property; removed, and the build gives no new warning. Catalog 336,
  enabled 335.
- **Step 5, `redundant-cast`:** `RedundantCastPattern` takes the identity conversion from the `IConversionOperation`,
  but not its type: that follows the flow state (`(string)maybe` has type `string?`). The operand's type (also as the
  flow sees it) is compared with the written type: the top-level annotation from the syntax (`T?` or not; oblivious
  operands and value types pass), the rest by display string with nested annotations and tuple names. So
  `(string)maybe` is kept, but would be reported after `maybe` is null-checked, where it does nothing. Addition to the
  design: `float` and `double` are skipped, since a cast to the same type may round extended precision. `this` counts
  as a primary operand. Catalog 337, enabled 336. Self-scan 0.
- **Step 6, `redundant-to-array`:** `RedundantToArrayPattern` resolves the copying call by symbol: `ToCharArray()`
  with no arguments on `string` (`ToCharArray(start, length)` copies a part and is left alone), `ToArray()` declared on
  `Span<T>`/`ReadOnlySpan<T>`, and `ToList()`/`ToArray()` reduced from `Enumerable`. The terminal call is matched by
  name, so `List<T>.Contains` counts as well as `Enumerable.Contains`; the `Count` property does not (D5 lists
  methods). Catalog 338, enabled 337. Self-scan 0.
- **Step 7, self-scan and docs:** `./run .` gives 0 Findings. Over the plan the new rows found 3 cases in existing
  code, each fixed in its row's step (2 `redundant-type-test`, 1 `redundant-null-forgiving`). A full self-scan
  takes about 18 s; `redundant-null-forgiving` alone adds about 1 s over a cheap row, for one extra compilation per
  `!`. README counts 342 (Symbol 113) with `redundant-null-forgiving` and `redundant-type-test` as sample rows;
  `ideas.md`, plan 02's follow-up and the three write-ups point here.

## Goal

Six Checks for code that can never change the outcome, often added "to be safe" (`ideas.md`, suggested order 4: the
rest of the strongest candidates, then the backlog revivals).

Part A, new:
1. **`redundant-empty-guard`**: `if (items.Count > 0) { foreach (var x in items) ... }`. A loop over an empty
   collection already does nothing; the `Any()` form also enumerates twice.
2. **`redundant-type-test`**: `x is Order` where `x` is already an `Order`: a disguised null check.
3. **`redundant-task-wrap`**: `await Task.FromResult(v)`, `await Task.CompletedTask`: allocations and a state machine
   for no concurrency.

Part B, revivals from the plan 01 backlog (each has a write-up under `docs/plans/01-placeholders/`):
4. **`redundant-null-forgiving`** (`keywords-enums.md`): a `!` on a value the compiler already knows is not null. The
   mirror of plan 07, recorded as a follow-up in plan 02 (D13).
5. **`redundant-cast`** (`expressions.md`): `(T)e` where `e` already has type `T`.
6. **`redundant-to-array`** (`linq-collections.md`): `foreach (var c in s.ToCharArray())`, plus the safe part of
   `ideas.md`'s wider `redundant-materialize` (D5).

Acceptance:
- Red-first tests for every reported and skipped shape; compiling bad and good fixtures for all six rows.
- Counts +6 (Symbol class). The three revival write-ups point here.
- Self-scan recorded; real Findings fixed in the step that adds their row.

## Current state

- Related rows: `no-null-and-is` reports `x != null && x is T`; `simplify-type-check` reports
  `x.GetType() == typeof(T)`; `null-dereference` covers missing null checks; `redundant-null-check` (plan 07) covers
  checks on never-null method results; `no-blocking-async` and `task-not-null` cover other task misuse. None reports
  the shapes above.
- Roslyn already reports `x is T` on a non-nullable value type (CS0183, "always true"), but qlcheck surfaces only its
  nullable warnings (plan 02), so that case is in scope here too.
- In nullable-enabled code, `SemanticModel.GetTypeInfo(e).Nullability.FlowState` is `NotNull` where the compiler
  proves a value is not null (plan 07 relies on the same fact).
- qlcheck's own source has many `x is SomeSyntax s` patterns, but on a base type (`SyntaxNode`), which design 2 does not
  report. The other shapes are rare in qlcheck; step 7 records the count.

## Design

Shared: "same expression" and "stable" mean what they mean in plan 16 (`SyntaxFactory.AreEquivalent`; identifiers,
`this`, member accesses and literals only). A file with compile errors reports nothing for rows 2, 4 and 5, which read
types and flow state (ADR 0003, as plan 07).

### 1. `redundant-empty-guard`

An `if` with no `else` whose then-branch is exactly one `foreach` (alone or the only statement of a block) over a
stable expression `E`, and whose condition is an emptiness test on the same `E`:
- `E.Count > 0`, `E.Count != 0`, `E.Count >= 1`, `0 < E.Count`, and the same with `Length` or `Enumerable.Count()`;
- `E.Any()` with no predicate (`Enumerable.Any`, by symbol);
- with a null check joined by `&&` (`E != null && E.Count > 0`, `E is not null && E.Any()`) or written as
  `E?.Count > 0` / `E?.Any() == true` (D1).

Finding on the `if`. When the condition is only the emptiness test, the replacement is the `foreach` statement. With a
null check, the message says to keep only the null check (`if (E is not null) foreach ...`), no replacement.

### 2. `redundant-type-test`

`x is T` (an `is` type test or a type pattern), `x is not T`, or `x is T t` (a declaration pattern, D2), where the
static type `S` of `x` converts to `T` by identity or an implicit reference conversion (`T` is `S`, a base type, or an
implemented interface), or `S` is `Nullable<T>`. Not when `S` or `T` is a type parameter or `dynamic`.

For a reference type or `Nullable<T>` the test is a null check; for a non-nullable value type it is always true. The
detail says which, and the fix: `x is not null` (or `x is { } t` for a declaration pattern), or drop the test.
Finding on the `is` expression. No replacement.

### 3. `redundant-task-wrap`

An `await` whose operand is, by symbol, `Task.FromResult(e)`, `ValueTask.FromResult(e)`, `new ValueTask<T>(e)`,
`Task.CompletedTask` or `ValueTask.CompletedTask`. Finding on the `await` expression; for the `FromResult` and
`ValueTask<T>` forms the replacement is `e`.

`await Task.Run(() => SyncWork())` (D3) is reported only in an action method of a type derived from
`Microsoft.AspNetCore.Mvc.ControllerBase`, when the lambda is not `async`: in a request handler the hop to the thread
pool frees no thread. In UI code the same line keeps the UI responsive and is correct, so it is not reported
elsewhere.

### 4. `redundant-null-forgiving` (revival)

A `!` (`SuppressNullableWarningExpression`) in a nullable-enabled context whose operand's flow state, before the
operator, is `NotNull`: `s!.Length` after `string s = "x"`, `new Foo()!`, `this!`. `null!` and `default!` have a
`MaybeNull` state and are never reported, so the late-initialisation idiom (`= null!`) is untouched.

Finding on the `!` token; replacement: the operand. A `!` in a nullable-disabled context, where it has no effect at
all (plan 02's `null-forgiving-needs-nullable`), is not part of this plan (D4).

### 5. `redundant-cast` (revival)

A cast `(T)e` whose conversion is an identity conversion and where `e`'s type equals `T` including nullability and
tuple element names (so `((string?)s)` and tuple renames are kept). Not when `e` has no type (lambdas, method groups,
`null`, `default`) or is `dynamic`. Also `e as T` under the same rule (D6).

Finding on the cast. Replacement: the operand, when it is a primary expression (a name, member access, invocation,
literal or parenthesized expression); otherwise message only.

### 6. `redundant-to-array` (revival, widened per D5)

- `s.ToCharArray()` on a `string`, or `span.ToArray()` on a `Span<T>`/`ReadOnlySpan<T>`, used only as the collection
  of a `foreach` or the target of an element access (`s.ToCharArray()[i]`), as the write-up says;
- plus `ToList()` or `ToArray()` (`Enumerable`, by symbol) whose result is immediately the receiver of `Count()`,
  `Any()`, `First()`, `FirstOrDefault()`, `Single()`, `SingleOrDefault()`, `Last()`, `LastOrDefault()`, `Contains()`
  or `ElementAt()`: the copy is built and dropped.

Not reported: `foreach (var x in list.ToList())`, because the copy is required when the loop body changes `list`, and
telling the two apart needs flow. Finding on the `ToCharArray`/`ToArray`/`ToList` call; no replacement.

### Messages

| Row | Message |
|---|---|
| `redundant-empty-guard` | Do not test a collection for elements before looping over it: a loop over an empty collection already does nothing, and `Any()` enumerates it an extra time. |
| `redundant-type-test` | This type test can only fail when the value is null, because the value already has this type. Test for null instead (`is not null`), or drop the test. |
| `redundant-task-wrap` | Do not await a task that is already complete (`Task.FromResult`, `Task.CompletedTask`): use the value directly. |
| `redundant-null-forgiving` | This `!` does nothing: the compiler already knows the value is not null here. Remove it. |
| `redundant-cast` | This cast does nothing: the value already has this type. Remove it. |
| `redundant-to-array` | Do not copy a sequence into an array or list only to iterate, index or query it once. Use the original. |

## Implementation steps (one commit each, test-first)

1. **`redundant-empty-guard`.** Red: each test form, with and without braces and null check, is reported; an `else`,
   a second statement in the branch, a loop over a different or unstable expression, `Any(predicate)` and a `for` loop
   are not; the replacement appears only without a null check. Green: pattern, row, fixture, counts +1.
2. **`redundant-type-test`.** Red: `x is Base` for a derived `x`, `x is IFoo` for an implementing `x`, `x is not T`,
   `x is T t`, `n is int` for `int? n`, and `i is int` for `int i` are reported with the right detail; a base-to-
   derived test, a type parameter, `dynamic`, `object` to `string`, and a file with errors are not. Green: pattern,
   row, fixture, counts +1.
3. **`redundant-task-wrap`.** Red: each awaited form reported, with the replacement for `FromResult`; returning
   `Task.FromResult(v)` from a non-async method, `await SomeAsync()`, and `Task.Run` outside a controller are not;
   `await Task.Run(() => Work())` in a stub `ControllerBase` action is, and an `async` lambda there is not. Green: pattern, row,
   fixture, counts +1.
4. **`redundant-null-forgiving`.** Red, `#nullable enable` sources: `s!` after a non-null assignment, `new T()!`,
   `"x"!` are reported with the operand as replacement; `maybe!` on a `string?`, `null!`, `default!`, a `!` in a
   `#nullable disable` region, and a file with errors are not. Green: pattern, row (message reworded from the original
   placeholder), fixture, counts +1. The `keywords-enums.md` section points here.
5. **`redundant-cast`.** Red: `(int)n` for `int n`, `(string)s`, `s as string` reported; `(long)n`, `(string?)s` in an
   enabled context, a tuple rename, `(Func<int>)(() => 1)`, `(object)null` and `dynamic` are not; the replacement
   appears only for primary operands. Green: pattern, row, fixture, counts +1. `expressions.md` points here.
6. **`redundant-to-array`.** Red: `foreach` over `s.ToCharArray()`, `s.ToCharArray()[0]`, `span.ToArray()` in a
   `foreach`, `q.ToList().Count()`, `q.ToArray().Any()` reported; `foreach (var x in list.ToList())`,
   `var copy = q.ToList();` and `ToCharArray()` passed to a method are not. Green: pattern, row, fixture, counts +1.
   `linq-collections.md` points here.
7. **Self-scan and docs.** `./run .`; record and fix; README counts (Symbol +6) and sample rows; `ideas.md` and plan
   02's follow-up point here; plan done.

## Files touched

- New: `Catalog/RedundantEmptyGuardPattern.cs`, `RedundantTypeTestPattern.cs`, `RedundantTaskWrapPattern.cs`,
  `RedundantNullForgivingPattern.cs`, `RedundantCastPattern.cs`, `RedundantToArrayPattern.cs`, their tests.
- Changed: `SymbolEngine.cs`, `checks.json`, `fixtures.json`, `CatalogTests.cs`, `QlcheckAppTests.cs`, `README.md`,
  `ideas.md`, `docs/plans/README.md`, `docs/plans/02-nullable.md`, and the three `01-placeholders/` write-ups.

## ADR needed?

No.

## Risks

- **Overlap with `no-null-and-is`.** `x != null && x is T` on an `x` of type `T` gives both Findings. They agree on
  the fix (drop the type test), so this is accepted.
- **Removing a type test can change overload or pattern intent** in generic code; type parameters are excluded for
  this reason.
- **`redundant-cast` and overloads.** An identity cast never changes which overload is chosen, since the argument
  already has that type; the exclusions cover the cases that are not identity (typeless operands, nullability, tuple
  names).
- **Flow state** is only as good as the project's nullable annotations; in a nullable-disabled file row 4 reports
  nothing.
- **Six rows in one plan.** Each step is independent; the plan can stop after Part A.

## Effort

About 3 days: Part A 1.5 days, Part B 1.5 days.

## Decisions (resolved)

- **D1. An empty guard with a null check is reported** (user, 2026-11-30): `E != null && E.Count > 0`,
  `E is not null && E.Any()`, `E?.Count > 0` and `E?.Any() == true`. The message says to keep only the null check;
  there is no replacement. The bare emptiness test gets the `foreach` as its replacement.
- **D2. Declaration patterns are reported** (user, 2026-11-30): `x is Order o` with `x` an `Order` suggests
  `x is { } o`.
- **D3. `await Task.Run(...)` is reported only in `ControllerBase` actions** (user, 2026-11-29), where the
  thread-pool hop frees nothing; UI code needs it.
- **D4. `null-forgiving-needs-nullable` stays out of this plan** (user, 2026-11-30): a `!` in a nullable-disabled
  context remains a plan 02 follow-up (done in plan 21). `redundant-null-forgiving` reports only in nullable-enabled
  code.
- **D5. `redundant-to-array` covers the write-up plus a LINQ terminal** (user, 2026-11-30): `ToCharArray()` and span
  `ToArray()` used only in a `foreach` or an element access, and `ToList()`/`ToArray()` immediately followed by
  `Count`, `Any`, `First`, `FirstOrDefault`, `Single`, `SingleOrDefault`, `Last`, `LastOrDefault`, `Contains` or
  `ElementAt`. `foreach` over `ToList()` is not reported.
- **D6. `e as T` with an identity conversion is part of `redundant-cast`** (user, 2026-11-30), under the same rule as
  `(T)e`.
- **D7. All six rows are on by default and include test files** (user, 2026-11-30): none of them returns early on
  `ctx.IsTestFile`.
