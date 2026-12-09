# Plan 31: async and threading: blocking waits, cancellation tokens, iterator validation, `ConfigureAwait`

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 30 (previous plan in the revival chain), 19 (`configure-await-false` skips
the awaits `redundant-task-wrap` reports), 24a (the opt-in mechanism and `Queries/TargetFrameworks.cs`, D2-D3)

## Progress

- **Step 1, `validate-before-yield`:** `ValidateBeforeYieldPattern` (Syntax). A local declaration initialized with
  `?? throw new Argument...Exception` counts as a guard like the assignment form. Self-scan 0.
- **Step 2, `no-delegate-begin-invoke`** (D1 id): `DelegateBeginInvokePattern` (Symbol). D2 through
  `TargetFramework.Parse`: skipped when every csproj target is `NetFramework`; a loose file (no targets) is reported.
  Self-scan 0.
- **Step 2, `no-delegate-begin-invoke`** (D1 id): `DelegateBeginInvokePattern` (Symbol). D2 through
  `TargetFramework.Parse`: skipped when every csproj target is `NetFramework`; a loose file (no targets) is reported.
  Self-scan 0.
- **Step 4, `prefer-awaitable`:** `PreferAwaitablePattern` (Symbol). D8 strips `.ConfigureAwait(...)` from the
  earlier `await` and reuses `LocalFacts.WrittenBetween`; a `Wait` with arguments (timeout, token) gets no
  replacement, since `await` drops its meaning. Self-scan 0.
- **Step 5, `prefer-cancellation-token`:** `PreferCancellationTokenPattern` (Symbol). Overloads are matched on the
  original definition (the unreduced extension method too), parameters by ref kind and displayed type; expanded
  `params` calls through `IInvocationOperation`. Self-scan 0.
- **Step 6, `configure-await-false`:** `ConfigureAwaitFalsePattern` (Symbol, opt-in in `OptInIds`; catalog +1,
  enabled +0). New `Queries/LibraryCode.cs` (D5, cached per compilation); `RedundantTaskWrapPattern.IsCompletedWrap`
  shares D4's skip. The Finding and its replacement are on the whole `await` expression (`await x.ConfigureAwait(false)`)
  so the replacement goes with the reported node. D3 needed no code: `!configure-await-false` turns it on per folder
  (`OptInRunTests`). Self-scan 0; `./run --check configure-await-false .` 0.
- **Step 7, self-scan and docs:** `./run .` 0 and `./run --check configure-await-false .` 0. README 440 checks
  (Syntax 174, Symbol 193, opt-in 3): `configure-await-false` is counted in the opt-in row only, as `testable-clock`
  is, so Symbol grows by 4, not the 5 the acceptance line says. The six headings in
  `01-placeholders/async-threading.md` marked revived (`begin-invoke-end-invoke` names `no-delegate-begin-invoke`);
  plans index row. Plan done.

## Goal

Revive the six Revive rows of `01-placeholders/async-threading.md` (revival review #113-117, #119). Each was removed
in plan 01 as a name-only placeholder:

1. **`begin-invoke-end-invoke`** (reworded, D1): delegate `BeginInvoke`, which throws `PlatformNotSupportedException`
   on .NET Core and .NET 5+.
2. **`configure-await-false`** (opt-in): an `await` of a task without `.ConfigureAwait(...)` in library code.
3. **`prefer-awaitable`**: `.Result` or `.Wait()` on a `Task` inside an async method or lambda.
4. **`prefer-cancellation-token`** (CA2016): a call that leaves out the `CancellationToken` in scope although an
   overload or an optional parameter takes one.
5. **`use-lambda-parameter`**: a `ConcurrentDictionary` factory lambda that captures the outer key instead of using its
   own key parameter.
6. **`validate-before-yield`**: argument validation in a public or protected iterator, which runs only when the
   result is first enumerated.

```csharp
public async Task<string> LoadAsync(string path, CancellationToken ct)
{
    var text = File.ReadAllTextAsync(path).Result;          // prefer-awaitable; prefer-cancellation-token
    return cache.GetOrAdd(path, p => Parse(path));           // use-lambda-parameter: use `p`
}

public IEnumerable<int> Take(int n)
{
    if (n < 0) throw new ArgumentOutOfRangeException(nameof(n));   // validate-before-yield: runs on first MoveNext
    for (var i = 0; i < n; i++) yield return i;
}
```

Acceptance:
- Red-first tests for each reported and skipped shape; compiling bad and good fixtures (G1). The bad fixture of
  `configure-await-false` compiles as a library, which `CSharpCompilations.Create` already does.
- Counts +6 (Symbol +5, Syntax +1); five on by default, `configure-await-false` opt-in (catalog +6, enabled +5).
- Self-scan recorded (expected 0: qlcheck has no `async` method, no `CancellationToken` parameter, no delegate
  `BeginInvoke`, one `GetOrAdd` whose lambda already uses its key (`SdkGenerators.cs:57`), and no iterator that throws).
  `./run --check configure-await-false .` recorded too (expected 0).

## Current state

- **Out of scope:** `validate-before-async` (#118, Drop: callers almost always await at once, so the deferred
  exception surfaces in the same place). `prefer-awaitable`'s "sync overload when an `...Async` exists" half is
  deferred (#115).
- **Ids:** none of the six is in `checks.json`.
- **Live async rows:**
  - `no-blocking-async` (`SymbolEngine.cs:48`, `SymbolPatterns.cs:402-403`): every `TaskAwaiter.GetResult()` call,
    so `GetAwaiter().GetResult()` stays there (resolved).
  - `no-blocking-async-function` (plan 34, step 4): `Wait`, `WaitAll`, `WaitAny` and `Task<T>.Result`, by symbol, only
    inside an Azure Function class (`QuietPatterns.IsAzureFunctionMember`). It overlaps `prefer-awaitable` only
    there (D6).
  - `redundant-task-wrap` (`SymbolEngine.cs:98`, plan 19): `await Task.FromResult(e)`, `await Task.CompletedTask` and
    their `ValueTask` forms (D4).
  - `async-not-void`, `async-name-suffix` (`SymbolEngine.cs:11-12`), `consume-valuetask` (`:21`, `ValueTask.AsTask()`),
    `task-not-null` (`:112`) and `no-async-identifier` (`SyntaxEngine.cs:62`, an identifier named `async` or `await`,
    `StylePatterns.cs:213-216`): none reports these shapes.
  - Plan 03's flow lock rows (`FlowEngine.cs:11`, `:16`, `:19`) track `Monitor`, `ReaderWriterLock(Slim)`,
    `SemaphoreSlim.Wait|WaitAsync` and others (`Dataflow/LockFlow.cs:24-49`). No shared shape: `SemaphoreSlim.Wait()` is
    not a `Task`, and `WaitAsync(ct)`, the `prefer-cancellation-token` fix, still matches their acquire pattern.
  - `validate-public-arguments` (`FlowEngine.cs:20`) asks a public method in nullable-disabled code to check a
    parameter before dereferencing it. In an iterator, a check added there is what `validate-before-yield` reports;
    the split it asks for (validate, then return a local iterator) satisfies both.
- **Opt-in Checks:** `CatalogCheck.OptInIds` (`CatalogCheck.cs:8-11`) holds only `coverage`. `CheckDiscovery.TrySelect`
  adds an opt-in Check when its id is in `EnableIds` (`Run/CheckDiscovery.cs:40`), and only `--coverage` fills that
  list (`Cli/Cli.cs:101-102`). `--check <id>` runs only the named Checks. So today the only way to run an opt-in
  catalog Check is alone or with other named ones (D3). Plan 24a brings back `testable-clock` as opt-in "next to
  coverage" (plan 01, D6) and meets the same question first (its D2: `!id` in a `.qlcheck_disable` turns an opt-in
  Check on for a folder tree).
- **"Library" from `OutputKind`.** Since plan 33 a Web, Worker or BlazorWebAssembly project with no `<OutputType>`
  compiles as an `Exe`, as its SDK builds it; files outside a csproj compile as a library
  (`CSharpCompilations.cs:22-29`). Test projects stay libraries (plan 33, D4), though their test SDK builds them as
  `Exe`, so D5's test-framework clause is still needed. `Compilation.GetEntryPoint` returns null for any library-kind compilation,
  even one with a `static Main` (checked with Roslyn 5.9, 2026-12-08), so it cannot tell an app from a library here
  (D5). A compilation holds every loaded file of the project, `--uncommitted` included (it filters Findings, not
  files: `QlcheckApp.cs:37`).
- **Test code:** `ctx.IsTestFile` is a path test (`Scan/TestPaths.cs:10`, `WalkContext.cs:31`); `Queries/TestMethods.cs`
  knows the xunit, NUnit and MSTest attributes. Nothing knows whether a compilation is a test project
  (`CsprojReader.IsTestProject` serves only the `coverage` Check).
- **Target framework:** compilations use the running runtime's references, not the project's target, and
  `ProjectSettings.TargetFrameworks` feeds only `HasNullableAnnotatedTarget`, so today a row cannot tell a .NET
  Framework project (where delegate `BeginInvoke` works) from a .NET one. Plan 24a (its D4) adds
  `Queries/TargetFrameworks.cs` over the csproj target frameworks (D2).
- **Helpers to reuse:** `Symbols.Is`/`QualifiedName` (`Queries/Symbols.cs:65`, `:78`), `LocalFacts.WrittenBetween`
  (`Queries/LocalFacts.cs:51`), `model.IsAccessible`, `ctx.ReportWith` for replacements.
- **Theme-file claims that no longer hold:** the removed-row line numbers are stale; `use-lambda-parameter` lists
  `TryUpdate`, which takes no lambda; the shared argument-throw helper it planned for `validate-before-async` and
  `validate-before-yield` has one user left, so it stays private to the pattern.

## Design

### 1. `begin-invoke-end-invoke` (Symbol, reworded)

An invocation whose method is `BeginInvoke` on a delegate type (`ContainingType.TypeKind == Delegate`; the compiler
declares it on every delegate). `Control.BeginInvoke` and `Dispatcher.BeginInvoke` are methods of classes and never
match (resolved). Reported whether or not `EndInvoke` follows; .NET Framework-only projects as D2 decides. Finding
on the invocation; no replacement: a callback or state argument changes the shape of the fix.

### 2. `configure-await-false` (Symbol, opt-in)

An `await` (not `await foreach` or `await using`, D7) whose operand's type is `Task`, `Task<T>`, `ValueTask` or
`ValueTask<T>` by qualified name, so `ConfiguredTaskAwaitable`, `Task.Yield()` and custom awaitables are not
candidates. Skipped: operands `redundant-task-wrap` reports (D4), test files and test projects, and any file of a
compilation that is not a library (D5). Finding on the `await`; replacement: the operand followed by
`.ConfigureAwait(false)` (parenthesised unless it is a primary expression). Added to `OptInIds`.

### 3. `prefer-awaitable` (Symbol)

`t.Result` (the property) or `t.Wait(...)` (any overload) where `t`'s type is `System.Threading.Tasks.Task` or derives
from it, and the innermost enclosing function (method, local function, lambda or anonymous method) is `async`. A
synchronous lambda inside an async method cannot `await` and is not reported. Skipped (D8): `.Result` on a local,
parameter or field that was awaited earlier in the same function, directly or as an argument of an awaited
`Task.WhenAll`/`Task.WhenAny`, and not written since. Finding on the member access or the call. Replacement:
`await t` for `.Result` used as a whole initializer, argument, return value or statement, `(await t)` elsewhere; `await
t;` for `t.Wait();` as a statement; none for a `Wait` whose result is used, or inside a `lock` (where `await` does not
compile). `GetAwaiter().GetResult()` stays with `no-blocking-async` (resolved).

### 4. `prefer-cancellation-token` (Symbol)

An invocation inside a function that has a `CancellationToken` in scope (D9) where either:
- the called method has an optional `CancellationToken` parameter that the call leaves out; or
- the method's type (its base types too, for an instance method) has an accessible overload with the same name, the
  same parameters and one more `CancellationToken` parameter at the end.

Not reported: a call that passes any token or `CancellationToken.None`/`default` explicitly, a call in its expanded
`params` form, and a call inside a lambda converted to an expression tree (an EF query predicate). Finding on the
invocation; replacement: the call with `<parameter name>: <token>` appended as a named argument, which is valid after
any argument list. The detail names the token.

### 5. `use-lambda-parameter` (Symbol)

`GetOrAdd` or `AddOrUpdate` on `System.Collections.Concurrent.ConcurrentDictionary<TKey, TValue>` (or a subclass)
whose `key` argument is a simple name (a local, parameter, field or property), and a factory lambda argument
(`valueFactory`, `addValueFactory`, `updateValueFactory`) whose first parameter is named (not `_`) and whose body
reads that same symbol (D10). Finding on the lambda; replacement: the lambda with those reads renamed to its
parameter.

### 6. `validate-before-yield` (Syntax)

A `public`, `protected` or `protected internal` method (resolved) whose body contains `yield return` or `yield break`
outside nested lambdas and local functions, async iterators included. Reported: each guard statement at the top
level of the body before the first `yield` (D11): `if (...) throw new Argument...Exception(...)`, a call to
`ArgumentException`/`ArgumentNullException`/`ArgumentOutOfRangeException.ThrowIf...`, or an assignment with
`?? throw new Argument...Exception(...)`. A throw inside a loop is not reported. Finding on the guard statement; no
replacement.

### Test and generated code

Test files are included (plan 19, D7) by every row except `configure-await-false` (resolved). Generated code is not
special-cased: none of these shapes is typical of generator output.

### Messages

| Row | Message |
|---|---|
| `begin-invoke-end-invoke` | Do not call `BeginInvoke` on a delegate: on .NET Core and .NET 5+ it throws `PlatformNotSupportedException`. Run the work with `Task.Run(() => ...)` and await the task. |
| `configure-await-false` | Add `.ConfigureAwait(false)` to this `await`: library code should not resume on the caller's synchronization context, which costs a thread hop and can deadlock a caller that blocks on the result. Leave it out only where the code after the `await` needs that context. |
| `prefer-awaitable` | Do not block on a task inside an async method: `.Result` and `.Wait()` hold the thread until the task finishes and can deadlock under a synchronization context. `await` the task instead. |
| `prefer-cancellation-token` | Pass the `CancellationToken` that is in scope to this call: it takes one, and without it the work goes on after the caller has been cancelled. |
| `use-lambda-parameter` | Use the factory's key parameter instead of the outer key variable: capturing the variable allocates a closure on every call. |
| `validate-before-yield` | This argument check does not run when the method is called, only when the result is first enumerated, because the method is an iterator. Validate in a method without `yield` and return the result of a private iterator (a local function) that does the `yield`. |

## Decisions

Resolved:

- **`begin-invoke-end-invoke` is reworded** to "do not use delegate `BeginInvoke`" (it throws
  `PlatformNotSupportedException` on .NET Core; use `Task.Run`), and `Control`/`Dispatcher.BeginInvoke` are skipped
  (user, revival review 2026-12-05).
- **`configure-await-false` is opt-in, off by default,** and reports only in non-test compilations with no entry point
  (user, revival review 2026-12-05).
- **`prefer-awaitable` covers `.Result`/`.Wait()` on a `Task` inside async methods and lambdas;**
  `GetAwaiter().GetResult()` stays with live `no-blocking-async`; the "sync overload when an `...Async` exists" half is
  deferred (user, revival review 2026-12-05).
- **`prefer-cancellation-token` is revived as planned (CA2016):** only when a token is in scope and an overload takes
  one (user, revival review 2026-12-05).
- **`use-lambda-parameter` is revived as planned** (user, revival review 2026-12-05).
- **`validate-before-yield` covers public and protected members** (user, revival review 2026-12-05).
- **`validate-before-async` is dropped** (user, revival review 2026-12-05).
- **One theme file per plan, S-sized Checks first** (plan 01, D9); **fixtures compile and `good` is not an empty
  template** (plan 01, D3: guards G1 and G3).

Agreed with the recommendation (user, 2026-12-08):

- **D1. Id of the reworded `BeginInvoke` Check.** Recommended: `no-delegate-begin-invoke`, since the Check no longer
  asks for an `EndInvoke` and the id is not in use yet. Alternative: keep `begin-invoke-end-invoke`, matching the
  theme file and the review.
- **D2. .NET Framework projects.** Recommended: when plan 24a's `Queries/TargetFrameworks.cs` exists, skip a project
  whose every target is .NET Framework (`net4x`), where the call works; report everywhere else, `netstandard`
  included, since such a library also runs on .NET. Without that query, report in every project. Alternative: report
  in every project anyway: on .NET Framework the APM pattern is still replaced by `Task.Run`.
- **D3. How `configure-await-false` is turned on.** Recommended: the mechanism plan 24a settles on for
  `testable-clock` (its D2, agreed: `!id` in a `.qlcheck_disable`, so here `!configure-await-false`), with no new
  code here.
  Alternatives: a repeatable `--enable <id>` (`EnableIds` already reaches `CheckDiscovery`); or
  `--check configure-await-false` only, which runs it without the default Checks.
- **D4. Overlap with `redundant-task-wrap`.** Recommended: skip the awaits it reports (`Task.FromResult`,
  `Task.CompletedTask` and their `ValueTask` forms): the fix there removes the `await`. Alternative: report both.
- **D5. What "library" means.** Recommended: the compilation's `OutputKind` is a library, no tree in it has a
  top-level statement or a `static Main`, it references no test framework (`xunit.core`, `xunit.v3.core`,
  `nunit.framework`, `Microsoft.VisualStudio.TestPlatform.TestFramework`, `TUnit.Core`), and the file is not a test
  file; computed once per compilation. Alternatives: `OutputKind` only (a test project still looks like a library,
  plan 33 D4); or `GetEntryPoint` (null for every library-kind compilation, so useless here).
- **D6. `.Wait()`/`.Result` and `no-blocking-async-function`.** Since plan 34 that row reports blocking waits only in
  Azure Function classes, so an async member of a Function class that blocks gets two Findings. Recommended: accept
  it (both fixes are `await`), as plan 19 did for `no-null-and-is`. The follow-up this decision first recorded (the
  row's message/scope mismatch) was plan 34's step 4. Alternative: `prefer-awaitable` skips Function classes.
- **D7. `await foreach` and `await using`.** Recommended: not in this plan; they need `ConfigureAwait` on the
  enumerable or the disposable, a different fix. Alternative: report them too.
- **D8. `.Result` on a task already awaited.** `await Task.WhenAll(a, b); var x = a.Result;` is a common, non-blocking
  idiom. Recommended: skip it, as above. Alternative: report it; `await a` is as cheap and says the same.
- **D9. Which tokens are in scope.** Recommended: `CancellationToken` parameters of the enclosing functions, the
  nearest first, as CA2016 does; skip when the nearest function has two. Alternative: also locals and fields of type
  `CancellationToken`, and `cts.Token`, which CA2016 leaves out.
- **D10. `use-lambda-parameter` with other captures.** Recommended: report every read of the key in the factory, as
  planned; the message is about the key. Alternative: only when the key is the lambda's only capture, so the fix
  always removes the closure.
- **D11. Which validation `validate-before-yield` reports.** Recommended: guard statements at the top of the body
  before the first `yield`; a throw inside a loop checks elements and cannot move before the iteration. Alternative:
  every `Argument...Exception` throw in the iterator, as the theme file says.

## Implementation steps (one commit each, test-first)

1. **`validate-before-yield`.** Red: `if (n < 0) throw new ArgumentOutOfRangeException(...)`,
   `ArgumentNullException.ThrowIfNull(x)`, `ArgumentOutOfRangeException.ThrowIfNegative(n)`,
   `_x = x ?? throw new ArgumentNullException(...)` before a `yield return` in public, protected and
   `async IAsyncEnumerable` methods; two guards give two Findings. Not reported: a private or internal iterator, a guard
   after the first `yield`, a throw inside a loop, an `InvalidOperationException`, a non-iterator method, a `yield` only
   in a local function (the outer method validates correctly). Green: pattern, row (Syntax class), message, fixtures,
   counts +1.
2. **`begin-invoke-end-invoke`** (or its D1 id). Red: `work.BeginInvoke(null, null)` on a `Func<int>`, a custom
   delegate, with and without `EndInvoke`. Not reported: a class with its own `BeginInvoke` (stub `Control`), a
   `BeginInvoke` extension method, `Task.Run`. Green: pattern, row (Symbol), message, fixtures, counts +1.
3. **`use-lambda-parameter`.** Red: `GetOrAdd(key, k => Load(key))`, `AddOrUpdate(key, k => 1, (k, v) => v + key)`
   (one Finding per lambda), a field key; the replacement uses `k`. Not reported: `k => Load(k)`, `_ => Load(key)`, a
   key expression such as `user.Id`, a `Dictionary`, a lambda that does not read the key. Green: pattern, row (Symbol),
   message, fixtures, counts +1.
4. **`prefer-awaitable`.** Red: `.Result` and `.Wait()` in an async method, an async lambda and an async local
   function; `Task<T>.Result` in an initializer (replacement `await t`) and in a member access (`(await t).Length`);
   `t.Wait()` as a statement (replacement `await t;`). Not reported: a sync method, a sync lambda in an async method,
   `GetAwaiter().GetResult()`, `.Result` after `await t` or `await Task.WhenAll(t, u)`, a `Result` property on a
   non-task type. In a `lock`, reported without a replacement. Green: pattern, row (Symbol), message, fixtures,
   counts +1.
5. **`prefer-cancellation-token`.** Red: `File.ReadAllTextAsync(path)` and `Task.Delay(1)` with a `ct` parameter; an
   optional token left out (`ToListAsync()` on a stub); a token from an enclosing method used in a lambda; the
   replacement appends `cancellationToken: ct`. Not reported: no token in scope, `CancellationToken.None` passed, a
   method with no token overload, two token parameters, a token local only, a call in an expression-tree lambda, an
   inaccessible overload. Green: pattern, row (Symbol), message, fixtures, counts +1.
6. **`configure-await-false`.** Red: `await File.ReadAllTextAsync(p)` and `await vt` (a `ValueTask<int>`) in a
   library compilation; the replacement appends `.ConfigureAwait(false)`. Not reported: `.ConfigureAwait(false)` or
   `(true)` already there, `await Task.Yield()`, `await Task.CompletedTask`, a compilation with top-level statements, a
   `static Main`, a console `OutputKind`, a referenced test framework, a test file. The row is opt-in: a default run
   does not report it; `--check configure-await-false` and the D3 mechanism do. Green: pattern, row
   (Symbol), `OptInIds`, message, fixtures, counts: catalog +1, enabled +0.
7. **Self-scan and docs.** `./run .` and `./run --check configure-await-false .`, record both (expected 0); README
   counts +6 (Symbol +5, Syntax +1; `configure-await-false` also in the opt-in row, as plan 24a lists `testable-clock`);
   the six section headings in `01-placeholders/async-threading.md` get "- revived by plan 31"; plans index row; plan
   done.
