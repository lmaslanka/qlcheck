# Plan 39: the deferred dataflow Checks

Status: Done 2026-12-09 (agreed 2026-12-09, drafted 2026-12-08) · Depends on: 28 (`Dataflow/Liveness.cs`, `Queries/MemberReferences.cs`) and 31
(`PreferAwaitablePattern`, `PreferCancellationTokenPattern`), both done; their code is reused here. It comes after 32 in
the revival chain; nothing in plans 33-38 is used.

## Progress

- **Step 1, `Liveness`: `catch` handlers (D3):** `Handlers(block, liveIn)` unions the live-in sets of the `Catch` and
  `FilterAndHandler` regions of every `TryAndCatch` whose `Try` region encloses the block; `Analyze` adds them to the
  block's live-out and `Transfer` keeps them live across a store, so such a store is never dead. `LivenessTests` gain
  the swallowed `catch`, a filter, a `try`/`finally` inside a `try`/`catch`, a nested `try`/`catch` (live at entry, no
  dead store), the bare `finally` and a store after the `try` (still not live, still dead);
  `UnusedAssignmentPatternTests` and `IgnoredInitialValuePatternTests` gain the swallowed-`catch` shape, with and
  without a filter, as not reported. Every existing case unchanged and green; the user's repro (`string p = "init"; try
  { X(); p = "a"; } catch (InvalidOperationException) { } return p;`) no longer reported. Self-scan 0.
- **Step 2, `Liveness`: fields of `this` and barriers:** `Analyze(graph, fields: null, barrier: null)`; with `fields`,
  `Tracked` yields `field.OriginalDefinition` for an `IFieldReferenceOperation` on a `ContainingTypeInstance` receiver,
  so `other._f` and an object-initializer entry (`ImplicitReceiver`, or a capture of the new object) are neither reads
  nor stores. A barrier is an event after its children; going backwards it adds the live set to the new
  `LivenessResult.CrossBarrier`. `BodyGraphs.Create(body, model)` is the old private `Build`, static, and the per-file
  cache calls it. **Change from the design:** before a conditional value (`_f = b ? 1 : 2`, `_f ??= x`) Roslyn captures
  the field reference itself in an `IFlowCaptureOperation` and assigns through an `IFlowCaptureReferenceOperation`, so
  `Liveness` maps such capture ids (fields only, so locals and parameters see no change) to the field: the capture is no
  event, a reference to it is a read, or the store when it is a simple assignment's target. Without the mapping that
  store was invisible and `_f` live at entry. `LivenessTests` (14 new cases) and `BodyGraphsTests` (a method in a second
  tree); the two rows' tests unchanged and green. Self-scan 0.
- **Step 3, `field-used-as-local`:** `FieldUsedAsLocalPattern` (Flow, on by default, D12): the §2 candidate filters (D4,
  D6, D7), `MemberReferences.Of` over every part with `NameOf` references left out, each reference a plain `this` use
  (`GetOperation` on the name or `this.name`, not opaque, not `ref`/`out`/`in`, not under `ref` or `&`) inside an
  `IsBody` declaration (`BodyGraphs.IsBody` now public), and `Liveness.Analyze(graph, fields, barrier)` per member: not
  live at entry, not in `CrossBarrier`, no dead store to the field. Finding on the field's identifier; detail "Every use
  is a local in `A`, `B`, `C` and N more." (an accessor is named by its property, an indexer `this[]`).
  `FieldUsedAsLocalPatternTests`: 15 reported shapes (the plan's, a conditional value, an auto-property between, a
  barrier after the last read, a lambda that names no member, four members, two partial parts in two files, a
  `DebuggerDisplay` naming another field, a test file) and 49 skipped (every shape in the step, plus `this.H()`, a `new
  Holder(this)`, a `?.Invoke()` field and event, a `ForEach` lambda and method group on `this`, a local function, `yield
  return`, `ref` local, `in`, `nameof`, a `MemoryStream`, `[StructLayout]`, a nested type through the outer instance, a
  read in another part, `.cshtml.cs`); a mutation run (barriers off, dead-store test off, lambda and local-function
  barriers off) fails exactly the cases each covers. `checks.json` message, `fixtures.json` pair (`Scaler`),
  `CatalogCount` 441 → 442, `EnabledCatalogCount` 438 → 439, "Checks run" 443 → 444. **Changes from the design:** (1)
  barriers also include a lambda or anonymous method that names an instance member of the type (or `this`/`base`), a
  method group on `this`, and a call to a non-static local function that does: a delegate that calls back into the type
  is `this` handed out (D2's intent), and `items.ForEach(i => Bump())` would otherwise be reported; (2) a delegate
  invocation is a barrier when the delegate is held anywhere but a local or parameter, because in the graph
  `_cb?.Invoke()` calls a flow capture that cannot be resolved back to the field or event; (3) a property on `this` is a
  barrier unless it is a source auto-property that is not virtual, abstract or an override (a metadata property has no
  declaration, which `DataTypes.IsAutoProperty` counted as auto). Self-scan 0 (no Finding of the row in qlcheck's code,
  as the prototype found; three style Findings in the new test file fixed).
- **Step 4, shared async queries:** `Queries/AsyncFunctions.cs` (`Innermost`, `IsAsync`, `InLock`) moved unchanged from
  `PreferAwaitablePattern`; `Queries/Overloads.cs` (`Of`, `SameParameter`, `TokenInScope`, and `IsToken`, which
  `TokenInScope` needs) moved from `PreferCancellationTokenPattern`. `Of(method, name)` takes an optional member name
  (the method's own by default) so step 5 can ask for the `...Async` twin. Both patterns call them; their tests
  unchanged and green. `AsyncFunctionsTests` (11): an async method, a sync method, an async lambda, an async anonymous
  method, an async local function, a sync lambda and a sync local function inside an async method, an accessor; a `lock`
  around the node, before it, and outside an async lambda. Self-scan 0.
- **Step 5, `prefer-async-overload`:** `PreferAsyncOverloadPattern` (Symbol, on by default): §3's call, twin and D9
  exemptions over `AsyncFunctions` and `Overloads.Of(method, name + "Async")`; Finding on the invocation, detail
  "`ReadAllTextAsync` takes the same arguments.", replacement per D11. `PreferAsyncOverloadPatternTests` (43, 45 after
  step 7): the step's 12 reported shapes with their replacements, a `?.` call, 19 not reported (the step's list, a
  token-taking `task.Wait()`, an already awaited twin), the twin's own body (itself, an override, an implicit interface
  implementation), and the framework gate below. A mutation run (exemptions, the twin-body test, the gate and the
  `[Obsolete]` test each off) fails exactly the cases each covers. `checks.json` message, `fixtures.json` pair
  (`LengthAsync`), `CatalogCount` 442 → 443, `EnabledCatalogCount` 439 → 440, "Checks run" 444 → 445. **Changes from the
  design:** (1) a target-framework gate, as plan 36 step 6 gates `LookupGuards.CanCall`: compilations bind against
  net10, so `NewerTwins` lists the platform twins newer than .NET Framework 4.5 and .NET Standard 2.0 (all of `File`,
  `XDocument`/`XElement` and `Socket`; the .NET 10 ZIP types; `Process.WaitForExitAsync`,
  `CryptoStream.FlushFinalBlockAsync`, `CancellationTokenSource.CancelAsync`, the ADO.NET additions, a platform
  `DisposeAsync`; the token overloads of `TextReader.ReadLineAsync`/`ReadToEndAsync`, `TextWriter.FlushAsync`,
  `Stream.CopyToAsync` and `Dns`), checked along the twin's override chain with `TargetFrameworks.Allow`; a twin not
  listed counts everywhere, and the token overload falls back to the one without (`TargetFrameworks` gains
  `NetCore30Standard21`, `Net8`, `Net10`); (2) `Console.In` is exempt with `Out` and `Error`, for the same reason (its
  async methods run synchronously); (3) the twin chosen is the token overload when a token is in scope, else the exact
  one, else one whose token is optional, so no replacement needs a token that is not there; (4) the token is appended as
  a named argument (`cancellationToken: ct`), `prefer-cancellation-token`'s form, which stays right when the call leaves
  out optional arguments; (5) a `?.` call is reported without a replacement (`await` cannot keep the null check); (6)
  "the enclosing method" is the nearest method, constructor or operator declaration, so a sync fallback in a lambda
  inside the twin is skipped too. Self-scan 0 (a `prefer-exists`, six `string-concat` and a `method-complexity` Finding
  in the new code and a `magic-literal` in `TargetFrameworks` fixed).
- **Step 6, `no-empty-collection-access`:** not done; D1 took its recommendation (Drop).
- **Step 7, self-scan and docs:** `./run .` 0. README: 448 checks, Symbol 199, Flow 13 with "fields that never carry a
  value between calls". Theme files: `field-used-as-local - revived by plan 39`; `prefer-awaitable - revived by plan 31
  (its sync-overload half by plan 39, as prefer-async-overload)`; `no-empty-collection-access` moved to
  `linq-collections.md`'s "Not worth reviving" table with D1's reason (17 to revive, 2 not). `revival-review.md` rows
  #7, #60 and #115 point here; the plans index row names what was built. **Change from the design:** README went 446 →
  448, not 444 → 446, and Symbol 198 → 199, not 197 → 198: plans 35-38 had already added rows. A scratch run of both
  rows over four other local repositories (about 2,000 C# files) gave two Findings, both right: a field written and
  passed on in one loop iteration (`field-used-as-local`), and `CancellationTokenSource.Cancel()` in an async test
  (`prefer-async-overload`); `CancelAsync` is .NET 8, so it joined `NewerTwins` (a red test on `net6.0` first). Plan
  done.

## Goal

Settle the three revivals the revival review parked because they seemed to need more dataflow than qlcheck had:

1. **`field-used-as-local`** (review #60, `01-placeholders/api-design.md`): a private field that never carries a value
   from one call to the next, because every member that uses it writes it before reading it (Sonar S1450).
   **Revive.** It needs no cross-method dataflow: per member liveness, combined over the members of the type.
2. **`prefer-awaitable`'s second half** (review #115, `01-placeholders/async-threading.md`): a synchronous call inside
   an async function when the same type has an awaitable `...Async` twin (CA1849, Sonar S6966). **Revive** as its own
   row, `prefer-async-overload` (D8). It was never a dataflow question; plan 31 just left it for later.
3. **`no-empty-collection-access`** (review #7, `01-placeholders/linq-collections.md`): an indexer or `First()` on a
   collection that is empty on every path. **Drop** (D1): it needs a new forward must-analysis for a bug that throws
   on the first run that reaches it.

```csharp
class Scaler
{
    private int _scaled;                                     // field-used-as-local
    public int Scale(int value) { _scaled = value * 2; return _scaled; }
}

async Task<int> LengthAsync(string path)
{
    var text = File.ReadAllText(path);                      // prefer-async-overload: ReadAllTextAsync
    ...
}
```

Acceptance:
- Red-first tests for every reported and skipped shape in the steps; compiling bad and good fixtures for both rows
  (plan 01, G1 and G3).
- Liveness counts exceptional flow into `catch` handlers (D3); `unused-assignment` and `no-ignored-initial-value` lose
  their false positives on `try { X(); v = 1; } catch { } Use(v);` and keep every other Finding (their tests stay
  green).
- Counts +2: Flow +1 (`field-used-as-local`), Symbol +1 (`prefer-async-overload`); both on by default.
- Self-scan recorded. Expected 0: a prototype of the `field-used-as-local` predicate over `src/` and `tests/`
  (scratch run, 2026-12-08) reported none of the 75 private instance fields (49 live at entry of some member, 14 with
  a store their own member never reads, 7 named inside a lambda, local function or `finally`, 4 referenced through
  another receiver, 1 never read); qlcheck has no async method outside test strings, so `prefer-async-overload`
  has nothing to look at.

## Current state

**What dataflow exists.** Every pass runs over Roslyn's `ControlFlowGraph`, one body at a time; each hand-rolls its
own fixpoint, and none is a general framework:
- `BodyGraphs` (`Dataflow/BodyGraphs.cs:12`) builds and caches one graph per method, constructor, operator, accessor,
  expression-bodied property and top-level program of **one file** (`DataflowCache.cs:15`, `WalkContext.cs:59`).
  `Build` (`BodyGraphs.cs:74`) is private and uses the file's own model, so a row cannot get a graph for a body in
  another part of a partial type.
- `Liveness` (`Dataflow/Liveness.cs:14`, plan 28) is a backwards may-analysis of locals and parameters: `Tracked`
  (`:112`) reads `ILocalReferenceOperation` and `IParameterReferenceOperation` only; fields are never tracked. It
  returns dead stores and the live-in set of each block (`LivenessResult.cs:9`). Its users: `unused-assignment`
  (`UnusedAssignmentPattern.cs:40`) and `no-ignored-initial-value` (`IgnoredInitialValuePattern.cs:34`, `LiveIn[0]`).
- `TaintFlow` (`Dataflow/TaintFlow.cs:80`, plan 03, ADR 0013) is a forward may-analysis with a worklist; its state
  tracks a field of `this` only within the member that writes it (`TaintState.cs:24-35`). `LockFlow`
  (`Dataflow/LockFlow.cs:9-13`) is another forward may-analysis, over held locks.
- **No reaching definitions, and no must-analysis.** Reaching definitions can be built on what exists: the forward
  mirror of `Liveness` (block order reversed, union over predecessors, a store kills the other definitions of its
  symbol), about 100 lines. Neither Check kept here needs it: "no member reads a field before writing it" is a
  liveness question (the field is live at a member's entry), and emptiness is a property of a value, which reaching
  definitions answer only when every mutating use is also modelled as a definition, at which point it is a
  must-analysis under another name (D1).

**Contradicted by the code:**
- **`Liveness` ignores exceptional flow into `catch` handlers.** `LiveOut` (`Liveness.cs:50-62`) follows only the
  fall-through and conditional successors, and a handler has neither as a predecessor. `IsOpaque` (`:46-48`) only
  covers names *inside* a handler, not a read after a handler that swallowed the exception. The built qlcheck
  (2026-12-08) reports `no-ignored-initial-value` on `p = "a"` in
  `string M(string p) { try { X(); p = "a"; } catch (InvalidOperationException) { } return p; }` and
  `unused-assignment` on `var x = 5;` in the same shape: if `X()` throws, the value is read. A prototype of D3's fix
  made both live at entry.
- **Review #60 ("needs dataflow across methods").** It does not. The triage row already said "per-method dataflow"
  (`01-placeholder-triage.md:80`). The Check proves that no value of the field flows between members; it never follows
  one. The only cross-member effect, a call from one member to another between a write and a read, is handled by
  treating calls on `this` as barriers (D2), with no callee summary. ADR 0013's "fields written in one member and read
  in another" is therefore not needed, and the out-of-scope line in `README.md` is respected.
- **The theme file's matcher for `field-used-as-local`** ("run `model.AnalyzeDataFlow` on the body") cannot work:
  `AnalyzeDataFlow` tracks locals, parameters and `this`, not fields. Scratch run (Roslyn 5.9, 2026-12-08): for
  `int M(int a) { _tmp = a * 2; return _tmp; }` it gives `DataFlowsIn = [this, a]`, `WrittenInside = []`.
- **`new C { _f = 1 }`** is a write of another object's field: its operation's receiver is an
  `IInstanceReferenceOperation` with `ReferenceKind.ImplicitReceiver` (scratch run). `MemberReferences` classifies it as
  a `Write` (`MemberReferences.cs:39-42` looks at syntax only), so the row checks the operation.
- **`.razor` markup is not compiled.** The generator driver gets no additional texts (`CSharpCompilations.cs:93`), so a
  field a component's markup reads is invisible from its `.razor.cs` part. Package generators are never loaded
  (`SdkGenerators.cs:11-12`).

**Per Check:**
- **`field-used-as-local`.** Not in `checks.json`. `unread-private-field` (`SymbolEngine.cs:193`,
  `UnreadPrivateFieldPattern.cs:9-11`) reports a private field nothing reads and skips attributed, disposable and
  explicit-layout fields; it uses `MemberReferences.Of` (`MemberReferences.cs:14`), which walks every part of the type
  (nested types included) and yields each name with its model and kind. `unassigned-member` reports one nothing
  writes. Neither reports a field that is written and read. `EntityTypes.IsEntity` (`Queries/EntityTypes.cs:19`),
  `DataTypes.IsAutoProperty` (`Queries/DataTypes.cs:27`) and `GeneratedFiles.IsGenerated` (`GeneratedFiles.cs:14`)
  exist.
- **`prefer-async-overload`.** `prefer-awaitable` (`SymbolEngine.cs:144`) reports `.Result`/`.Wait()` on a `Task` in an
  async function; its innermost-function test is private (`PreferAwaitablePattern.cs:58-68`, also `InLock` `:70` and
  the replacement shape `:98-104`). `prefer-cancellation-token` (`SymbolEngine.cs:145`) already finds sibling
  overloads: `Overloads` walks the type and, for instance methods, its bases (`PreferCancellationTokenPattern.cs:81`),
  `SameParameter` compares ref kind and displayed type (`:99`), `TokenInScope` finds the token (`:41`); all private.
  `no-blocking-async` keeps `GetAwaiter().GetResult()` (`SymbolPatterns.cs:399-403`).
- **`no-empty-collection-access`.** Not in `checks.json`. `EmptyValues.Is` (`Queries/EmptyValues.cs:25`) recognizes
  `[]`, `Array.Empty<T>()`, `Enumerable.Empty<T>()` and a new collection with no arguments; no pass knows that a
  local *stays* empty.

**Counts today:** README 444 checks, Symbol 197, Flow 12 (`README.md:54`, `:187`, `:192`, `:195`); `CatalogCount` 440
and `EnabledCatalogCount` 437 (`CatalogTests.cs:12`, `:14`); `Checks run 441` (`QlcheckAppTests.cs:204`); `FlowEngine`
has 12 rows (`FlowEngine.cs:10-21`). A row is `Row.Handle(id, CheckClass.X, handler)` (`Row.cs:114`).

## Design

Shared: `field-used-as-local` skips generated code and includes test files (plan 28, D19); `prefer-async-overload`
includes both, as `prefer-awaitable` does (plan 31). Both judge only what binds.

### 1. `Dataflow/Liveness.cs`, widened

- **Catch handlers (D3).** For a block inside the `Try` region of a `TryAndCatch` region, the live-in sets of that
  region's `Catch` and `FilterAndHandler` regions (`FirstBlockOrdinal`) are live at every point of the block: added to
  its live-out, and kept live across its stores, so such a store is never dead and never kills them. Nested try
  regions add each enclosing handler. `finally` stays opaque (`IsOpaque`), as today.
- **Fields of `this`, on request.** `Analyze(graph, fields: null, barrier: null)`. With a `fields` predicate,
  `Tracked` also yields an `IFieldReferenceOperation` whose instance is an `IInstanceReferenceOperation` with
  `ReferenceKind.ContainingTypeInstance` (`_f`, `this._f`, never `other._f` or an object-initializer entry), and a simple
  store to one is a store. With a `barrier` predicate, the result's new `CrossBarrier` set holds each tracked symbol
  live immediately after a barrier operation (an operation's children are walked before it, so the arguments of a
  call are read before the call). Without them, both existing rows get the same results as after the catch change.
- `BodyGraphs.Create(body, model)` (static, was the private `Build`) gives a graph for a body in any tree; the
  per-file cache calls it.

### 2. `field-used-as-local` (Flow)

Candidate: a field declared in a non-generated file that is private, not static (D4), not `const`, not `volatile`,
not a fixed-size buffer, has no attributes, and whose type is not a delegate, not `IDisposable`/`IAsyncDisposable` and
not `GCHandle` (D6). Its type is a class (not a record, struct or record struct), has no `[Serializable]`,
`[StructLayout]` or `DebuggerDisplay` naming the field (`{_f`), is not an EF Core entity, and has no part in a
`*.razor.cs` or `*.cshtml.cs` file (D7).

References (`MemberReferences.Of`, every part): at least one is not a `Write` or `NameOf`; every one is through
`this` (the operation check of §1), outside any lambda, local function, query, `catch`, filter or `finally`
(`Liveness.IsOpaque`), not `ref`, `out` or `in`, not under `ref` (a ref local or ref return) or `&`, and inside a body
`BodyGraphs.Create` builds a graph for (method, constructor, destructor, operator, accessor, expression-bodied
property or indexer).

Reported when, for every member that names it, `Liveness.Analyze(graph, fields: F, barrier: B)` shows:
- F is not live at entry (no path reads the value the member found);
- F is not in `CrossBarrier` (no read after a barrier is reached without a fresh store, D2);
- no store to F is dead (every value the member stores, it reads, D5).

Barriers `B` (D2): an invocation whose instance is `this` (`M()`, `this.M()`, `base.M()`); a property or indexer
reference on `this` that is not an auto-property (`DataTypes.IsAutoProperty`); an invocation of a delegate-typed field
or event of the type; any invocation or object creation with `this` as an argument; `await`; `yield return`.

A field initializer is allowed: no member reads its value, so the fix drops it. Finding on the field's identifier;
detail "Every use is a local in `Scale`." (members in source order, at most three, then "and N more"). No replacement:
the fix touches every member that uses the field.

`field-used-as-local` is on by default (D12).

### 3. `prefer-async-overload` (Symbol)

An invocation of a method `m` (the unreduced original definition) whose innermost enclosing function is `async`
(the test moved out of `PreferAwaitablePattern`), not inside a `lock` in that function, where:
- `m`'s name does not end in `Async` and its return type is not `Task`, `Task<T>`, `ValueTask` or `ValueTask<T>`;
- a twin `a` named `m.Name + "Async"` exists among `Overloads` (the type, and its bases for an instance method; for an
  extension method, its static class), accessible at the call, not `[Obsolete]`, of the same static-ness and
  type-parameter count, whose parameters are `m`'s (`SameParameter`) optionally followed by one `CancellationToken`,
  and whose return type is `Task`/`ValueTask` for a `void` `m`, `Task<T>`/`ValueTask<T>` for an `m` returning `T`
  (same displayed `T`);
- the call is not exempt (D9): its receiver's type is not `MemoryStream`, `StringReader` or `StringWriter` (or
  derived), the receiver is not `Console.Out`/`Console.Error`, `m` is not on `XmlReader`/`XmlWriter` (their async
  methods throw unless the settings set `Async = true`), not EF Core's `DbContext`/`DbSet<T>` `Add`/`AddRange` (EF's
  docs: use the sync form), not on `Task` (`prefer-awaitable` owns `Wait`), and the enclosing method is not `a` itself
  or an override or implementation of a method named `a.Name` (a sync fallback inside the twin would recurse).

Cross-type twins (`Enumerable.ToList` → EF's `ToListAsync`) are not matched (D10). Finding on the invocation; detail
"`ReadAllTextAsync` takes the same arguments." Replacement (D11): the call with the name changed to `a.Name`, the
in-scope token (`TokenInScope`) appended when `a` ends with a `CancellationToken` and the call has one, prefixed with
`await`; parenthesized unless the call is a whole initializer, argument, return value, arrow body or statement (the
`ResultReplacement` contexts).

### 4. `no-empty-collection-access` (only if D1 takes the alternative)

A forward must-analysis, `Dataflow/EmptyLocals.cs`, over each body graph: the state is the set of locals definitely
empty; the entry is empty; joins intersect. A simple store to a local of an empty creation adds it: `new List<T>()`,
`new List<T>(capacity)`, `new Dictionary<K, V>()`, `HashSet`, `Queue`, `Stack`, `[]`, `new T[0]`, `Array.Empty<T>()`,
`Enumerable.Empty<T>()` (`EmptyValues.Is` widened to capacity arguments). Any other reference to the local removes
it, except as the receiver of the throwing reads below; a `Count`, `Length` or `Any()` test removes it too, since the
graph does not prune the branch the test guards. Locals named opaquely (`Liveness.IsOpaque`) and `ref` locals are
never tracked.

Reported: a read that throws on an empty collection while its local is in the set: an indexer get, `First()`,
`Last()`, `Single()`, `ElementAt()`, `Min()`/`Max()`/`Average()` over non-nullable values, `Aggregate` without a seed,
`Dequeue`, `Peek`, `Pop`. Not reported: `foreach` over it (dead code, not a throw), `FirstOrDefault`, a read after any
`Add`, a pass to a method, an alias, a capture. Finding on the read; no replacement.

### Messages

| Row | Message |
|---|---|
| `field-used-as-local` | This private field never carries a value from one call to the next: every member that uses it writes it before reading it. Use a local variable in each of those members and remove the field; as a field it is shared state that concurrent calls overwrite. |
| `prefer-async-overload` | This async method calls a synchronous method that has an awaitable twin with the same parameters, so the thread blocks on work it could release. Await the `...Async` method instead. |
| `no-empty-collection-access` (D1 alternative) | This collection is empty on every path that reaches here, so this read always throws. Add the elements first, or remove the read. |

## Decisions

Agreed 2026-12-09 (user): every open decision below with its recommendation.

Resolved (user, revival review 2026-12-05): `no-empty-collection-access` Defer "until the flow engine has reaching
definitions" (#7); `field-used-as-local` Defer, "needs dataflow across methods" (#60); `prefer-awaitable`'s "sync
overload when an `...Async` exists" half deferred (#115). Plan 01's conventions (revival = `checks.json` entry, engine
row, fixture; fixtures compile; tests first); taint across methods or files out of scope (`README.md`).

Open:

- **D1. `no-empty-collection-access`** (changes what a Check reports). Recommended: Drop. It needs §4's new
  must-analysis (M-L, about two days with tests) for code that throws on the first run reaching it; a list emptied on
  every path is rare, and the may-be-empty case (filled on one branch) is not reportable. Move it to the theme file's
  "Not worth reviving" table. Alternative: Revive as §4 (Flow), with step 6.
- **D2. What a call between a write and a read means for `field-used-as-local`** (changes what a Check reports).
  `_tmp = a; H(); return _tmp;` with `H` writing `_tmp`: the read sees `H`'s value, so the field does carry a value
  between members. Recommended: the barriers of §2 (calls, non-auto properties and delegate fields on `this`, `this`
  passed out, `await`, `yield return`); a read after one with no fresh store keeps the field. `await` matters for the
  stop-flag loop (`_stop = false; while (!_stop) await ...;` with `Stop()` setting it). Alternatives: every call is a
  barrier (misses `_sb = new StringBuilder(); _sb.Append(s); return _sb.ToString();`); or no barriers (reports the
  `H()` case, where the fix changes behaviour).
- **D3. The `catch` edge fix in `Liveness`** (changes what a Check reports: fewer `unused-assignment` and
  `no-ignored-initial-value` Findings). Recommended: fix it for every user; the two live rows report a store whose
  old value a handler path reads, which is wrong advice today. Alternative: apply it only when `fields` is given, and
  leave the two rows as they are.
- **D4. Static fields** (changes what a Check reports). Recommended: instance fields only, as the write-up says; a
  private static field is more often a deliberate cache, and every static call of the type would be a barrier.
  Alternative: static fields too, with calls to any member of the type as barriers.
- **D5. A store its own member never reads** (changes what a Check reports). Recommended: keep the field (no Finding).
  Such a store is either a signal to another thread or member (`Stop() => _stop = true`) or a keep-alive
  (`_timer = new Timer(...)`); "use a local" is the wrong fix for both. Alternative: ignore dead stores and report.
- **D6. Types that carry lifetime** (changes what a Check reports). Recommended: skip delegate, `IDisposable`,
  `IAsyncDisposable` and `GCHandle` fields: a delegate handed to native code, a timer or a watcher must outlive the
  call that created it, and a local lets the GC collect it (`unread-private-field` skips disposables for the same
  reason). Alternative: skip disposables only.
- **D7. Types whose fields something else reads** (changes what a Check reports). Recommended: skip records (their
  synthesized `Equals`/`GetHashCode` compare private fields), structs (`ValueType.Equals` compares fields),
  `[Serializable]` and `[StructLayout]` types, EF Core entities, a type with a `DebuggerDisplay` naming the field, and
  types with a part in `*.razor.cs`/`*.cshtml.cs` (markup is not compiled). Alternative: records and structs only.
- **D8. Id of the sync-overload half** (changes what a Check reports). Recommended: a new row `prefer-async-overload`;
  `.Result` is near-certain blocking, a sync twin is not (D9), so a human can disable one without the other, and
  `prefer-awaitable`'s message and Findings stay as plan 31 left them. Alternative: widen `prefer-awaitable`, as the
  theme file and Sonar S6966 have it, and reword its message.
- **D9. `prefer-async-overload` exemptions** (changes what a Check reports). Recommended: §3's list (in-memory
  receivers, `Console.Out`/`Error`, `XmlReader`/`XmlWriter`, EF `Add`/`AddRange`, `Task`, the twin's own body, `lock`).
  Alternative: no type exemptions (CA1849 parity), only the recursion and `lock` skips.
- **D10. Twins on another type** (changes what a Check reports). Recommended: out; `Enumerable.ToList` on an EF query
  vs `EntityFrameworkQueryableExtensions.ToListAsync` needs a pairs table and the query's provider. Alternative: a
  fixed table of EF Core pairs (`ToList`, `First`, `Single`, `Any`, `Count` and their `...OrDefault` forms) when the
  receiver is an `IQueryable` from a `DbSet`.
- **D11. `prefer-async-overload` replacement.** Recommended: `await` the twin, appending the in-scope token when the
  twin takes one, so `prefer-cancellation-token` does not fire on the fixed call. Alternative: no replacement.
- **D12. `field-used-as-local` default** (changes what a Check reports). Recommended: on by default; it states a fact
  about the code (no value crosses calls) and the fix is mechanical, unlike an Opt-in check's design choice.
  Alternative: opt-in (`OptInIds`).

## Implementation steps (one commit each, test-first)

Each Check step: pattern and unit tests, the row with its class, the `checks.json` message, bad and good fixtures in
`fixtures.json`, counts +1 in `CatalogTests.cs`/`QlcheckAppTests.cs`, and the self-scan Findings of that row fixed.

1. **`Liveness`: `catch` handlers** (S, D3). Red in `LivenessTests`: `try { X(); path = "x"; } catch (E) { } Write(path);`
   is live at entry; `n = 1; try { X(); n = 2; } catch (E) { } Write(n);` lists no dead store; a filter handler
   (`catch (E) when (b)`) and a nested try behave the same; `try { path = "x"; } finally { } Write(path);` stays not
   live. `UnusedAssignmentPatternTests` and `IgnoredInitialValuePatternTests` gain the swallowed-`catch` shape as not
   reported; their existing cases stay green. Green: the handler sets in `Analyze` and `Transfer`. Self-scan 0.
2. **`Liveness`: fields of `this` and barriers** (S-M). Red in `LivenessTests`: with `fields`, `_f = 1; return _f;` is
   not live at entry, `return _f;` is, `other._f = 1; return _f;` is (the store is not through `this`),
   `new C { _f = 1 }` is not a store of `this._f`; with a barrier on `H()`, `_f = 1; H(); return _f;` puts `_f` in
   `CrossBarrier` and `_f = 1; Use(_f); H();` does not; without the arguments, results equal today's (the two rows'
   tests unchanged). `BodyGraphsTests`: `BodyGraphs.Create` builds a graph for a method in a second tree of the
   compilation. Green. Self-scan 0.
3. **`field-used-as-local`** (M). Red (`FieldUsedAsLocalPatternTests`): `Scaler._scaled`; a field written on both
   branches of an `if` then read; two members each writing first; a getter `get { _x = 4; return _x; }`; a field with
   an initializer; `_sb = new StringBuilder(); _sb.Append(s); return _sb.ToString();`; a store inside
   `try { _x = a; return _x; } catch (E) { return 0; }`; the two parts of a partial class in two files. Not reported:
   a read before the write on one path; `_count += a`; `_x ??= d`; `_tmp = a; H(); return _tmp;` (D2); the stop-flag
   loop over `await` (D2); `Stop() => _stop = true` alone (D5); `try { X(); _x = 1; } catch (E) { } return _x;` (D3);
   a lambda or local function naming it; `other._x`; `ref _x`, `out _x`, `Interlocked.Increment(ref _x)`; a static,
   `volatile`, attributed or `const` field; a `Timer`, `Action` or `GCHandle` field (D6); a record, a struct, a
   `[Serializable]` class, a `DebuggerDisplay("{_x}")` class, an EF entity (stubs), a `Counter.razor.cs` part (D7);
   a field never read (`unread-private-field`'s); a generated file. Green: `FieldUsedAsLocalPattern` (Flow, D12 default
   on). Fixtures: bad `Scaler` with `_scaled`; good `Scaler` with `var scaled`. Self-scan 0 (prototype: 0).
4. **Shared async queries** (S). Red (`AsyncFunctionsTests`): the innermost function of a node in an async method,
   async lambda, async local function, sync lambda inside an async method; `InLock`. Green: `Queries/AsyncFunctions.cs`
   (`Innermost`, `IsAsync`, `InLock`) moved from `PreferAwaitablePattern`; `Queries/Overloads.cs` (`Of`,
   `SameParameter`, `TokenInScope`) moved from `PreferCancellationTokenPattern`; both patterns call them and their
   tests stay green. Self-scan 0.
5. **`prefer-async-overload`** (M, D8-D11). Red (`PreferAsyncOverloadPatternTests`): `File.ReadAllText(path)` in an
   async method (replacement `await File.ReadAllTextAsync(path)`); `stream.Flush()` on a `FileStream`;
   `db.SaveChanges()` on a stub `DbContext` with `SaveChangesAsync(CancellationToken = default)` and a `ct` in scope
   (replacement appends `ct`); `process.WaitForExit()`; `semaphore.Wait()`; an instance twin on a base type; an
   extension twin in the same static class; a call used as a receiver (`(await r.ReadLineAsync()).Trim()` shape);
   an async lambda and an async local function. Not reported: a sync method; a sync lambda inside an async method;
   a call in a `lock`; `Thread.Sleep`; a twin with other parameters (`JsonSerializer.Serialize(obj)`), another return
   type, an `[Obsolete]` or inaccessible twin; `MemoryStream.Write`, `StringWriter.WriteLine`, `Console.Out.WriteLine`,
   `XmlReader.Read`, `DbSet<T>.Add`; `task.Wait()` (`prefer-awaitable`'s); `Read()` inside `ReadAsync` of the same
   type; an EF `ToList()` (D10). Green: `PreferAsyncOverloadPattern` (Symbol). Fixtures: bad
   `File.ReadAllText(path)` in `LengthAsync`; good `await File.ReadAllTextAsync(path)`. Self-scan 0.
   Superseded in part by [plan 40](40-framework-gate-2.md): `NewerTwins` gave way to the generated index of
   framework APIs, asked along the twin's override chain.
6. **`no-empty-collection-access`, only if D1 takes the alternative** (M-L). Red (`EmptyLocalsTests`,
   `EmptyCollectionAccessPatternTests`): `var list = new List<int>(); var first = list[0];`; `First()`, `Max()` and
   `Dequeue()` on an empty local; empty on both branches of an `if`. Not reported: `new List<int> { 1 }`; `Add` on one
   path; the list passed to a method, captured, aliased or `ref`; `foreach`; `FirstOrDefault()`;
   `if (list.Count == 0) return;` before the read. Green: `Dataflow/EmptyLocals.cs` and the Flow row. Self-scan 0.
7. **Self-scan and docs.** `./run .` gives 0 Findings; record any found in test files and fix them. README counts +2
   (446 checks; Symbol 198, Flow 13; +1 Flow more with D1's alternative), and the Flow row's description gains "fields
   that never carry a value between calls". Theme files: `01-placeholders/api-design.md` heading
   `field-used-as-local - revived by plan 39`; `01-placeholders/async-threading.md` heading
   `prefer-awaitable - revived by plan 31 (its sync-overload half by plan 39, as prefer-async-overload)`;
   `01-placeholders/linq-collections.md`: `no-empty-collection-access` moves to "Not worth reviving" with D1's reason
   (or `- revived by plan 39` under the alternative); `revival-review.md` rows #7, #60 and #115 get "→ plan 39". Plans
   index row; plan done.

## Risks

- **Step 1 changes two live rows.** It only removes Findings (a store that a handler path reads), but any test that
  pinned one of those shapes as reported must change; none is known (2026-12-08).
- **Back-references through other objects.** `_tmp = a; _child.Run(); return _tmp;` where `_child` calls back into this
  object and writes `_tmp` is reported; D2 treats only calls on `this` and `this` passed out as barriers. Rare, and
  the Finding is then a real hazard. [Plan 43](43-precision-from-risks.md): no such false positive in 2,112 files; accepted.
- **Readers qlcheck cannot see:** reflection by name, markup other than Razor (a `.xaml` binding needs a property, not
  a field), generated partial parts from package generators (`SdkGenerators.cs:11-12`; most, such as MVVM Toolkit's,
  need an attribute on the field, which D7's attribute rule already skips). [Plan 43](43-precision-from-risks.md): no `.xaml` and no
  reflection on private fields in the corpus; accepted.
- **`prefer-async-overload` noise.** CA1849 is off by default in the .NET SDK for its false positives; D9's list
  covers the known ones (in-memory streams, XML readers, EF `Add`). If a real repository shows more, they are added
  to the exemption list, not suppressed. [Plan 43](43-precision-from-risks.md): 1 Finding, and right, across about 1,800 async
  methods; nothing to add.
- **Cost.** `field-used-as-local` builds graphs only for the members of candidate fields after the cheap filters
  (one `MemberReferences` scan per private instance field, as `unread-private-field` already does).

## Effort

About 3.5 days: steps 1 and 2 a day together, step 3 a day, step 4 two hours, step 5 a day, docs an hour. D1's
alternative adds about two days (step 6).
