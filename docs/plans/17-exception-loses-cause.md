# Plan 17: exceptions that lose their cause

Status: Done 2026-11-29 (agreed 2026-11-29) · Depends on: 16 (order only)

## Progress

- **Step 1, the Check** (2026-11-29): `ExceptionLosesCausePattern` as designed. Before the fix it reported exactly
  the two expected lines, `GitChanges.cs:78` and `CoverageRunner.cs:271`, without a replacement since neither catch named
  its variable; both now declare `ex` and pass it on. The replacement inserts the variable before the argument list's
  closing parenthesis, so `new ArgumentException("bad", nameof(value))` becomes `(..., nameof(value), ex)`. Catalog
  329, enabled 328. Self-scan 0.
- **Step 2, result:** `./run .` reports no Findings and exits 0. Tests: 2,141 unit (2,122 before the plan) and 9
  architecture. README: 333 checks, Symbol 104, an `exception-loses-cause` sample row. `ideas.md` marks the idea done.

## Goal

A new Check, **`exception-loses-cause`**, for a `catch` that throws a new exception without passing on the one it
caught (`ideas.md`, "Strongest candidates", suggested order 2):

```csharp
catch (SqlException ex) { throw new DataException(ex.Message); }   // stack trace and type gone
catch (Win32Exception) { throw new InvalidOperationException("git was not found on PATH."); }
```

The original type, message and stack trace are gone, and with them the only clue to what failed. Unlike the other
`ideas.md` candidates, this one loses information rather than adding noise. The fix is to pass the caught exception as
the inner exception: `throw new DataException("Reading orders failed", ex);`.

Acceptance:
- Red-first tests for every reported and skipped shape below; compiling bad and good fixtures.
- Counts +1 (Symbol class).
- The self-scan's two expected Findings (below) are fixed in the step that adds the row.

## Current state

- Related rows, none overlapping: `no-explicit-rethrow` (`throw ex;`), `catch-only-rethrow`, `log-or-rethrow`,
  `throw-created-exception` (created, never thrown), `exception-standard-constructors` (a user exception without the
  `(string, Exception)` constructor), `no-catch-exception` (catching `Exception` at all).
- `Queries/CatchFacts.cs` reads catch types by text; this Check needs symbols, for the thrown type's constructors.
- qlcheck's own code has two instances, both `catch (Win32Exception) { throw new InvalidOperationException("... was not
  found on PATH."); }`: `Scan/GitChanges.cs:78` and `Checks/Coverage/CoverageRunner.cs:271`.

## Design

### What is reported

A `throw` statement or `throw` expression whose operand is an object creation (`new X(...)` or target-typed `new(...)`)
of a type derived from `System.Exception`, where:
- the throw is inside a `catch` block, and the nearest enclosing function is the one that contains that `catch` (a
  throw inside a lambda or local function declared in the catch is not counted: it runs later, or elsewhere);
- no constructor argument has a type derived from `System.Exception` (so `ex`, `ex.InnerException`,
  `ex.GetBaseException()` and any wrapped exception all count as passing a cause);
- the thrown type can take a cause: it has an accessible constructor with a parameter of type `Exception`, **or** it
  is declared in source, where the fix is to add one (D2).

Each counted throw gives one Finding, on the object creation. The catch may have no variable
(`catch (Win32Exception)`) or no type (`catch { }`); the message then says to name the exception first.

Not reported: anything in a test file (D4), `throw;`, `throw ex;` (another row), `throw Wrap(ex);` and other non-creation operands (a factory may
pass the cause; it cannot be seen here), throws in `finally`, and a metadata exception type with no constructor that
accepts an `Exception`.

### Replacement

When the catch declares a variable `ex`, and the thrown type has an accessible constructor whose parameters are the
current arguments' parameters followed by one `Exception`, the Finding carries a replacement: the same creation with
`, ex` appended (`new InvalidOperationException("git was not found on PATH.", ex)`). Otherwise the message alone.

### Detail

When an argument reads a member of the caught variable (`ex.Message`, `ex.ToString()`), the Finding adds: "It copies
`ex.Message` but drops the exception's type and stack trace." This is the shape agents write most.

### Message

| Row | Message |
|---|---|
| `exception-loses-cause` | Pass the caught exception as the inner exception (`new XException(message, ex)`). This throw drops the original exception's type, message and stack trace. If the catch has no variable, name it first: `catch (IOException ex)`. |

## Implementation steps (one commit each, test-first)

1. **The Check.** Red, `tests/Qlcheck.Tests/Catalog/ExceptionLosesCausePatternTests.cs`:
   - reported: `throw new X(ex.Message)`, `throw new X("text")` in `catch (E ex)`, in `catch (E)` and in `catch`;
     a `throw` expression (`?? throw new X("...")`) in a catch; a target-typed `throw new("...")`; a source exception
     type without an inner-exception constructor;
   - not reported: `new X("text", ex)`, `new X("text", ex.InnerException)`, `new AggregateException(ex)`, `throw;`,
     `throw ex;`, `throw Wrap(ex);`, a throw in a lambda inside the catch, a throw outside any catch, a metadata
     exception type with no `Exception` parameter;
   - the replacement appears for `new InvalidOperationException("m")` in `catch (Win32Exception ex)` and not when the
     catch has no variable;
   - the detail appears when an argument reads `ex.Message`;
   - the same throw in a test file (`FooTests.cs`) is not reported.

   Green: `ExceptionLosesCausePattern`, the row in `SymbolEngine`, `checks.json`, the fixture (bad:
   `catch (FormatException ex) { throw new InvalidOperationException(ex.Message); }`; good: the same with `, ex`),
   counts +1. Fix `GitChanges.cs:78` and `CoverageRunner.cs:271` in the same commit (declare `ex`, pass it on).
2. **Self-scan and docs.** `./run .` records 0; README counts and a sample row; mark done; point `ideas.md` here.

## Files touched

- New: `Catalog/ExceptionLosesCausePattern.cs`, its tests.
- Changed: `SymbolEngine.cs`, `checks.json`, `fixtures.json`, `CatalogTests.cs`, `QlcheckAppTests.cs`, `README.md`,
  `ideas.md`, `docs/plans/README.md`, `Scan/GitChanges.cs`, `Checks/Coverage/CoverageRunner.cs`.

## ADR needed?

No.

## Risks

- **Deliberate hiding.** Some code drops the cause on purpose at a trust boundary. An inner exception is not sent to a
  client by default, so passing it on is still right in nearly every case; a deliberate drop takes a dated suppression.
- **Translation to argument exceptions** (`catch (FormatException) { throw new ArgumentException("...", nameof(x)); }`)
  is reported; appending `ex` to `("...", nameof(x))` matches `ArgumentException(string, string, Exception)`, so the
  replacement works there too.
- **Helper factories** (`throw Errors.NotFound(id)`) are not followed, so a factory that drops the cause is missed.

## Effort

About ½ day.

## Decisions (resolved)

- **D1. A catch with no variable or no type is reported** (user, 2026-11-29); the message says to name the exception
  first (`catch (Win32Exception ex)`). Both self-scan cases are this shape.
- **D2. A thrown type with no inner-exception constructor** is reported when it is declared in source (add the
  constructor) and skipped when it comes from metadata (nothing to fix) (user, 2026-11-29).
- **D3. Replacement only when it compiles** (user, 2026-11-29): `, ex` is appended when the catch names the variable
  and a constructor with the current arguments plus an `Exception` exists; otherwise message only.
- **D4. Default-on, test files skipped** (user, 2026-11-29). A test that wraps an exception is usually exercising the
  wrapping itself.
