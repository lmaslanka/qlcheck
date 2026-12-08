# Plan 22: attribute-shape Checks, revived

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 34 (previous in the chain; plans 33 and 34 fix live bugs first; no code dependency)

## Progress

- **Step 1, `thread-static-on-static`:** `ThreadStaticPatterns.OnInstance` (Syntax) reports the `ThreadStatic`
  attribute on a field with neither `static` nor `const`; generated files skipped. New `Shapes.AttributeNamed` (the
  declaration's attribute by `Names.Attribute`), which `HasAttribute` now uses. Self-scan 0.
- **Step 2, `no-thread-static-initializer`:** `ThreadStaticPatterns.Initializer` (Syntax) reports each `= value` of
  a static `[ThreadStatic]` field (a second declarator's too); an instance field is row 1's. D14:
  `StaticWithoutInitializer` skips `[ThreadStatic]` fields (`ThreadStaticPatterns.IsThreadStatic`), pinned in
  `StylePatternsTests`. Self-scan 0.
- **Step 3, `obsolete-needs-reason`:** `ReasonAttributePatterns.Obsolete` (Syntax) reports `[Obsolete]` whose first
  argument without `Name =` is missing, a blank literal or `string.Empty` (`message:` counts as the message; a
  constant is a reason, D8). Self-scan 0.
- **Step 4, `coverage-exclusion-reason`:** `ReasonAttributePatterns.CoverageExclusion` (Syntax) reports
  `[ExcludeFromCodeCoverage]` with no `Justification =`, or a blank one (shared `IsBlank`, D8). Self-scan 0.
- **Step 5, `attribute-usage`:** `AttributeUsagePattern` (Symbol) walks a non-abstract class's base chain and reports
  it on reaching `System.Attribute` (exact name; `Symbols.Is` also matches derived types) with no
  `[AttributeUsage]` on the way, source or metadata (D1, tested with `System.ComponentModel.DescriptionAttribute`).
  Self-scan 0.
- **Step 6, `caller-info-last`:** `Queries/CallerInfo.cs` (`Of`/`Has`, the four attributes by symbol).
  `CallerInfoLastPattern` (Symbol) walks parameter lists of methods, constructors, operators, local functions,
  delegates and indexers and reports the first caller-info parameter before a plain one (`params` too, D3); overrides
  and interface implementations skipped, the base reported. Self-scan 0 after making the constants `internal`.
- **Step 7, `no-expected-exception`:** `ExpectedExceptionPattern` (Symbol) reports an attribute whose type is or
  derives from MSTest's `ExpectedExceptionBaseAttribute` (MSTest's own attribute included) or is NUnit 2's
  `ExpectedExceptionAttribute`, in any file (D11). Tests alias MSTest as `MSTest`: an alias `MS` clashes with an `MS`
  namespace in the platform references (CS0576). Self-scan 0.
- **Step 8, `js-invokable-public`:** `JsInvokablePattern` (Symbol) reports a `[JSInvokable]` method that is an
  explicit interface implementation, not public, generic, or static in a type that is not public all the way out
  (D6), with the reason as detail ("`M` is static and `Holder` is not public."). Self-scan 0.
- **Step 9, `blazor-query-param-type`:** `BlazorQueryParamPattern` (Symbol) reports the type of a
  `[SupplyParameterFromQuery]` property that, after an array's element type and `Nullable<T>`, is not `string`,
  `bool`, `DateTime`, `decimal`, `double`, `float`, `int`, `long`, `Guid`, `DateOnly` or `TimeOnly` (D7;
  `DateTimeOffset` and `TimeSpan` reported). Self-scan 0.
- **Step 10, `single-key-attribute`:** `Queries/EntityKeys.cs` (`HasKey`, `IsKeyType`, `PrimaryKey` up the base
  chain, `InheritedKeyCount` over source bases); `Lookups.IsKey` uses it. `SingleKeyPattern` (Symbol) reports each
  `[Key]` after the first, counting source-base keys, unless the class or a base has `[PrimaryKey]` (D10).
  `EfCoreStubs` gains `PrimaryKeyAttribute`. Self-scan 0.
- **Step 11, `no-explicit-caller-info`:** `ExplicitCallerInfoPattern` (Symbol) reports an `IArgumentOperation` with
  `ArgumentKind.Explicit` bound to a `[CallerMemberName]`, `[CallerFilePath]` or `[CallerLineNumber]` parameter
  (constructor initializers too). Skipped: a parameter reference with the same caller-info attribute (forwarding;
  one with another attribute or none is reported), `nameof` to `[CallerMemberName]`, `[CallerArgumentExpression]`
  (D4), test files (D5). Self-scan 0.
- **Step 12, `no-datetime-primary-key`:** `DateTimeKeyPattern` (Symbol) reports the type of a date or time property
  (D9) that is the single key: a `[PrimaryKey]` naming only it (which also replaces `[Key]` and the convention);
  else the only `[Key]`, inherited ones counted; else `Id`/`<Class>Id` on a `DbSet` entity (`EntityTypes.IsEntity`).
  `EntityKeys.Names` reads the `[PrimaryKey]` list. Self-scan 0.
- **Step 13, `no-inline-suppression`:** `CompilationEngine.CompilerIds` (row id → compiler ids) is the one list; the
  nullable rows read their ids from it and `UnusedUsingPattern.UnusedUsingDiagnostic` is in it, and a test pins its
  keys to the compiler-backed rows. `InlineSuppressionPattern` (Syntax) reports `[SuppressMessage]` and
  `[UnconditionalSuppressMessage]` (D13), and a `#pragma warning disable` that is bare, lists such an id (`CS8602` or
  `8602`), or says `nullable`, naming the hidden rows in the detail. Addition to the design: `disable nullable` turns
  off every nullable warning (CS8600-CS8799), so it counts under the agreed "disables a diagnostic qlcheck reports".
  Self-scan 0.
- **Step 14, self-scan and docs:** `./run .` gives 0 Findings (no step needed a suppression). README 358 Checks
  (Syntax 166, Symbol 125). `01-placeholders/attributes.md`: the 13 headings say "revived by plan 22". ADR 0008 says
  `no-inline-suppression` exists and what it reports. Plans index row.

## Goal

Revive the 13 Checks the revival review kept from `01-placeholders/attributes.md` (plan 01, D9: attributes first,
because they are mostly S-sized). Each reports an attribute that fails at runtime (`blazor-query-param-type`,
`js-invokable-public`, `single-key-attribute`), silently does nothing or the wrong thing (the two thread-static
rows, the two caller-info rows, `no-expected-exception`, `no-datetime-primary-key`), or hides a decision from the
reader (`attribute-usage`, `obsolete-needs-reason`, `coverage-exclusion-reason`, `no-inline-suppression`).

```csharp
[ThreadStatic] static int depth = 1;           // no-thread-static-initializer: other threads start at 0
[ThreadStatic] int counter;                    // thread-static-on-static: ignored on an instance field
[ExcludeFromCodeCoverage] class Importer { }   // coverage-exclusion-reason: no Justification
#pragma warning disable CS8602                 // no-inline-suppression: hides qlcheck's null-dereference
```

Acceptance:
- Red-first tests for each reported and each skipped shape below; compiling bad and good fixtures for all 13 rows
  (stubs for Blazor, JSInterop, EF Core and MSTest/NUnit types, as existing fixtures stub ASP.NET Core).
- Counts +13: Syntax +5, Symbol +8 (with D3 as recommended; Syntax +6, Symbol +7 otherwise).
- Self-scan recorded, expected 0 (qlcheck has no `[Obsolete]`, `[ThreadStatic]`, caller-info parameter,
  `#pragma` or `[SuppressMessage]` outside test strings; its one attribute class, `AspNetPackFactAttribute`,
  inherits `[AttributeUsage]` from xunit's `FactAttribute`, D1).

## Current state

Verified against the code on 2026-12-08.

- **Ids.** All 13 ids are free: none is in `checks.json`, an engine, `fixtures.json` or the tests. Plan 01 removed
  their placeholder rows; the theme file's "Removed row" line numbers are historical.
- **Engines.** Syntax rows live in `SyntaxEngine.cs:9-171`, Symbol rows in `SymbolEngine.cs:9-124`. A
  Syntax-class row may read `ctx.Model` (`seal-attribute`), but the README calls the class "pure syntax tree
  shape", so rows here that bind symbols are Symbol class. Counts: `CatalogTests.cs:12,14`, `QlcheckAppTests.cs:204`.
- **Name matching.** `Names.Attribute` (`Queries/Names.cs:64`) gives an attribute's simple name without the
  `Attribute` suffix (`[System.Obsolete]`, `[ObsoleteAttribute]` give `Obsolete`); `Shapes.HasAttribute`
  (`Queries/Shapes.cs:185`) tests a declaration by that name. `Row.Attribute` (`Row.cs:73`) is unused; a row built
  with it would join G2's name-only allowlist (`CatalogTests.cs:56`). The theme file's `Row.Attribute` matcher for
  `no-expected-exception` is superseded (by symbol), so every row here is `Row.Handle`.
- **Symbol matching.** `Symbols.QualifiedName` and `Symbols.Is` (`Queries/Symbols.cs:148,161`) match by metadata
  name; `Symbols.ImplementsInterface` (`:198`) and `Symbols.IsVisibleOutsideAssembly` (`:176`) cover interface
  implementations and visibility.
- **Generated and test code.** `GeneratedFiles.IsGenerated(path, text)` (`GeneratedFiles.cs:14`) is the shared
  test, used by plan 21's row (`NullForgivingNeedsNullablePattern.cs:18`). `ctx.IsTestFile` comes from
  `TestPaths.IsTest` (any path containing `Test`). `Row.Test` (`Row.cs:122`) limits a row to test files.
- **Trivia.** `ctx.Nodes(kind)` indexes `DescendantNodes()` without trivia (`WalkContext.cs:56`), so `#pragma`
  directives are not in it; `TriviaMatch.Report` (`Match/TriviaMatch.cs:11`) shows the walk over
  `DescendantTokens(descendIntoTrivia: true)` that a directive row needs.

Per Check:

- **`attribute-usage`.** `seal-attribute` (`StylePatterns.cs:147`, `AttributeTypeName` at `:11`) already finds
  classes deriving from `System.Attribute`; its `IsAttribute` walk is reusable. `System.Attribute` itself carries
  `[AttributeUsage(All)]` (checked with Roslyn 5.9), so "inherited usage counts" must stop below it, or nothing is
  ever reported. A metadata base such as xunit's `FactAttribute` or MVC's `ActionFilterAttribute` declares its own
  usage, which the compiler applies to subclasses (D1). Overlap: an unsealed `class TagAttribute : Attribute { }`
  gets both `seal-attribute` and `attribute-usage` (D2).
- **`blazor-query-param-type`.** No Blazor code exists. The theme file's allowed set is wrong: ASP.NET Core's
  `UrlValueConstraint.TryGetByTargetType` (`src/Components/Shared/src/UrlValueConstraint.cs`, main) accepts
  `string`, `bool`, `DateTime`, `DateOnly`, `TimeOnly`, `decimal`, `double`, `float`, `Guid`, `int`, `long` and the
  nullable forms of the value types. **`DateTimeOffset` is not supported.** `QueryParameterValueSupplier` takes an
  array's element type, and an unsupported type throws `InvalidOperationException` ("Querystring values cannot be
  parsed as type ..."). A walk row cannot see the project's target framework: `ProjectSettings.TargetFrameworks`
  reaches only `CompilationContext` (`CatalogRun.cs:36`), and every compilation binds against qlcheck's own
  net10 references, so the Blazor assembly version says nothing (D7).
- **`caller-info-last`, `no-explicit-caller-info`.** Nothing reads caller-info attributes today;
  `unused-parameter` only skips parameters with any attribute (`UnusedParameterPattern.cs:57`). Roslyn gives each
  `IArgumentOperation` an `ArgumentKind`: `DefaultValue` where the compiler filled a caller-info parameter,
  `Explicit` where the code wrote one (checked: `Log("a")` vs `Log("a", "x")`, `Log("a", nameof(M))` and a
  forwarded `Log("a", c)`). The compiler gives no warning for either shape.
- **`coverage-exclusion-reason`.** `CoverageRunner` passes `--exclude-by-attribute ExcludeFromCodeCoverage`
  (`Checks/Coverage/CoverageRunner.cs:45,134`), so an excluded member silently leaves the opt-in `coverage` Check
  (`CatalogCheck.cs:8`). `Justification` exists on the attribute since .NET 5; netstandard2.0 and net4x do not
  have it (D7).
- **`js-invokable-public`.** Blazor's `DotNetDispatcher` (`src/Components/JSInterop/src/Infrastructure/`) finds
  instance methods with `GetMethods(Instance | Public)` and static ones with `GetExportedTypes()` then
  `GetMethods(Public | Static)`, and skips methods with `ContainsGenericParameters`. So a non-public method, a static
  method in a non-public type, a generic method and an explicit interface implementation are all unreachable (D6).
  The theme file exempted explicit interface implementations; they fail the same way.
- **`no-datetime-primary-key`, `single-key-attribute`.** `Lookups.IsKey` (`Queries/Lookups.cs:89-92`) already
  matches `[Key]` by symbol (`KeyAttribute` constant at `:16`, private) plus the `Id`/`<Type>Id` names.
  `EntityTypes.IsEntity` (`Queries/EntityTypes.cs:19`, plan 15) answers "a `DbSet<T>` for this type exists in the
  compilation", which is the review's condition for the naming convention. EF Core's `KeyAttributeConvention`
  throws `CompositePKWithDataAnnotation` only when the key came from data annotations: a `[PrimaryKey]` on the class
  or a `HasKey` in `OnModelCreating` replaces it (D10). Stubs: `EfCoreStubs.cs` has `DbContext`/`DbSet<T>` but no
  `KeyAttribute` (that one is in the platform references, `System.ComponentModel.Annotations`) and no
  `PrimaryKeyAttribute`.
- **`no-expected-exception`.** No test-framework references in fixtures; MSTest/NUnit types are stubbed.
  `TestMethods` (`Queries/TestMethods.cs`) knows the test attributes. Overlap: `test-has-assertion` reports
  `[Fact]`/`[Test]` methods only (`TestAssertionPattern.cs:23`), so an NUnit 2 `[Test, ExpectedException]` method
  with no asserts gets both Findings, with the same fix; an MSTest `[TestMethod]` gets only this one.
- **`no-inline-suppression`.** qlcheck honours neither `[SuppressMessage]` nor `.editorconfig`/`<NoWarn>` (no
  reader for them in `src/`), so a `[SuppressMessage]` never hides a qlcheck Finding: it silences the project's own
  analyzers (CA, IDE, third-party rules). A `#pragma warning disable` does hide qlcheck Findings: the compilation
  drops pragma-suppressed warnings from `GetDiagnostics()` (checked: `CS8602`, `8602` and a bare
  `#pragma warning disable` all remove `CS8602`; `[SuppressMessage(..., "CS8602")]` does not; `NullablePatternTests`
  pins the same). The ids qlcheck reports from the compiler are in `CompilationEngine.cs:18-48`: `CS8618`,
  `CS8602`, `CS8605`, `CS8670`, `CS8604`, `CS8600`, `CS8601`, `CS8625`, `CS8603` (nullable rows) and `CS8019`
  (`unused-using`). ADR 0008 says so since plan 34 (step 2), and still calls this Check "planned".
- **`no-thread-static-initializer`.** Conflict with a live row: `static-field-inline-init` (`SymbolEngine.cs:107`,
  `StylePatterns.StaticWithoutInitializer` at `StylePatterns.cs:662`) reports every static field **without** an
  initializer, including `[ThreadStatic] static int counter;`, which is this Check's fix (D14).
- **`obsolete-needs-reason`, `thread-static-on-static`.** No overlap. Several live rows treat `[Obsolete]` as a
  reason to stay quiet (`unused-parameter`, `unread-private-field`, `static-if-no-instance`); unaffected.

Out of scope: the 8 Drop rows of this theme (`debugger-display-member`, `default-parameter-value`,
`no-optional-ref`, `optional-attribute-pair`, `pure-returns-value`, `serialization-callback`, `sta-thread`,
`wrap-native-method`; revival review #85-101: legacy interop or formatter-era attributes, debugger-only effect, or
rare), and the 12 the theme file already marked not worth reviving.

Other themes: `no-datetime-primary-key` and `single-key-attribute` are EF Core Checks and `blazor-query-param-type`
and `js-invokable-public` are Blazor Checks, close to plan 29 (aspnet-ef); the thread-static pair is close to
plan 31 (async-threading). They stay here because their whole test is one attribute; nothing in plans 23-32 must
land first. Plan 29 can reuse the `EntityKeys` query this plan adds.

## Design

Shared policy (D15): every row skips generated files (`GeneratedFiles.IsGenerated`), since protobuf, EF migration
designers and similar tools emit bare `[Obsolete]`, `[ExcludeFromCodeCoverage]`, `[SuppressMessage]` and
`#pragma warning disable` lines nobody edits. Test files are included, except for `no-explicit-caller-info` (D5).
Rows that bind symbols report nothing for an attribute that does not resolve. Two small queries are added:
`Queries/CallerInfo.cs` (the four caller-info attributes, by name and by `System.Runtime.CompilerServices` symbol)
and `Queries/EntityKeys.cs` (`[Key]` and `[PrimaryKey]` by symbol; `Lookups.IsKey` moves onto it).

### 1. `thread-static-on-static` (Syntax, S)

A field declaration with a `ThreadStatic` attribute (`Shapes.HasAttribute`) and no `static` or `const` modifier.
Finding on the attribute. No replacement: making the field static changes every reader, so the agent decides.

### 2. `no-thread-static-initializer` (Syntax, S)

A `static` field declaration with a `ThreadStatic` attribute where any declarator has an initializer. Finding on the
initializer's `= value`. No replacement (removing it changes what the first thread sees). `static-field-inline-init`
stops reporting `[ThreadStatic]` fields in the same step (D14). An instance field with both shapes gets only row 1.

### 3. `obsolete-needs-reason` (Syntax, S)

An attribute named `Obsolete` with no positional argument, or whose first positional argument is a blank string
literal or `string.Empty`. A non-literal argument (a constant) counts as a reason (D8). Named `DiagnosticId` or
`UrlFormat` arguments without a message do not. Finding on the attribute.

### 4. `coverage-exclusion-reason` (Syntax, S)

An attribute named `ExcludeFromCodeCoverage` with no `Justification = ...` named argument, or one whose value is a
blank literal or `string.Empty` (D8). Finding on the attribute. On by default (it guards the opt-in `coverage`
Check but is cheap and syntax-only).

### 5. `attribute-usage` (Symbol, S)

A non-abstract class whose base chain reaches `System.Attribute`, where neither the class nor any base type below
`System.Attribute` carries `[AttributeUsage]` (by symbol, `System.AttributeUsageAttribute`), whether that base is
in source or metadata (D1). Abstract classes are exempt (review). Finding on the class identifier, as
`seal-attribute` does. Generic attribute classes count like any other.

### 6. `caller-info-last` (Symbol, S)

In any parameter list (methods, constructors, local functions, delegates, indexers), a parameter with
`[CallerMemberName]`, `[CallerFilePath]`, `[CallerLineNumber]` or `[CallerArgumentExpression]` followed by a
parameter with none of them, `params` included (D3). Finding on the first caller-info parameter outside the
trailing run. Skipped: overrides, explicit and implicit interface implementations (`Symbols.ImplementsInterface`),
where the base fixes the order and the Finding belongs on the base (D3).

### 7. `no-expected-exception` (Symbol, S)

An attribute whose type is, by symbol, MSTest's
`Microsoft.VisualStudio.TestTools.UnitTesting.ExpectedExceptionAttribute`, a subclass of its
`ExpectedExceptionBaseAttribute`, or NUnit 2's `NUnit.Framework.ExpectedExceptionAttribute` (D11). Any file,
not only test paths: the symbol already proves it is test code. Finding on the attribute.

### 8. `js-invokable-public` (Symbol, S)

A method with `Microsoft.JSInterop.JSInvokableAttribute` (by symbol) that Blazor's dispatcher cannot find (D6):
declared accessibility not `Public` (explicit interface implementations included); or static, in a type that is not
public all the way out (`Symbols.IsVisibleOutsideAssembly` minus `protected`); or generic. The detail names which.
Finding on the method identifier.

### 9. `blazor-query-param-type` (Symbol, S)

A property with `Microsoft.AspNetCore.Components.SupplyParameterFromQueryAttribute` (by symbol) whose type, after
taking an array's element type, is not one of `string`, `bool`, `DateTime`, `DateOnly`, `TimeOnly`, `decimal`,
`double`, `float`, `Guid`, `int`, `long`, or `Nullable<T>` of one of the value types. `DateOnly`/`TimeOnly` are
always allowed (D7); `DateTimeOffset` is not (current-state finding). Finding on the property type.

### 10. `single-key-attribute` (Symbol, S)

In one class, more than one property with `System.ComponentModel.DataAnnotations.KeyAttribute` (by symbol, so
MessagePack's `[Key(0)]` and similar never match), counting properties inherited from source base classes. Skipped
when the class or a base has EF Core's `[PrimaryKey]` (D10). One Finding on each `[Key]` after the first, so each
is removed or folded into `[PrimaryKey]`.

### 11. `no-explicit-caller-info` (Symbol, M)

An `IArgumentOperation` with `ArgumentKind.Explicit` whose parameter has `[CallerMemberName]`, `[CallerFilePath]` or
`[CallerLineNumber]` (`[CallerArgumentExpression]` is left out, D4). Skipped (review):
- forwarding: the argument is a reference to a parameter of the enclosing method, local function or lambda that
  has the same caller-info attribute (`void Fwd([CallerMemberName] string c = "") => Log("a", c);`);
- `nameof(...)` passed to a `[CallerMemberName]` parameter (`OnPropertyChanged(nameof(Total))`).

A string literal naming another member (`OnPropertyChanged("Total")`) is reported; the message points at
`nameof`. Test files are skipped (D5). Finding on the argument. No replacement: dropping a middle positional
argument would shift the rest.

### 12. `no-datetime-primary-key` (Symbol, M)

A property whose type (nullable unwrapped) is `DateTime`, `DateTimeOffset`, `DateOnly` or `TimeOnly` (D9), and that
is the single-property key of its class:
- it is the only property with `[Key]` (by symbol, review); or
- the class's `[PrimaryKey]` names only it; or
- it is named `Id` or `<ClassName>Id`, the class has no `[Key]`/`[PrimaryKey]`, and `EntityTypes.IsEntity` says a
  `DbSet<T>` for the class exists in the compilation (review).

Composite keys are skipped (D9). A fluent `HasKey(x => x.TakenAt)` is not read. Finding on the property type.

### 13. `no-inline-suppression` (Syntax, M)

- An attribute named `SuppressMessage` or `UnconditionalSuppressMessage`, on any target, `[assembly: ...]` in a
  `GlobalSuppressions.cs` included, with or without `Justification` (D13).
- A `#pragma warning disable` directive (structured trivia, walked as `TriviaMatch` does) that lists no ids, or
  lists one of the ids qlcheck reports from the compiler, written `CS8602` or `8602`. The id set is read from one
  list next to `CompilationEngine` (each compiler-backed row's ids), so a new row cannot fall out of step. The
  detail names the hidden Checks ("This also hides qlcheck's `null-dereference` Findings."). `#pragma warning
  restore` and pragmas for other ids are not reported; `#nullable disable` is not reported (D12).

Finding on the attribute or the directive.

### Messages

| Row | Message |
|---|---|
| `thread-static-on-static` | `[ThreadStatic]` is ignored on an instance field: every thread that uses the object still shares the field. Make the field `static` if each thread needs its own value, or remove the attribute. |
| `no-thread-static-initializer` | Do not initialize a `[ThreadStatic]` field inline: the initializer runs once, on the first thread only, and every other thread sees the default value. Initialize it where it is read (`counter ??= ...`), or use `ThreadLocal<T>` with a value factory. |
| `obsolete-needs-reason` | Say why this member is obsolete and what to use instead (`[Obsolete("Use NewMethod instead.")]`): the compiler shows that text to every caller. |
| `coverage-exclusion-reason` | Give `[ExcludeFromCodeCoverage]` a reason (`Justification = "..."`): the excluded code drops out of the `coverage` Check, and a reader cannot tell why. Exclude code only when the user agrees it needs no tests. |
| `attribute-usage` | Mark this attribute class with `[AttributeUsage]`: without it the attribute is allowed on every kind of declaration, so a misplaced use compiles and does nothing. State the targets it is meant for. |
| `caller-info-last` | Move caller-information parameters to the end of the parameter list: a positional argument meant for a later parameter fills this one instead, and the caller information is lost. |
| `no-expected-exception` | Do not use `[ExpectedException]`: the test passes if any line throws, the arrange step included. Assert the throw around the one call that should throw (`Assert.ThrowsExactly<T>(...)` in MSTest, `Assert.Throws<T>(...)` in NUnit). |
| `js-invokable-public` | JavaScript cannot call this `[JSInvokable]` method, so the call fails at runtime. Blazor finds only public, non-generic methods, and a static one also needs a public containing type. |
| `blazor-query-param-type` | Blazor cannot bind a query parameter of this type and throws when the page receives it. Use `string`, `bool`, `int`, `long`, `float`, `double`, `decimal`, `Guid`, `DateTime`, `DateOnly` or `TimeOnly`, a nullable form, or an array of one of them. |
| `single-key-attribute` | Do not mark more than one property with `[Key]`: EF Core rejects it when it builds the model. Declare the composite key once, with `[PrimaryKey(nameof(A), nameof(B))]` on the class or `HasKey` in `OnModelCreating`, and remove the `[Key]` attributes. |
| `no-explicit-caller-info` | Do not pass a value to a caller-information parameter: the compiler fills it in, and a written value goes stale when the code moves or is renamed. Remove the argument; to name another member, pass `nameof(Member)`. |
| `no-datetime-primary-key` | Do not use a date or time as a primary key: two rows written in the same instant collide, and the value changes with precision and time zone. Use a generated key (`int`, `long` or `Guid`) and keep the time as its own column, with a unique index if it must be unique. |
| `no-inline-suppression` | Do not silence a warning in source: fix the code it points at. If the user decides the warning does not apply here, keep the suppression only with their agreement and a dated `// qlcheck-ignore: no-inline-suppression checked-on:<YYYY-MM-DD>` comment above it (ADR 0008), so it is reviewed again in a year. |

## Decisions

Resolved:

- **Scope: the 13 Revive rows of theme `attributes`**, 8 Drops out (user, revival review 2026-12-05).
- **`attribute-usage`:** abstract attribute bases are exempt; `[AttributeUsage]` inherited from a base in source
  counts as present (user, revival review 2026-12-05). D1 extends this to metadata bases.
- **`blazor-query-param-type`:** by symbol; `DateOnly`/`TimeOnly` (with nullable and array forms) allowed on .NET 8+
  targets; the unsupported type throws at runtime (user, revival review 2026-12-05). D7 settles "on .NET 8+".
- **`caller-info-last`:** as planned; a caller-info parameter before another optional parameter gets filled by
  positional arguments by mistake (user, revival review 2026-12-05).
- **`coverage-exclusion-reason`:** as planned; it stops an agent quietly excluding code to get past the opt-in
  `coverage` Check (user, revival review 2026-12-05).
- **`js-invokable-public`:** by symbol (`Microsoft.JSInterop.JSInvokableAttribute`); Blazor cannot call a
  non-public method at runtime (user, revival review 2026-12-05).
- **`no-datetime-primary-key`:** `[Key]` by symbol; the `Id`/`<Type>Id` convention counts only when a `DbSet<T>` for
  the type exists in the compilation (user, revival review 2026-12-05).
- **`no-expected-exception`:** by symbol (MSTest/NUnit) (user, revival review 2026-12-05).
- **`no-explicit-caller-info`:** forwarding the current method's own caller-info parameter is exempt, and so is
  `nameof(...)` passed to `[CallerMemberName]` (user, revival review 2026-12-05).
- **`no-inline-suppression`:** `[SuppressMessage]`/`[UnconditionalSuppressMessage]`, plus `#pragma warning disable`
  only when it disables a diagnostic qlcheck itself reports; the message stays in step with ADR 0008 (user, revival
  review 2026-12-05).
- **`no-thread-static-initializer`, `thread-static-on-static`, `obsolete-needs-reason`:** as planned; the message of
  `obsolete-needs-reason` tells callers what to use instead (user, revival review 2026-12-05).
- **`single-key-attribute`:** `Key` by symbol (`System.ComponentModel.DataAnnotations`); EF Core rejects several
  `[Key]` attributes as a composite key (user, revival review 2026-12-05).
- **Plan 01:** D9 (one theme per plan, S-sized first); the theme file's conventions (fixtures compile, G1; a name-only
  row needs G2's allowlist, which `Row.Handle` rows avoid).

Agreed with the recommendation (user, 2026-12-08):

- **D1. `attribute-usage`: a usage inherited from a metadata base.** Recommended: any base type below
  `System.Attribute` with `[AttributeUsage]` counts, source or metadata (`FactAttribute`, `ActionFilterAttribute`,
  `ValidationAttribute` subclasses with their own usage): the compiler applies it, and restating it is noise.
  Alternative: only source bases count, as the review note reads literally; every MVC filter or xunit attribute
  subclass would then be reported (qlcheck's own `AspNetPackFactAttribute` among them).
- **D2. Double Finding with `seal-attribute`** on an unsealed attribute class with no usage. Recommended: accept;
  the fixes differ and both are one line. Alternative: `attribute-usage` skips classes `seal-attribute` reports.
- **D3. `caller-info-last` engine and `params`.** Recommended: Symbol class, so overrides and interface
  implementations are skipped (their order is fixed elsewhere); and a `params` parameter after a caller-info one is
  reported, because `Log("x {0}", 1)` fills the caller-info parameter with the format string, the very bug the
  review names. Alternative: the theme file's Syntax row, which reports overrides too and exempts `params`.
- **D4. `[CallerArgumentExpression]` in `no-explicit-caller-info`.** Recommended: left out; passing
  `nameof(value)` to a guard such as `ThrowIfNullOrEmpty(value, nameof(value))` is redundant at worst and common.
  Alternative: include it with the same forwarding exemption.
- **D5. `no-explicit-caller-info` in test files.** Recommended: skipped; a test of a caller-info method passes the
  value on purpose to pin its output. Alternative: included, like most rows.
- **D6. `js-invokable-public` scope.** Recommended: report everything Blazor's dispatcher cannot find: non-public
  methods, explicit interface implementations, static methods in a non-public type, generic methods. Alternative:
  only non-public methods, as the theme file wrote it (it also exempted explicit implementations, which fail the
  same way).
- **D7. Target framework.** Walk rows cannot see the project's target framework. Recommended: no new plumbing;
  `DateOnly`/`TimeOnly` are always allowed (.NET 6 and 7, the only Blazor versions that reject them, are out of
  support), and `Justification` is always asked for (a netstandard2.0 or net4x library, which lacks the property,
  gets a Finding it can only suppress with a dated comment). Alternative: pass `ProjectSettings.TargetFrameworks`
  into `WalkContext`, as `CatalogRun` already does for `CompilationContext`, and gate both.
- **D8. What counts as a reason** for `[Obsolete]` and `Justification`. Recommended: any argument that is not a blank
  string literal or `string.Empty`; a constant (`Reasons.Generated`) counts. Alternative: evaluate the constant with
  the model and require a non-blank value (needs the Symbol class for two otherwise syntax-only rows).
- **D9. `no-datetime-primary-key` types and composite keys.** Recommended: `DateTime`, `DateTimeOffset`, `DateOnly`
  and `TimeOnly`, single-property keys only (a `[PrimaryKey]` naming one property counts); a composite key such as
  `(SensorId, TakenAt)` is a normal time-series key and is skipped. Alternative: `DateTime`/`DateTimeOffset` only
  and `[Key]`/convention only, as the theme file wrote it.
- **D10. `single-key-attribute` outside EF Core.** Recommended: report wherever `[Key]` resolves to DataAnnotations,
  except classes with `[PrimaryKey]`; a fluent `HasKey` is not read (it makes the `[Key]`s dead and misleading, so
  the Finding still helps). Entity classes often live in a project that does not reference EF Core, so gating on EF
  Core would miss most of them. EF6 (`[Key]` with `[Column(Order)]`) and OData composite keys are accepted false
  positives. Alternative: report only when the compilation references EF Core.
- **D11. `no-expected-exception` attributes.** Recommended: MSTest's attribute and every subclass of
  `ExpectedExceptionBaseAttribute` (custom expected-exception attributes have the same flaw), plus NUnit 2's. Any
  file, `Row.Handle`, not `Row.Test`. Alternative: the two named attributes only.
- **D12. `#nullable disable` and `#nullable disable warnings`** also hide qlcheck's nullable Findings. Recommended:
  not reported; they are how a project migrates to nullable file by file, and `null-forgiving-needs-nullable` already
  watches such regions. Alternative: report them in a project with `<Nullable>enable</Nullable>`.
- **D13. `[SuppressMessage]` with a `Justification`.** Recommended: still reported; the user-approved escape hatch is
  the dated `qlcheck-ignore` on this Finding, which forces a yearly review. Alternative: a non-blank `Justification`
  exempts it (the agent could write one itself, which defeats the Check).
- **D14. `static-field-inline-init` contradicts `no-thread-static-initializer`.** Recommended: in this plan's step,
  `StaticWithoutInitializer` skips fields with `[ThreadStatic]`, so the two rows never ask for opposite fixes.
  Alternative: none that keeps both rows on; leaving it means every fix produces a new Finding.
- **D15. Generated and test code.** Recommended: all 13 rows skip generated files; test files are included except
  D5. Alternative: skip generated files only for the four rows generators commonly trip (`obsolete-needs-reason`,
  `coverage-exclusion-reason`, `no-inline-suppression`, `attribute-usage`).

## Implementation steps (one commit each, test-first)

Each step: Red tests in a new `*PatternTests.cs`, then pattern, row (with its class), message in `checks.json`, bad
and good fixtures in `fixtures.json` (stubs where named), `CatalogTests` and `QlcheckAppTests` counts +1, and a
generated-file test (`<auto-generated/>` header) among the not-reported cases.

1. **`thread-static-on-static`** (Syntax). Red: `[ThreadStatic] int x;`, `[System.ThreadStatic] int x;`,
   `[ThreadStaticAttribute] int x;` reported on the attribute; `[ThreadStatic] static int x;`, an unattributed
   instance field not.
2. **`no-thread-static-initializer`** (Syntax). Red: `[ThreadStatic] static int x = 1;`, a second declarator with an
   initializer reported; `[ThreadStatic] static int x;`, `static int x = 1;`, `[ThreadStatic] int x = 1;` (row 1's)
   not. Also `static-field-inline-init` no longer reports `[ThreadStatic] static int x;` (D14), and its tests stay
   green.
3. **`obsolete-needs-reason`** (Syntax). Red: `[Obsolete]`, `[Obsolete("")]`, `[Obsolete("  ", true)]`,
   `[Obsolete(string.Empty)]`, `[Obsolete(DiagnosticId = "X1")]` reported; `[Obsolete("Use New.")]`,
   `[Obsolete(Reasons.Old)]` not.
4. **`coverage-exclusion-reason`** (Syntax). Red: `[ExcludeFromCodeCoverage]`, `Justification = ""` reported;
   `Justification = "generated"`, a constant, not.
5. **`attribute-usage`** (Symbol). Red: `class TagAttribute : Attribute`, a subclass of a source base without usage
   reported; with `[AttributeUsage]`, abstract, a subclass of a source base with usage, a subclass of a stubbed
   metadata base with usage (D1), a non-attribute class not.
6. **`caller-info-last`** (Symbol). Add `Queries/CallerInfo.cs`. Red: each of the four attributes before a plain
   optional parameter, before a required one, before `params` (D3), in a constructor and a local function, reported
   on the right parameter; caller-info last, two caller-info parameters last, an override and an implicit interface
   implementation of a reported base, not.
7. **`no-expected-exception`** (Symbol, MSTest/NUnit stubs). Red: MSTest's, NUnit's, a subclass of
   `ExpectedExceptionBaseAttribute` reported, in a non-test path too; `Assert.ThrowsExactly`, a user attribute named
   `ExpectedException` in another namespace not.
8. **`js-invokable-public`** (Symbol, JSInterop stub). Red: private, internal, protected instance methods; a public
   static method in an internal class; a generic public method; an explicit interface implementation, each with its
   detail; a public method, a public static method of a public class, a public instance method of an internal class
   not.
9. **`blazor-query-param-type`** (Symbol, Components stub). Red: a class type, `DateTimeOffset`, `Customer[]`,
   `List<int>` reported on the type; each allowed type, its nullable form, `int[]`, `Guid?[]`, `DateOnly`, a
   property without the attribute not.
10. **`single-key-attribute`** (Symbol). Add `Queries/EntityKeys.cs`; `Lookups.IsKey` uses it, its tests stay
    green. Red: two and three `[Key]` properties (Findings on the second and third), one inherited from a source base;
    one `[Key]`, a class with `[PrimaryKey]` (stub), a `MessagePack`-style `KeyAttribute` stub not.
11. **`no-explicit-caller-info`** (Symbol). Red: a literal to `[CallerMemberName]`, `[CallerFilePath]`,
    `[CallerLineNumber]`, positional and named, `OnPropertyChanged("Total")`; not: the omitted argument, forwarding
    the enclosing method's own `[CallerMemberName]` parameter, `nameof(Total)`, a `[CallerArgumentExpression]`
    argument (D4), the same call in a test path (D5).
12. **`no-datetime-primary-key`** (Symbol, EF Core stubs). Red: `[Key] DateTime TakenAt`, `DateTimeOffset?`,
    `DateOnly`, `Id` of type `DateTime` on a `DbSet` entity, `[PrimaryKey(nameof(TakenAt))]`; not: `int Id`, a
    `DateTime Id` on a class with no `DbSet`, a composite `[PrimaryKey]` with a `DateTime` part, a `DateTime` that
    is not a key.
13. **`no-inline-suppression`** (Syntax). Red: `[SuppressMessage(...)]` with and without `Justification`,
    `[assembly: SuppressMessage(...)]`, `[UnconditionalSuppressMessage(...)]`, `#pragma warning disable CS8602`,
    `disable 8602`, `disable CS0168, CS8019`, bare `#pragma warning disable`, each pragma with the hidden Check ids in
    the detail; not: `#pragma warning disable CS0168`, `#pragma warning restore CS8602`, `#nullable disable` (D12), a
    `// qlcheck-ignore:` comment. The compiler id list moves next to `CompilationEngine` and a test pins it to the
    rows' ids.
14. **Self-scan and docs.** `./run .` (expected 0; record and fix anything found). README counts +13 (Syntax +5,
    Symbol +8). `01-placeholders/attributes.md`: the 13 section headings get "- revived by plan 22". ADR 0008 says
    the Check exists (plan 34 already corrected what `[SuppressMessage]` does). Plans index
    row; plan done.
