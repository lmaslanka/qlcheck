# Plan 20: required and optional lookups, the judgment calls

Status: Done 2026-11-30 (agreed 2026-11-30, drafted 2026-11-29) · Depends on: 18 (the Lookup terms and `Queries/Lookups.cs`)

## Progress

- **Step 1, `LogCalls`** (2026-11-30): `Queries/LogCalls.Is` resolves the call (the `ReducedFrom` method for an
  extension) and accepts Microsoft.Extensions.Logging (`Log` on an `ILogger`, `Log...` in `LoggerExtensions`,
  `[LoggerMessage]`), Serilog level methods (`Write`, `Verbose` ... `Fatal`) on `Serilog.ILogger` or the static
  `Serilog.Log`, and NLog level methods (`Log`, `Trace` ... `Fatal`, `ConditionalDebug`/`ConditionalTrace`) on an
  `NLog.ILoggerBase`. `BeginScope`, `IsEnabled`, `ForContext` and flushing are not log calls. Stubs for the three
  libraries are in `tests/Qlcheck.Tests/Catalog/LoggingStubs.cs`. Change from the design: `LogPatterns` is not
  switched. Its rows match any interface named `ILogger` by name, on purpose, so they still work where the logging
  types do not resolve, and their fixtures use such a home-made `ILogger`. Moving them to `LogCalls` would narrow
  them and break those fixtures. Self-scan 0.
- **Step 2, `lookup-silent-fallback`:** `LookupSilentFallbackPattern` reads the null branch of an `if` on
  `Lookups.Result` and classifies each statement: a signal (a `LogCalls` log, a `return` of an empty value), a jump
  (`continue`, `break`, `return;`), a substitute (a call-free assignment to the tested local), or anything else, which
  rules the branch out. Empty values: `null`, `default`, `""`, `string.Empty`, `[]`, `Array.Empty`,
  `Enumerable.Empty`, a new `IEnumerable` with no arguments or elements, and `Task`/`ValueTask.FromResult` of one;
  `!` and parentheses are looked through. The D2 nullable return reads the enclosing function's type (`T` of an async
  `Task<T>`). The first self-scan reported `if (disposeMethod is null) continue;` in
  `ResourcePatterns.DisposeOwnMembers`, a filter on an optional lookup; decided D8 and D9 with the user, not
  suppressed. Test files are skipped, following plan 18's lookup rows (the plan did not say). Catalog 339, enabled
  338. Self-scan 0.
- **Step 3, `catch-hides-failure`:** `CatchHidesFailurePattern` takes an unfiltered `catch` or a `catch` whose type
  resolves to `System.SystemException`, never one `no-catch-exception` reports (its `CatchFacts.CatchType` name test,
  so `catch (System.Exception)` is left to it too), with statements and no `throw`. "Returns a default value": the
  last statement returns an `EmptyValues` value (the step 2 test, moved to `Queries/EmptyValues.cs` and shared).
  "Logs and carries on": a `LogCalls` log in the block, a last statement that falls through or is `continue`,
  `break` or a plain `return;` (added by analogy with D9), and a Lookup (`Lookups.Kind`) in the `try` block. Entry
  points: a static `Main` (and top-level statements), an `ExecuteAsync` override on a `BackgroundService`,
  `InvokeAsync` on an `IMiddleware`, `Invoke`/`InvokeAsync` taking an `HttpContext`, `TryHandleAsync` on an
  `IExceptionHandler`, and plan 12's `QuietPatterns.IsAzureFunctionMember`. Test files are skipped, as in step 2.
  Catalog 340, enabled 339. Self-scan 0.
- **Step 4, self-scan and docs:** `./run .` gives 0 Findings. The one Finding the new rows raised on qlcheck (a
  filter on an optional lookup in `ResourcePatterns`) led to D8 instead of a code change. README counts 344 (Symbol
  115) with `lookup-silent-fallback` as a sample row; `ideas.md` points here (`first-picks-a-duplicate` was already
  marked dropped).

## Goal

Plan 18 enforces the mechanics of required and optional lookups where the code shows them. This plan adds the Checks
that cannot know the answer and must **ask** (`ideas.md`, suggested order 5): they report code where a missing object
is quietly absorbed, and their messages tell the agent to confirm with the user whether the lookup is required or
optional, then either make it required with `Single` (plan 18, D7) or return something the caller can act on.

1. **`lookup-silent-fallback`**: an `...OrDefault`/`Find` result is null-checked, and the null branch only logs,
   returns `null`/`default`/an empty value, `continue`s, or substitutes a default, so execution carries on as if
   nothing happened.
2. **`catch-hides-failure`**: `ideas.md`'s `catch-returns-default` and `catch-log-around-lookup` built as one Check,
   as `ideas.md` asks. A catch-all that returns a default, or that logs and carries on around a lookup, hides the
   failure from the global handler.

`ideas.md`'s third judgment call, `first-picks-a-duplicate`, is dropped (D6).

Acceptance:
- Red-first tests for each reported and skipped shape; compiling bad and good fixtures (stubs for
  `Microsoft.Extensions.Logging`, Serilog, NLog, EF Core and ASP.NET Core where needed).
- Counts +2 (Symbol class).
- Each message says the call is a judgment and tells the agent to ask the user before changing behaviour, like
  `jwt-strong-signature`.
- Self-scan recorded.

## Current state

- Plan 18 provides `Lookups.Kind` and `Lookups.Result` and the glossary terms.
- Related rows: `no-ignored-exception` (an **empty** catch), `no-catch-exception` (any `catch (Exception)`),
  `log-or-rethrow` (log **and** rethrow), `catch-only-rethrow`, `azure-function-error-handling` and
  `azure-function-logs-failure` (plan 12: a Function entry point must catch and log). None reports a catch that
  swallows a failure behind a default value.
- `LogPatterns.IsLoggerCall` matches one exact `ILogger` method name and is private; this plan needs "any logging
  call", so a shared query is added.

## Design

### Shared: logging calls (`Queries/LogCalls.cs`)

`LogCalls.Is(model, invocation)`, resolved by symbol (D5):
- Microsoft.Extensions.Logging: a method on `Microsoft.Extensions.Logging.ILogger`, an extension in
  `LoggerExtensions`, or a method marked `[LoggerMessage]` (source-generated logging);
- Serilog: a method on `Serilog.ILogger`, or a static method of `Serilog.Log`;
- NLog: a method on `NLog.ILogger`, `NLog.ILoggerBase` or `NLog.Logger`.

Other logging libraries (log4net, `Console`, `Debug`, `Trace`) are not recognised. `LogPatterns` switches to it where it
means "any log call".

### 1. `lookup-silent-fallback`

A null test of `Lookups.Result` (an `OrDefault` lookup, directly, awaited or through a local): `x is null`,
`x == null`, or `x is not null`/`x != null` with an `else`. Its **null branch** is reported when every statement in it
is one of:
- a logging call;
- `continue`, `break` or a plain `return;` (D9), or nothing more (the branch falls through to the code after the `if`);
- `return null;`, `return default;` or `return` of an empty value (`[]`, `Array.Empty`, `Enumerable.Empty`,
  `new List<T>()`, `string.Empty`, `Task.FromResult<T>(null)`);
- an assignment of a substitute to the tested variable.

and the branch has at least one log or empty-value return. A bare `continue`, `break` or `return;` with no log is not
enough (D8): it is how code skips what an optional lookup does not find. Two more shapes are left out on purpose
(D2): `return null;` alone from a method whose return type is annotated nullable (`User?`), which passes an optional
lookup on to a caller that can see it in the type; and a substitute assignment with no log (`settings ??= new()`),
which is how optional configuration gets its default.

Not reported: any `throw`, a return of anything else (`NotFound()`, `Result.Fail(...)`, a created value), or a branch
that calls a method other than a logger. Finding on the null test.

### 2. `catch-hides-failure`

A `catch` with no filter that catches `SystemException` or has no type, whose block has at least one statement, no
`throw`, and:
- ends with a `return` of `null`, `default` or an empty value (with or without logging) — `catch-returns-default`; or
- logs and then falls through, `continue`s or `break`s, while its `try` block contains a Lookup (plan 18) —
  `catch-log-around-lookup`. Without a lookup, log-and-continue is normal in batch loops and is not reported (D3).

Not reported: a catch that `no-catch-exception` already reports, an unfiltered `catch (Exception ...)` by the same test
(`CatchFacts.CatchType(node) == "Exception"`), so a catch gets one of the two Findings, never both (D7). Not reported
either where catching everything is the job (D4): `Main`; an override of
`Microsoft.Extensions.Hosting.BackgroundService.ExecuteAsync`; `IMiddleware.InvokeAsync` and conventional middleware
(`Invoke`/`InvokeAsync` taking an `HttpContext`); `IExceptionHandler.TryHandleAsync`; and Azure Function entry points
(plan 12 requires their top-level catch). Empty catch blocks are left to `no-ignored-exception`.

Finding on the `catch` keyword, with a detail naming the shape ("returns a default value" / "logs and carries on").

### Messages

| Row | Message |
|---|---|
| `lookup-silent-fallback` | A missing result is handled here as if nothing happened. Ask the user whether this lookup is required or optional. Required: use `Single`, which throws when the object is missing. Optional: return something the caller can act on (`NotFound()`, a result type, or `null` from a method whose return type says it can be null). |
| `catch-hides-failure` | This catch-all hides the failure from callers and from the global exception handler. Ask the user whether the failure is expected here. If not, let the exception propagate, or catch only the specific exception you can handle. If it is, return something the caller can act on instead of a default value. |

## Implementation steps (one commit each, test-first)

1. **`LogCalls`.** Red: `ILogger.Log`, `LogWarning` (extension), a `[LoggerMessage]` partial method, Serilog's
   `Log.Warning` and `ILogger.Error`, and NLog's `Logger.Warn` and `ILogger.Error` are logging calls;
   `Console.WriteLine` and a user `Log` method are not. Stubs for Serilog and NLog live in the tests. Green: the query; `LogPatterns` uses it where it means any log
   call, and its tests stay green.
2. **`lookup-silent-fallback`.** Red: log-only, log-and-continue, log-and-`return;`, `return null` from a
   non-nullable method, `return []`, log-and-substitute are reported, directly and through a local; `throw`,
   `return NotFound()`, `return null` from a `User?` method, `settings ??= new()`, a bare `continue`/`break`/`return;`,
   and a branch with another call are not. Green: pattern,
   row, fixture, counts +1.
3. **`catch-hides-failure`.** Red: `catch { log; return null; }`, `catch (SystemException) { return []; }`,
   `catch { log; continue; }` around a `FirstOrDefault`; not: `catch (Exception) { log; return null; }` (left to
   `no-catch-exception`, D7), a catch that throws, an empty catch, a specific exception type, a filtered catch,
   log-and-continue with no lookup in the `try`, and each exempt entry point (`Main`, `ExecuteAsync`, middleware,
   `TryHandleAsync`, a `[Function]` method). Green: pattern, row, fixture,
   counts +1.
4. **Self-scan and docs.** `./run .`; README counts and sample rows; `ideas.md` points here and marks
   `first-picks-a-duplicate` dropped; plan done.

## Files touched

- New: `Catalog/Queries/LogCalls.cs`, `Catalog/LookupSilentFallbackPattern.cs`, `Catalog/CatchHidesFailurePattern.cs`,
  their tests, Serilog and NLog test stubs.
- Changed: `LogPatterns.cs`, `SymbolEngine.cs`, `checks.json`, `fixtures.json`,
  `CatalogTests.cs`, `QlcheckAppTests.cs`, `README.md`, `ideas.md`, `docs/plans/README.md`.

## ADR needed?

No. Judgment-call messages follow the `jwt-strong-signature` precedent.

## Risks

- **Asking too often.** These rows tell the agent to ask the user. If real repositories produce many Findings, the
  shapes are narrowed before the rows stay on.
- **Overlap with `no-catch-exception`.** A `catch (Exception)` that hides a failure gets only `no-catch-exception`'s
  generic advice, not this plan's "ask the user" (D7). Where a human has disabled `no-catch-exception`, such a catch
  gets no Finding from either row.
- **Entry-point exemptions are a list.** A top-level handler written another way (a custom message pump, a queue
  consumer) is reported; suppressible.
- **Logging libraries.** Microsoft.Extensions.Logging, Serilog and NLog are recognised (D5). Others, such as log4net,
  are not, so their log-only branches look like a call to other work and are not reported. That errs toward silence.

## Effort

About 2 days: `LogCalls` 1 day (three libraries and their stubs), each Check ½ day, docs an hour.

## Decisions (resolved)

- **D1. One Check, `catch-hides-failure`** (user, 2026-11-30): `catch-returns-default` and `catch-log-around-lookup`
  are one id, with a detail naming the shape ("returns a default value" / "logs and carries on").
- **D2. `lookup-silent-fallback` skips two shapes** (user, 2026-11-30): `return null;` alone from a method whose return
  type is annotated nullable, and a substitute assignment with no log (`settings ??= new()`).
- **D3. Log-and-carry-on in a catch is reported only around a Lookup** (user, 2026-11-30): the `try` block must
  contain one; log-and-continue elsewhere is normal batch code.
- **D4. Five entry points are exempt** (user, 2026-11-30): `Main`, `BackgroundService.ExecuteAsync` overrides,
  middleware (`IMiddleware.InvokeAsync`, conventional `Invoke`/`InvokeAsync` taking an `HttpContext`),
  `IExceptionHandler.TryHandleAsync`, and Azure Function entry points.
- **D5. Logging recognised: Microsoft.Extensions.Logging, Serilog and NLog** (user, 2026-11-30), not the
  recommended Microsoft.Extensions.Logging alone. Resolved by symbol, as in Design, Shared.
- **D6. `first-picks-a-duplicate` is dropped** (user, 2026-11-29). It was the weakest heuristic: a key named `Id`
  says little about uniqueness, and a primary key is already unique in the database.
- **D8. A bare `continue`/`break` is not enough** (user, 2026-11-30, from the step 2 self-scan): the null branch
  needs a log or an empty-value return. `if (x is null) continue;` is how a loop filters on an optional lookup; the
  self-scan reported one such filter in `ResourcePatterns.DisposeOwnMembers`.
- **D9. A plain `return;` counts like `continue`** (user, 2026-11-30): `log; return;` in a method that returns
  nothing is reported (the `void` form of `log; return null;`); a bare `return;` guard is not (D8).
- **D7. `catch-hides-failure` skips what `no-catch-exception` reports** (user, 2026-11-30), not the recommended
  "accept both": an unfiltered `catch (Exception ...)` gets only `no-catch-exception`'s Finding, so this Check reports
  bare `catch` and `catch (SystemException)`.
