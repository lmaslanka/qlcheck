# Plan 26: logging: a logger named for the wrong class, `Trace.WriteLineIf`

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 25 (previous plan in the revival chain); 15 (`no-trace-write` as plan 15 built it)

## Progress

- **Step 1, `no-trace-write` widened:** `SymbolPatterns.TraceWriteMethods` gains `WriteIf` and `WriteLineIf`; the
  pinned `WriteLineIf` case moved from ignored to reported, and `Debug.WriteIf`/`WriteLineIf`, `Trace.Flush` and
  `Trace.TraceInformation` are pinned as ignored. Message reworded; fixture and counts unchanged. Self-scan 0.
- **Step 2, `logger-generic-matches-type`, injection:** `LoggerCategoryPattern` (Symbol) reads `ILogger<T>`
  parameters of instance and primary constructors (records' positional parameters included), with the Finding on the
  type argument of the first generic name in the parameter's type (so `ILogger<X>?` works; an alias gives none).
  Replacement and detail via `ReportCustom`. `LoggingStubs` gains `ILoggerFactory` and `LoggerFactoryExtensions`; the
  fixtures carry their own one-interface stub. Self-scan 0.
- **Step 3, `logger-generic-matches-type`, creation:** the pattern's second pass reads `CreateLogger<T>()` /
  `CreateLogger(typeof(T))` on `LoggerFactoryExtensions` (through `ReducedFrom`) and a static one-`Type`-parameter
  `GetLogger(typeof(T))`, when the call is a field or property initializer, or the right side of `=`/`??=` whose
  target is a field or property of the innermost type declaration. `LoggingStubs` gains log4net's
  `LogManager.GetLogger(Type)` and NLog's `GetLogger(string, Type)`. Self-scan 0.
- **Step 4, self-scan and docs:** self-scan 0. README 393 checks (Symbol 156); the three headings in
  `01-placeholders/logging.md` marked (one revived, two merged); plan 15's D5 points here; plans index row. Plan done.

## Goal

Revive the three Revive rows of `01-placeholders/logging.md` (revival review #138, #139, #142). They make one new Check
and widen one live Check:

1. **`logger-generic-matches-type`**, with `logger-matches-type` folded in: a logger whose category is another class
   than the one that uses it. Log entries are then filed, filtered and given levels under the wrong class, and nobody
   notices until they look for them. It is nearly always a copy-paste slip from a sibling class.
2. **`no-trace-write`** widened with `Trace.WriteIf` and `Trace.WriteLineIf` (from `no-trace-write-line-if`). They have
   the same problem as `Trace.WriteLine`, plus a hand-written condition that a log level does better.

```csharp
class OrderService(ILogger<UserService> log) { }                          // reported: ILogger<OrderService>
class InvoiceService
{
    readonly ILogger _log;
    public InvoiceService(ILoggerFactory f) => _log = f.CreateLogger<OrderService>();  // reported
    static readonly ILog Legacy = LogManager.GetLogger(typeof(OrderService));          // reported (log4net)
}
Trace.WriteLineIf(appSwitch.TraceInfo, "started");                         // reported by no-trace-write
```

Acceptance:
- Red-first tests for each reported and skipped shape below; compiling bad and good fixtures, with stubs for
  `Microsoft.Extensions.Logging` and log4net (plan 01 D3, guards G1 and G3).
- Counts +1 (Symbol class). `no-trace-write` keeps its id and count; `logger-matches-type` and
  `no-trace-write-line-if` do not come back as ids.
- Self-scan recorded, expected 0: qlcheck has no logger and calls `Trace` only inside test source strings.

## Current state

- **Out of scope:** `logger-name` (#140, Drop: `_logger` is the template convention) and `logger-private-static`
  (#141, Drop: rare in DI code, and the live `field-private` covers non-private fields).
- **`logger-generic-matches-type` is not live**: the id is in neither `checks.json` nor any engine, so the merged Check
  is a revival too. `logger-matches-type` and `no-trace-write-line-if` are also absent. No live row looks at logger
  categories.
- **`no-trace-write` today** (plan 15, step 1): `SymbolPatterns.TraceWrite` (`SymbolPatterns.cs:578-589`, row at
  `SymbolEngine.cs:72`) reports `Write` and `WriteLine` resolved on `System.Diagnostics.Trace`, any overload, also
  through `using static`. `WriteIf` and `WriteLineIf` are left out on purpose (`SymbolPatterns.cs:574`, plan 15 D5,
  "they belong to `no-trace-write-line-if`"), and `SymbolPatternsTests.cs:642` pins that. Message at
  `checks.json:831-832`; fixture at `fixtures.json:1022` (`Trace.WriteLine` bad, `Trace.Flush` good).
- **Finding ids do not move:** an id is `check:file:line:column` (`Finding.cs:26`), so widening `no-trace-write` adds
  Findings without changing existing ones, and rewording its message changes no id.
- **`LogCalls` (plan 20, step 1) is not reusable here.** `LogCalls.Is` (`Queries/LogCalls.cs:39`) answers "does this
  call write a log entry"; this plan needs logger types and logger factories. What carries over is its approach:
  types by qualified name through `Symbols.QualifiedName` / `Symbols.Is` (`Queries/Symbols.cs:65,78`), not
  `LogPatterns.IsLoggerCall`'s simple-name `Symbols.Implements(..., "ILogger")` (`LogPatterns.cs:30`), which also
  matches Serilog's and NLog's `ILogger`.
- **Stubs:** `tests/Qlcheck.Tests/Catalog/LoggingStubs.cs` has `ILogger`, `ILogger<out TCategoryName>` (line 32),
  `LoggerExtensions`, Serilog and NLog (`LogManager.GetCurrentClassLogger` only), but no `ILoggerFactory`,
  `LoggerFactoryExtensions` or log4net. In a real project the types come from the package's compile assets
  (`ProjectReferences`) or the ASP.NET Core shared framework (`SharedFrameworks.cs`), so the theme file's note that
  the logging abstractions are missing applies only to fixtures and tests.
- **The libraries' shapes:** `LoggerFactoryExtensions.CreateLogger<T>(this ILoggerFactory)` and
  `CreateLogger(this ILoggerFactory, Type)`; `ILoggerFactory.CreateLogger(string)`. log4net and Common.Logging have a
  static `LogManager.GetLogger(Type)`; NLog has `GetLogger(string)` and `GetLogger(string name, Type loggerType)`,
  where the `Type` is the logger class to create, not the category (D2).
- Helpers: `GeneratedFiles.IsGenerated` (`GeneratedFiles.cs:14`), `ctx.IsTestFile` (`WalkContext.cs:43`),
  `ctx.ReportCustom` with a replacement (`WalkContext.cs:88`).

## Design

### 1. `no-trace-write` widened (Symbol, count unchanged)

`TraceWriteMethods` becomes `Write`, `WriteLine`, `WriteIf`, `WriteLineIf`, any overload, on
`System.Diagnostics.Trace`, whatever the condition is (review: the `TraceSwitch`-level condition in the write-up is
not required). `Debug.WriteIf`/`Debug.WriteLineIf` stay unreported (compiled out of release builds, plan 15). Finding
on the invocation as today; message reworded. The comment at `SymbolPatterns.cs:574` and plan 15's D5 point here.

### 2. `logger-generic-matches-type` (Symbol)

The **containing type** is the innermost class, struct or record that declares the constructor or holds the member
(D3). Its category type `T` must be that type, compared by `OriginalDefinition` (so `ILogger<Repository<T>>` in
`Repository<T>` matches). Two kinds of candidate:

- **Injection:** a parameter of an instance constructor or a primary constructor whose type is
  `Microsoft.Extensions.Logging.ILogger<T>` (qualified name ``Microsoft.Extensions.Logging.ILogger`1``).
- **Creation** (from `logger-matches-type`): `CreateLogger<T>()` or `CreateLogger(typeof(T))` resolved on
  `Microsoft.Extensions.Logging.LoggerFactoryExtensions`, or a static `GetLogger` with one `System.Type` parameter
  called with `typeof(T)` (D2), whose value is stored in a field or property of the containing type: the member's
  initializer, or an `=`/`??=` assignment to it (D1).

Reported when `T` is not the containing type, including a base class or an interface of it (review: "where `T` isn't
the containing type"). `ILogger<T>` is covariant, so a subclass can pass its own `ILogger<Derived>` to a base
constructor that takes `ILogger<Base>`, and the fix compiles at the constructor.

Skipped:
- `T` is a type parameter (`ILogger<TInner>` in a decorator, `ILogger<TSelf>` in a generic base) or an error type;
- any string category: `CreateLogger("Orders")` (review), and `CreateLogger(nameof(X))` or
  `CreateLogger(typeof(X).FullName!)` through the same overload (D6);
- a creation whose value goes elsewhere: an argument (`new OrderService(f.CreateLogger<OrderService>())` in a
  composition root), a local, a return (D1);
- test files (D5) and generated code.

**Finding** on the type syntax that names `T`: the type argument of `ILogger<T>` or `CreateLogger<T>`, or the operand
of `typeof(T)`. **Replacement:** the containing type's name with its type parameters as declared (`OrderService`,
`Repository<T>`) (D4). The detail names both types.

### Messages

| Row | Message |
|---|---|
| `logger-generic-matches-type` | Name a logger after the class that uses it. This logger's category is another type, so its entries are filed, filtered and given levels under the wrong class; usually a copy-paste slip. Use the containing type: `ILogger<OrderService>` in `OrderService`, or `CreateLogger<OrderService>()`. (Detail: "Category `UserService`, used in `OrderService`.") |
| `no-trace-write` | Do not write diagnostics with `Trace.Write`, `WriteLine`, `WriteIf` or `WriteLineIf`: the output has no level, no structure and goes only to configured listeners, and a `...If` condition does by hand what a log level does. Log through `ILogger` or a `TraceSource` instead. |

## Decisions

Resolved:

- **`logger-generic-matches-type` is revived:** an `ILogger<T>` constructor or primary-constructor parameter where `T`
  isn't the containing type (a copy-paste bug); fixtures stub `ILogger<T>` (user, revival review 2026-12-05). The
  write-up's open question (allow a base class as `T`?) is answered no by that wording, as the write-up recommended.
- **`logger-matches-type` is merged into `logger-generic-matches-type`:** `CreateLogger<T>()`,
  `CreateLogger(typeof(T))`, `GetLogger(typeof(T))`; `CreateLogger("literal")` is not reported (user, revival review
  2026-12-05).
- **`no-trace-write-line-if` is merged into the live `no-trace-write`,** which adds `WriteIf`/`WriteLineIf` (user,
  revival review 2026-12-05). This replaces plan 15's D5.
- **`logger-name` and `logger-private-static` are dropped** (user, revival review 2026-12-05).
- **No alias for the merged ids** (plan 01, D2: no retired-id list): a `.qlcheck_disable` line or `--check` naming
  `logger-matches-type` or `no-trace-write-line-if` keeps failing with `Unknown check:`.
- **Fixtures compile and `good` is not an empty template** (plan 01, D3: guards G1 and G3).

Agreed with the recommendation (user, 2026-12-08):

- **D1. Where a created logger must go to be judged.** Recommended: only into a field or property of the containing
  type (initializer, `=` or `??=`): that is the class taking a logger for itself. A logger created for another class
  is normal in composition roots, factories and tests. Alternative: every `CreateLogger<T>()`/`GetLogger(typeof(T))`
  whose `T` is not the containing type, as the write-up's matcher reads; or also a local used in the same member.
- **D2. Which `GetLogger` counts.** Recommended: any static method named `GetLogger` with exactly one parameter of
  type `System.Type` (log4net, Common.Logging and look-alikes), called with `typeof(T)`. NLog's
  `GetLogger(string, Type)` is excluded because its `Type` is the logger class. Alternative: `log4net.LogManager` and
  `Common.Logging.LogManager` by qualified name only.
- **D3. Nested types.** Recommended: the innermost type; `ILogger<Outer>` in `Outer.Inner` is reported.
  Alternative: accept any enclosing type, for code that logs a nested helper under its outer class on purpose.
- **D4. Replacement.** Recommended: replace the type argument (or `typeof` operand) with the containing type. Code
  that builds the class by hand with a specific logger (`new OrderService(NullLogger<UserService>.Instance)` in a
  test) then fails to compile until it is changed the same way, which the compiler points out. Alternative: message
  only.
- **D5. Test files.** Recommended: skipped. Tests create loggers for the class under test
  (`_sutLog = factory.CreateLogger<OrderService>()` in `OrderServiceTests`), which D1 alone would report.
  Alternative: included, like most recent rows.
- **D6. Other ways to name a category.** Recommended: not reported: `CreateLogger(nameof(X))`,
  `CreateLogger(typeof(X).FullName!)`, Serilog's `ForContext<T>()` / `ForContext(typeof(T))` and Common.Logging's
  `GetLogger<T>()`. The review listed three forms and excluded string categories; `ForContext` also adds context for
  another source on purpose. Alternative: add `nameof`/`typeof(...).FullName` and `ForContext<T>()`, which are the
  same slip when stored in a field.

## Implementation steps (one commit each, test-first)

1. **`no-trace-write` takes `WriteIf` and `WriteLineIf`.** Red: `Trace.WriteIf(flag, "x")`,
   `Trace.WriteLineIf(sw.TraceInfo, "x")` and `using static System.Diagnostics.Trace; WriteLineIf(true, "x")` are
   reported (the `WriteLineIf` case at `SymbolPatternsTests.cs:642` moves from ignored to reported); `Debug.WriteIf`,
   `Debug.WriteLineIf`, `Trace.Flush`, `Trace.TraceInformation` and a user `Trace` type are not. Green: the method set,
   the comment at `SymbolPatterns.cs:574`, the reworded message; fixture unchanged; counts unchanged.
2. **`logger-generic-matches-type`, injection.** Red: `OrderService(ILogger<UserService> log)` as a primary
   constructor and as a constructor, in a class, a struct and a record; `ILogger<Base>` in a derived class;
   `ILogger<IOrderService>` in `OrderService`; `ILogger<Outer>` in `Outer.Inner`; the Finding is on the type argument
   with the containing type as replacement (`Repository<T>` for a generic one). Not reported: `ILogger<OrderService>`
   in `OrderService`, `ILogger<Repository<T>>` in `Repository<T>`, `ILogger<TInner>`, a non-generic `ILogger`, an
   `ILogger<X>` method parameter, a test file. Green: `LoggingStubs` gains `ILoggerFactory` and
   `LoggerFactoryExtensions`; pattern, row (Symbol class), message, bad and good fixtures with the stubs, counts +1.
3. **`logger-generic-matches-type`, creation** (folds in `logger-matches-type`). Red: a field initializer
   `f.CreateLogger<UserService>()`, a constructor assignment `_log = f.CreateLogger(typeof(UserService))`, a property
   set with `??=`, and `static readonly ILog Log = LogManager.GetLogger(typeof(UserService))`, each with the Finding on
   the type and the replacement. Not reported: the matching type; `CreateLogger("Orders")`, `CreateLogger(nameof(X))`;
   `new OrderService(f.CreateLogger<OrderService>())` in `Startup`; a local; NLog's `GetLogger("x", typeof(MyLogger))`;
   a test file. Green: a log4net `LogManager.GetLogger(Type)` stub, the creation branch of the pattern; counts
   unchanged.
4. **Self-scan and docs.** `./run .` and record the count (expected 0); README counts +1 (Symbol +1); in
   `01-placeholders/logging.md`, `logger-generic-matches-type` gets "- revived by plan 26", `logger-matches-type`
   "- merged into `logger-generic-matches-type` by plan 26" and `no-trace-write-line-if` "- merged into
   `no-trace-write` by plan 26"; plan 15's D5 points here; plans index row; plan done.
