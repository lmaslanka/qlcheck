# Plan 20: required and optional lookups, the judgment calls

Status: Draft 2026-11-29 · Depends on: 18 (the Lookup terms and `Queries/Lookups.cs`)

## Progress

Not started.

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
  `Microsoft.Extensions.Logging`, EF Core and ASP.NET Core where needed).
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

`LogCalls.Is(model, invocation)`: a method on `Microsoft.Extensions.Logging.ILogger`, an extension in
`LoggerExtensions`, or a method marked `[LoggerMessage]` (source-generated logging). Other logging libraries are not
recognised (D5). `LogPatterns` switches to it where it means "any log call".

### 1. `lookup-silent-fallback`

A null test of `Lookups.Result` (an `OrDefault` lookup, directly, awaited or through a local): `x is null`,
`x == null`, or `x is not null`/`x != null` with an `else`. Its **null branch** is reported when every statement in it
is one of:
- a logging call;
- `continue` or `break`, or nothing more (the branch falls through to the code after the `if`);
- `return null;`, `return default;` or `return` of an empty value (`[]`, `Array.Empty`, `Enumerable.Empty`,
  `new List<T>()`, `string.Empty`, `Task.FromResult<T>(null)`);
- an assignment of a substitute to the tested variable.

and the branch has at least one log, `continue`/`break`, or empty-value return. Two shapes are left out on purpose
(D2): `return null;` alone from a method whose return type is annotated nullable (`User?`), which passes an optional
lookup on to a caller that can see it in the type; and a substitute assignment with no log (`settings ??= new()`),
which is how optional configuration gets its default.

Not reported: any `throw`, a return of anything else (`NotFound()`, `Result.Fail(...)`, a created value), or a branch
that calls a method other than a logger. Finding on the null test.

### 2. `catch-hides-failure`

A `catch` with no filter that catches `Exception` or `SystemException`, or has no type, whose block has at least one
statement, no `throw`, and:
- ends with a `return` of `null`, `default` or an empty value (with or without logging) — `catch-returns-default`; or
- logs and then falls through, `continue`s or `break`s, while its `try` block contains a Lookup (plan 18) —
  `catch-log-around-lookup`. Without a lookup, log-and-continue is normal in batch loops and is not reported (D3).

Not reported where catching everything is the job (D4): `Main`; an override of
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

1. **`LogCalls`.** Red: `ILogger.Log`, `LogWarning` (extension), a `[LoggerMessage]` partial method are logging calls;
   `Console.WriteLine` and a user `Log` method are not. Green: the query; `LogPatterns` uses it where it means any log
   call, and its tests stay green.
2. **`lookup-silent-fallback`.** Red: log-only, log-and-continue, `return null` from a non-nullable method,
   `return []`, log-and-substitute are reported, directly and through a local; `throw`, `return NotFound()`,
   `return null` from a `User?` method, `settings ??= new()`, and a branch with another call are not. Green: pattern,
   row, fixture, counts +1.
3. **`catch-hides-failure`.** Red: `catch (Exception) { log; return null; }`, `catch { return []; }`,
   `catch (Exception ex) { log; continue; }` around a `FirstOrDefault`; not: a catch that throws, an empty catch, a
   specific exception type, a filtered catch, log-and-continue with no lookup in the `try`, and each exempt entry point
   (`Main`, `ExecuteAsync`, middleware, `TryHandleAsync`, a `[Function]` method). Green: pattern, row, fixture,
   counts +1.
4. **Self-scan and docs.** `./run .`; README counts and sample rows; `ideas.md` points here and marks
   `first-picks-a-duplicate` dropped; plan done.

## Files touched

- New: `Catalog/Queries/LogCalls.cs`, `Catalog/LookupSilentFallbackPattern.cs`, `Catalog/CatchHidesFailurePattern.cs`,
  their tests.
- Changed: `LogPatterns.cs`, `SymbolEngine.cs`, `checks.json`, `fixtures.json`,
  `CatalogTests.cs`, `QlcheckAppTests.cs`, `README.md`, `ideas.md`, `docs/plans/README.md`.

## ADR needed?

No. Judgment-call messages follow the `jwt-strong-signature` precedent.

## Risks

- **Asking too often.** These rows tell the agent to ask the user. If real repositories produce many Findings, the
  shapes are narrowed before the rows stay on.
- **Overlap with `no-catch-exception`.** A `catch (Exception)` that returns a default gives both Findings. They give
  compatible advice (catch something specific, or let it propagate). Accepted (D7).
- **Entry-point exemptions are a list.** A top-level handler written another way (a custom message pump, a queue
  consumer) is reported; suppressible.
- **Logging libraries.** Serilog's static `Log`, NLog and others are not recognised, so their log-only branches look
  like empty branches with fall-through and are not reported. That errs toward silence.

## Effort

About 1.5 days: `LogCalls` ½ day, each Check ½ day, docs an hour.

## Decisions

Resolved:

- **D6. `first-picks-a-duplicate` is dropped** (user, 2026-11-29). It was the weakest heuristic: a key named `Id`
  says little about uniqueness, and a primary key is already unique in the database.

Open (recommendation first):


- **D1. Merge `catch-returns-default` and `catch-log-around-lookup`** into `catch-hides-failure`, as `ideas.md` says.
  Recommended: yes. Alternative: keep two ids.
- **D2. `lookup-silent-fallback` exemptions.** Recommended: skip `return null` from a nullable-annotated method and a
  substitute assignment with no log. Alternative: report every shape `ideas.md` lists.
- **D3. Log-and-continue in a catch.** Recommended: only when the `try` contains a Lookup. Alternative: every catch-all
  that logs and continues.
- **D4. Exempt entry points**: `Main`, `BackgroundService.ExecuteAsync`, middleware, `IExceptionHandler`, Azure
  Function entry points. Recommended: all five.
- **D5. Logging recognised:** `ILogger`, `LoggerExtensions`, `[LoggerMessage]`. Recommended: these only for now.
- **D7. Double Findings with `no-catch-exception`.** Recommended: accept. Alternative: `catch-hides-failure` skips
  catches that `no-catch-exception` already reports, which would leave only `catch { }` and `SystemException`.
