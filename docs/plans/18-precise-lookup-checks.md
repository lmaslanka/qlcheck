# Plan 18: required and optional lookups, the precise Checks

Status: Done 2026-11-29 (agreed 2026-11-29) · Depends on: 16 (the shared `WrittenBetween` query)

## Progress

- **Step 1, glossary and `Lookups`** (2026-11-29): `CONTEXT.md` defines Lookup, Required lookup and Optional lookup.
  `Queries/Lookups` gives `Kind` (a `LookupKind`, the `Async` forms folded in, `ReducedFrom` used for extension
  calls), `IsOrDefault`, `Result` and `IsKey` (`[Key]` matched by full name,
  `System.ComponentModel.DataAnnotations.KeyAttribute`). EF Core test stubs live in
  `tests/Qlcheck.Tests/Catalog/EfCoreStubs.cs` for the later steps. Self-scan 0.
- **Step 2, `prefer-single` shape a:** `PreferSinglePattern` reports `First`/`FirstOrDefault` (and the `Async`
  forms) whose lambda compares a key of its parameter's type with `==`, alone or under a top-level `&&`, on the method
  name, with the `Single` form as replacement. The fixture is an in-memory `CarRepository.GetById`, so it needs no EF
  stubs. Catalog 330, enabled 329. Self-scan 0.
- **Step 3, `prefer-single` shape b:** the same pattern now also reports a `SingleOrDefault`, `FirstOrDefault` or
  `Find` result used as if present. Additions to the design: a call matching both shapes gives one Finding, with
  `Single` as replacement ("`Id` is a key and the result is used as if it is always there"); `ArgumentNullException
  .ThrowIfNull`, `Assert` and `NotNull` calls on the local count as null tests, and `??` on the call itself means it
  is handled. Self-scan 0.
- **Step 4, `vague-lookup-exception`:** `VagueLookupExceptionPattern` reads `lookup ?? throw new X(...)` and
  `if (x is null | x == null | null == x)` whose branch ends with `throw new X(...)`, and reports the creation when every
  argument has a constant value (`GetConstantValue`) or there are none and `Lookups.Result` finds an OrDefault lookup
  behind the tested value. Change from the design: the `if` branch may do other work before the throw (a log, say); the
  throw is still what callers see. Catalog 331, enabled 330. Self-scan 0.
- **Step 5, `options-validate-on-start`:** `OptionsValidateOnStartPattern` follows the fluent chain from an
  `AddOptions<T>()` resolved on `OptionsServiceCollectionExtensions`, taking each call whose receiver is an
  `OptionsBuilder<T>`, plus the calls on a local the builder is stored in. Change from the design: the Finding is on the
  whole chain expression, not the first validation call's name, because a replacement replaces the reported node; the
  replacement is the chain with `.ValidateOnStart()` appended when the chain is one statement. Stubs for the options
  types are in `tests/Qlcheck.Tests/Catalog/OptionsStubs.cs`, and the fixture carries them so it compiles. Catalog 332,
  enabled 331. Self-scan 0.
- **Step 6, result:** `./run .` reports no Findings and exits 0, as expected. Tests: 2,235 unit (2,141 before the
  plan) and 9 architecture. README: 336 checks, Symbol 107, a `prefer-single` sample row. `ideas.md` marks the four
  ideas as done or folded into `prefer-single`.

## Goal

`ideas.md` ("Required vs. optional lookups") records a team rule: code should say whether a missing object is **a
bug** (a required lookup: corrupted data, misconfiguration, a broken invariant) or **a valid state** (an optional lookup
the caller handles). Refined with the user on 2026-11-29 (D1, D7): when exactly one object must be found, the code says
so with **`Single`**, which fails at the lookup when there is none or more than one:

```csharp
// Inside CarRepository.GetById: a key matches at most one car, and this one must exist.
var car = _db.Cars.Single(c => c.Id == id);

// A car has exactly one steering wheel, even if the model makes it a collection.
var wheel = car.SteeringWheels.Single();
```

Which lookups are required is intent, so qlcheck cannot always decide it. It can report the cases where the code itself
shows the answer. This plan adds the three Checks that need no judgment (`ideas.md`, suggested order 3); plan 20 adds
the judgment calls.

1. **`prefer-single`**: a lookup that expects exactly one object but does not say so: `First`/`FirstOrDefault` on a
   key (`Id`), or an `...OrDefault` result the code uses as if it is always there (`!`, or a dereference with no null
   check). It replaces `ideas.md`'s `bare-first-or-single` and `null-forgiving-on-lookup`.
2. **`vague-lookup-exception`**: where code throws its own exception for a missing lookup result, the message is
   missing or constant, so it cannot name the key.
3. **`options-validate-on-start`**: options validated with `Validate`/`ValidateDataAnnotations` but not
   `ValidateOnStart`, so bad configuration fails the first request instead of the boot.

Acceptance:
- `CONTEXT.md` defines **Lookup**, **Required lookup** and **Optional lookup**, with `Single` as the required form.
- Red-first tests for each reported and skipped shape; compiling bad and good fixtures for all three rows (stubs for
  EF Core and `Microsoft.Extensions.Options` where the platform references lack them).
- Counts +3 (Symbol class).
- Self-scan: 0 expected (see Current state); any Finding is fixed in its step.

## Current state

- `null-dereference` (plan 02) reports a dereference of a possibly-null value where the compiler warns, in
  nullable-enabled code only, and tells the agent not to add `!`. `redundant-null-check` (plan 07) is the opposite
  case. Nothing knows about lookups or recommends `Single`.
- `simplify-linq` rewrites `Where(p).First()` to `First(p)`; with this plan a key predicate is then reported by
  `prefer-single`, which is the intended chain.
- qlcheck's own code calls `First()`/`Last()` six times, none with a key predicate, and none of its `...OrDefault`
  results is used with `!` (qlcheck is nullable-enabled, so a dereference without a null check would already be a
  `null-dereference` Finding). Expected self-scan: 0.
- `Microsoft.Extensions.Options` resolves in projects that reference it (plan 00: ASP.NET reference pack and the
  project's own references); where it does not resolve, the options row reports nothing.

## Design

### 1. Glossary and the lookup query (`Queries/Lookups.cs`)

`CONTEXT.md` gains:

- **Lookup**: a call that fetches one object by a criterion: `First`, `Single`, `Last` and their `...OrDefault`
  forms on `System.Linq.Enumerable` or `System.Linq.Queryable`, their `...Async` forms on
  `Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions`, and `Find`/`FindAsync` on `List<T>`, `Array`,
  `DbSet<T>` and `DbContext`. _Avoid_: query, fetch.
- **Required lookup**: a Lookup whose absence is a bug. When exactly one object must match, it is written with
  `Single` (or `SingleAsync`), which throws when there is none or more than one.
- **Optional lookup**: a Lookup whose absence is a valid state. It uses an `...OrDefault` form and the caller branches
  on null and does something it can act on.

`Lookups.Kind(model, invocation)` classifies a call by resolved method and containing type, never by name alone:
`First`, `Single`, `Last`, each with or without `OrDefault`, sync or async, or `Find`.
`Lookups.Result(model, expression)` follows an expression to an `OrDefault` lookup: the call itself, `await` of it,
parentheses, or a local initialised from one and not written before the use (the plan 16 `WrittenBetween`).

A **key** of an element type is a property named `Id` or `<TypeName>Id`, or marked `[Key]`. A foreign key such as
`CustomerId` on an `Order` is not one: many orders share a customer.

### 2. `prefer-single`

Two shapes, one row; each Finding is on the method name and its detail says which shape it is.

**a. A lookup on a key with `First`.** `First`, `FirstOrDefault`, `FirstAsync` or `FirstOrDefaultAsync` whose
predicate is a lambda comparing the element's key with `==` to a value (either side), alone or as one operand of a
top-level `&&` (`c => c.Id == id && c.TenantId == tenant`). A key matches at most one object, so `First` only hides a
duplicate. Replacement: the method name with `First` changed to `Single` (`FirstOrDefault` to `SingleOrDefault`), which
keeps whether the lookup is optional.

**b. An `...OrDefault` result used as if it is always there.** A `SingleOrDefault`, `FirstOrDefault` (sync or async) or
`List<T>.Find` result, element type a reference type, that is:
- the operand of `!`;
- the receiver of a member access or call (`car.SteeringWheels.SingleOrDefault().Turn()`; `?.` does not count);
- or the initialiser of a local that is dereferenced (`wheel.Turn()`) and is never null-tested anywhere in the body
  (`== null`, `!= null`, `is null`, `is not null`, `is { }`, `?.`, `??`).

The code treats the object as required, so the lookup should say so: `SingleOrDefault` becomes `Single` (replacement on
the method name). For `FirstOrDefault` the message says `Single` if exactly one object can match and `First` otherwise,
with no replacement. `Find(p)!` gets the same advice (`Single(p)`).

Not reported: `First(p)` on a non-key property (`people.First(p => p.IsAdmin)`), predicate-less `First()`, an
`...OrDefault` that is null-checked, `Last` and `LastOrDefault` (D5), value-type elements (D3), and anything in a test
file (D2).

### 3. `vague-lookup-exception`

When code throws its own exception for a missing result rather than using `Single`, the message must name the key.
Reported: the null case of an `OrDefault` lookup throws an exception whose constructor arguments are all constants
(literal, `const`, `nameof`, a constant interpolated string) or absent, in either form (D4):
- `lookup ?? throw new X(...)`;
- `var x = lookup; if (x is null) throw new X(...);` (also `== null`), with no write to `x` between.

An interpolated or formatted message, or any non-constant argument (`new NotFoundException(nameof(Order), id)`),
passes. Finding on the object creation.

### 4. `options-validate-on-start`

An `AddOptions<T>(...)` call (`OptionsServiceCollectionExtensions`) whose builder chain contains a validation call and
no `ValidateOnStart()`:
- validation: `OptionsBuilder<T>.Validate` (every overload), `ValidateDataAnnotations()`, and any other method on
  or extending `OptionsBuilder<T>` whose name starts with `Validate` (FluentValidation-style extensions), except
  `ValidateOnStart`;
- the chain is the fluent expression, plus every call on a local the builder is stored in, within the same body;
- `AddOptionsWithValidateOnStart<T>()` (.NET 8) counts as validated on start.

Finding on the first validation call's name. When the chain is one expression statement, a replacement appends
`.ValidateOnStart()` to it.

### Messages

| Row | Message |
|---|---|
| `prefer-single` | When exactly one object must match, use `Single`: it fails at the lookup when there is none or more than one. `First` silently picks one of several, and an `...OrDefault` result used as if it were always there fails later with a `NullReferenceException`. |
| `vague-lookup-exception` | Name the entity and the key in this exception's message, for example `$"Order {orderId} not found"`, so the failure can be traced to the data. If the object must exist, `Single` is enough. |
| `options-validate-on-start` | Add `.ValidateOnStart()` so invalid configuration fails at startup instead of on the first request that reads these options. |

Details for `prefer-single`: (a) "`Id` is a key, so at most one object matches: use `Single`." / (b) "The result is
used as if it is always there: use `Single()`." (for `FirstOrDefault`: "... use `Single()` if exactly one can match,
or `First()`.").

## Implementation steps (one commit each, test-first)

1. **Glossary and `Lookups`.** `CONTEXT.md` terms. Red, `tests/Qlcheck.Tests/Catalog/Queries/LookupsTests.cs`: every
   method in the Lookup definition is classified, on `List`, `IQueryable` and a stub `DbSet`; a user method named
   `First` or `Find` is not; `Result` follows `await`, parentheses and a single-assignment local, and not a reassigned
   one; the key test accepts `Id`, `CarId` on `Car` and `[Key]`, and rejects `CustomerId` on `Order`.
2. **`prefer-single`, shape a.** Red: `cars.First(c => c.Id == id)`, `FirstOrDefault(c => id == c.CarId)`,
   `FirstAsync` on a stub `DbSet`, and a key `&&` another condition are reported with the `Single`/`SingleOrDefault`
   replacement; `First(p => p.IsAdmin)`, `First(o => o.CustomerId == id)` on `Order`, `First()`, `Single(...)`, an
   `||` predicate, `Last(c => c.Id == id)` and the same call in a test file are not. Green: pattern, row, message, fixture (bad: `_db.Cars.First(c => c.Id == id)` in a
   `GetById`; good: `Single`), counts +1.
3. **`prefer-single`, shape b.** Red: `car.SteeringWheels.SingleOrDefault().Turn()`, `SingleOrDefault()!`,
   `FirstOrDefault(p)!` (no replacement), `(await q.SingleOrDefaultAsync())!`, `list.Find(p)!`, and a local
   dereferenced with no null test are reported; `?.Turn()`, a local tested with `is null` anywhere, a local only passed
   on, and an `int` element are not. Green: the second shape in the same pattern.
4. **`vague-lookup-exception`.** Red: `?? throw new KeyNotFoundException()`, `?? throw new X("Order not found")`,
   `?? throw new X(Messages.NotFound)` (a `const`) and the `if (x is null) throw` form are reported; interpolated,
   `string.Format`, and `new NotFoundException(nameof(Order), id)` are not; a throw after an unrelated null check is
   not; nothing is reported in a test file. Green: pattern, row, fixture, counts +1.
5. **`options-validate-on-start`.** Red, with stub `Microsoft.Extensions.Options` types: `Validate(...)`,
   `ValidateDataAnnotations()` and a custom `ValidateFluently()` without `ValidateOnStart` are reported, also through a
   local; with `ValidateOnStart()` anywhere in the chain, `AddOptionsWithValidateOnStart<T>()`, and `AddOptions<T>()`
   with no validation, and a test file, are not; the replacement appends `.ValidateOnStart()`. Green: pattern, row, fixture, counts +1.
6. **Self-scan and docs.** `./run .`; README counts (Symbol +3) and a sample row; `ideas.md` points here and records
   that `bare-first-or-single` and `null-forgiving-on-lookup` became `prefer-single`; plan done.

## Files touched

- New: `Catalog/Queries/Lookups.cs`, `Catalog/PreferSinglePattern.cs`, `Catalog/VagueLookupExceptionPattern.cs`,
  `Catalog/OptionsValidateOnStartPattern.cs`, their tests.
- Changed: `CONTEXT.md`, `SymbolEngine.cs`, `checks.json`, `fixtures.json`, `CatalogTests.cs`, `QlcheckAppTests.cs`,
  `README.md`, `ideas.md`, `docs/plans/README.md`.

## ADR needed?

No. New rows and one query. The rule they enforce is recorded in `CONTEXT.md`, not in an ADR, because it is
vocabulary, not an architecture choice.

## Risks

- **Key names are a heuristic.** A unique property not named `Id` (`Email`, `Vin`) is missed; an `Id` that is not
  unique in a hand-built list is reported, and the agent may switch to a `Single` that then throws. The detail names
  the key so the user can judge.
- **"Used as if always there"** is read from the body only. A local dereferenced after a null check in a helper, or
  guarded by a `Debug.Assert`, is reported. Rare; suppressible.
- **`Single` on `IQueryable`** asks the database for two rows instead of one (`TOP 2`). Negligible next to the bug it
  exposes.
- **Plain `Single` names no key** ("Sequence contains no elements"). Accepted by the user (D7); the stack trace shows the
  lookup.
- **Options builder flow** across methods is not followed; a chain finished in another method is reported.

## Effort

About 2 days: glossary and query ½ day, `prefer-single` ¾ day, the other two ½ day together, docs an hour.

## Decisions (resolved)

- **D1. `prefer-single` replaces `bare-first-or-single` and `null-forgiving-on-lookup`** (user, 2026-11-29). It reports
  a `First` lookup on a key (GetById should use `Single`) and an `...OrDefault` result used as if it is always there (the
  one steering wheel should be `Single()`). A `First(p)` on any other property is not reported.
- **D2. Test files are skipped by all three rows** (user, 2026-11-29), as with `exception-loses-cause`; each row
  returns early on `ctx.IsTestFile`.
- **D3. Value-type elements are skipped by shape (b)** (user, 2026-11-29): a missing `int` is `0`, not null, so "used
  as if present" cannot be seen. Shape (a), `First` on a key, applies to any element type.
- **D4. `vague-lookup-exception` counts both `?? throw` and the `if (x is null) throw` guard** (user, 2026-11-29).
- **D5. `Last` and `LastOrDefault` are not reported by `prefer-single`** (user, 2026-11-29): `Last` usually means
  "the latest", not a lookup by key.
- **D6. All three rows are on by default** (user, 2026-11-29).
- **D7. A required lookup is written with plain `Single()`** (user, 2026-11-29), not
  `...OrDefault(...) ?? throw new X($"...")`. `vague-lookup-exception` applies only where code throws its own exception.
