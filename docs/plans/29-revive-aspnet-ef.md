# Plan 29: ASP.NET Core and EF Core: routes, actions, request models, SQL text, migrations

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 28 (previous plan in the revival chain), 19 (`redundant-task-wrap`'s
controller-action test moves into the shared `Controllers` query)

## Progress

- **Step 1, `Controllers` and `RouteTemplates`:** `Queries/Controllers.cs` (`IsController`, `IsApiController` with
  type, base and assembly attributes, `IsAction`) and `Queries/RouteTemplates.cs` (`RouteTemplate(Expression, Value,
  Site, Owner, Handler)`); `redundant-task-wrap` now uses `Controllers.IsAction` (its tests are unchanged). Two
  corrections from the 10.0 reference pack: `MapGroup`'s string parameter is `prefix`, not `pattern`, and
  `[AcceptVerbs]` takes its template through the named `Route` property, not a constructor argument; both are read.
  New `tests/Qlcheck.Tests/Catalog/AspNetCoreStubs.cs`. Self-scan 0.
- **Step 2, `sql-keyword-whitespace`:** `SqlKeywordWhitespacePattern` (Syntax) and `SqlText.IsKeyword` (D7). One
  change from the design: the replacement goes with the reported node, so it is the right-hand piece with a leading
  space when that piece is a regular literal (`"SELECT * FROM" + table` gets a Finding and no replacement), instead of
  the left piece with a trailing space. Self-scan 0.
- **Step 3, `dynamic-sql`:** `DynamicSqlPattern` (Symbol). A bound call must be one of the four methods on
  `RelationalQueryableExtensions`/`RelationalDatabaseFacadeExtensions` (the `sql` parameter via `IInvocationOperation`);
  an unbound one falls back to the member name and the first (or `sql:`) argument (D3). Locals follow their initializer
  unless `LocalFacts.WrittenBetween` (D5). Self-scan 0.
- **Step 4, `model-binding`:** `ModelBindingPattern` (Symbol): `Query`/`Form` bound to an `HttpRequest` property,
  a constant key, and the nearest enclosing method, local function or accessor (lambdas looked through) is a
  `Controllers.IsAction` method. Self-scan 0.
- **Step 5, `no-backslash-route`:** `BackslashRoutePattern` (Symbol) over `RouteTemplates.Of`. A template given by a
  `const` is reported without a replacement; regular literals are rebuilt with `SymbolDisplay.FormatLiteral`, verbatim
  ones with doubled quotes. Self-scan 0.
- **Step 6, `no-rooted-action-route`:** `RootedActionRoutePattern` (Symbol); the controller template is found by
  the new `RouteTemplates.HasTypeTemplate` (attribute data up the base chain, constructor `template` or named
  `Route`). Self-scan 0.
- **Step 7, `http-verb-attribute`:** `HttpVerbAttributePattern` (Symbol): `Controllers.IsAction` and
  `IsApiController`, and no attribute implementing `IActionHttpMethodProvider`. The stub `ControllerBase.Ok()` methods
  are `[NonAction]`, as the real ones are. Self-scan 0.
- **Step 8, `client-evaluated-default`:** `ClientEvaluatedDefaultPattern` (Symbol); EF stubs gained
  `Metadata.Builders.PropertyBuilder`/`PropertyBuilder<T>`/`EntityTypeBuilder<T>` and `RelationalPropertyBuilderExtensions`.
  The walk does not enter `new` expressions or lambdas, and `nameof` is not an invocation here. Self-scan 0.
- **Step 9, `migration-narrow-column`:** `MigrationNarrowColumnPattern` (Syntax): seven rules over the named
  constant arguments (max length, max length under `(max)`/`text`, precision, scale, `(n)` in the type strings, SQL
  integer widths incl. PostgreSQL `int8/4/2`, CLR integer widths); the first that matches gives the detail. Test stubs
  for `Migration`/`MigrationBuilder` are inline in the test. Self-scan 0.
- **Step 10, `required-value-input`:** `RequiredValueInputPattern`, a `CompilationRow` (Compilation class), over the
  new `Queries/RequestInputs.cs` (input types with where they are first bound; endpoints come from `RouteTemplates`'
  handlers). A positional record property also reads its parameter's attributes. The `CompilerIds` completeness test
  now lists the rows that read no compiler diagnostic (`magic-literal-shared`, `required-value-input`). Self-scan 0.
- **Step 11, reference pack, self-scan and docs:** `AspNetPackRowsTests` compiles a controller, a request model and a
  `Program` with `MapGet` against `SharedFrameworks.AspNetCore()` (no errors) and gets exactly one Finding from each of
  the five ASP.NET rows; it ran (not skipped) on this machine (10.0.13 pack). Self-scan 0. README 422 checks (Syntax
  172, Symbol 178, Compilation 9); the nine headings in `01-placeholders/aspnet-ef.md` marked revived; plans index
  row. Plan done.

## Goal

Revive the nine Revive rows of `01-placeholders/aspnet-ef.md` (revival review #102, #105-112). Each was removed in
plan 01 as a name-only placeholder; each comes back with a real matcher:

1. **`client-evaluated-default`**: `HasDefaultValue(DateTime.UtcNow)` is evaluated once when EF Core builds the model,
   so every row gets the same value.
2. **`dynamic-sql`**: `FromSqlRaw`/`ExecuteSqlRaw`/`SqlQueryRaw` with SQL text built from values.
3. **`http-verb-attribute`**: an `[ApiController]` action without `[HttpGet]`/`[HttpPost]`/...: it answers every verb.
4. **`migration-narrow-column`**: an EF migration's `Up` narrows a column (`maxLength: 10, oldMaxLength: 50`) with no
   data conversion before it.
5. **`model-binding`**: `Request.Query["name"]`/`Request.Form["name"]` read by a constant key in a controller action.
6. **`no-backslash-route`**: `\` in a route template.
7. **`no-rooted-action-route`**: an action template starting with `/` under a controller-level `[Route]`.
8. **`required-value-input`**: a non-nullable value-type property of a request model, which silently becomes `0` or
   `false` when the client leaves it out.
9. **`sql-keyword-whitespace`**: `"SELECT id" + "FROM users"`: a keyword glued to the next word.

```csharp
[ApiController, Route("api/orders")]
public class OrdersController : ControllerBase
{
    public IActionResult List() => Ok();                       // http-verb-attribute
    [HttpGet("/all")] public IActionResult All() => Ok();      // no-rooted-action-route: ignores "api/orders"
    [HttpGet("by\\{id}")] public IActionResult Get(int id)     // no-backslash-route
        => Ok(db.Orders.FromSqlRaw($"SELECT * FROM Orders WHERE Id = {id}"));   // dynamic-sql
    [HttpPost] public IActionResult Post(Order o) => Ok();
}
public class Order { public int Quantity { get; set; } }       // required-value-input: missing => 0
```

Acceptance:
- Red-first tests for each reported and skipped shape; compiling bad and good fixtures (G1), stubs in the real
  `Microsoft.AspNetCore.*`/`Microsoft.EntityFrameworkCore.*` namespaces.
- One `[AspNetPackFact]` test runs the ASP.NET rows against the real reference pack, so the qualified names are
  checked against the real assemblies, not only against the stubs.
- Counts +9: Symbol +6, Syntax +2, Compilation +1.
- Self-scan recorded (expected 0: qlcheck has no ASP.NET Core or EF Core code, and its SQL concatenations are inside
  string literals of tests).

## Current state

- **Out of scope:** `controller-route` (#103, Drop: action-level templates without a class `[Route]` are valid) and
  `default-value-type` (#104, Drop: EF model validation rejects a mistyped default at startup). The five rows under
  "Not worth reviving" in the theme file stay there.
- **Ids:** none of the nine is in `checks.json`.
- **ASP.NET Core in compilations:** plan 00 resolved it. A project with a web SDK or a
  `FrameworkReference Microsoft.AspNetCore.App` gets the installed reference pack (`SharedFrameworks.cs:36-43`,
  applied in `CSharpCompilations.cs:32-39`); without the pack, web types stay unresolved. **EF Core** is a package and
  resolves only from a restored `project.assets.json` (`ProjectReferences.Load`). Fixtures and pattern tests compile
  with platform references only (`CSharpCompilations.Create`, used by `CatalogTests.cs:551` and `MatchFixtures`), so
  they still need stubs, as the theme file says.
- **Test stubs:** `EfCoreStubs.cs` (`DbContext`, `DbSet<T>`, `EntityFrameworkQueryableExtensions`), `OptionsStubs.cs`
  and `LoggingStubs.cs` exist; there is no ASP.NET Core stub file. `RedundantTaskWrapPatternTests.cs:90-120` declares
  `ControllerBase` and `NonActionAttribute` inline. `AspNetPackFactAttribute.cs` skips a test when the pack is missing.
- **Three controller tests exist, all different:**
  - `RedundantTaskWrapPattern.InControllerAction` (`RedundantTaskWrapPattern.cs:83-89`, plan 19): public instance
    method, not `[NonAction]`, base chain contains `Microsoft.AspNetCore.Mvc.ControllerBase` by qualified name.
  - `TaintModel.IsAction`/`IsController` (`Dataflow/TaintModel.cs:162-181`): by simple name (`ControllerBase`, or an
    `ApiController` attribute in the base chain), on purpose, so an unrestored project still has request sources.
    It misses `[assembly: ApiController]`.
  - `check-model-state` (`Patterns.cs:440`) and `controller-single-responsibility`: class name ends in `Controller`.
  The theme file's "name ends in `Controller` or has `ApiController`" matcher would be a fourth.
- **Related live rows:** `sql-injection` (`TaintEngine.cs:205-218`) has `FromSqlRaw` and `ExecuteSqlRaw*` as sinks
  (with a name fallback when EF does not resolve, `.Unresolved(...)`), and `SqlQueryRaw` since plan 34 (step 1).
  `check-model-state`, `controller-base`, `produces-response-type` (`SymbolPatterns.cs:176`),
  `options-validate-on-start` (plan 18) and `redundant-task-wrap` (plan 19) look at ASP.NET Core code, but none reports
  these shapes. `string-concat` skips any concatenation that looks like SQL (`StringConcatPattern.cs:42`, `:73`), so
  it never meets `sql-keyword-whitespace`.
- **`SqlText`** (`SqlText.cs:5-13`) has a private keyword set used only by `LooksLikeSql`, which `string-concat` and
  `magic-literal` (`Queries/LiteralContext.cs:84`) use to recognise SQL. The set has no `AND`, `OR`, `BY`, `ON`, `IN`,
  `AS`, `IS`, `NOT`, `NULL`, `TOP` or `TABLE` (D7).
- **Compilation rows** live in `CompilationEngine.cs` (7 today) and see `ReportableTrees` and `SourceTrees`
  (`CompilationContext.cs:37-41`). A compilation holds the scanned files of one project (`CatalogRun.cs:61-77`), so a
  request model in another project is metadata there and cannot be reported.
- **Helpers to reuse:** `Symbols.Is`/`QualifiedName` (`Queries/Symbols.cs:65`, `:78`), `LocalFacts.WrittenBetween`
  (`Queries/LocalFacts.cs:51`), `GeneratedFiles.IsGenerated` (`GeneratedFiles.cs:14`), `ctx.ReportWith` for
  replacements.
- **Checked against the 11.0 reference pack (2026-12-08):** `ApiControllerAttribute` targets `Assembly | Class`,
  `Inherited = true`; `RouteAttribute`, `HttpMethodAttribute` and `AcceptVerbsAttribute` implement
  `Microsoft.AspNetCore.Mvc.Routing.IRouteTemplateProvider`, and the verb attributes also implement
  `IActionHttpMethodProvider`; `Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions.Map*`/`MapGroup` take the
  template as a `string pattern`.
- **Theme-file claims that no longer hold:** the removed-row line numbers are stale; `dynamic-sql`,
  `model-binding`, `no-backslash-route` and `no-rooted-action-route` need the model (D2); `client-evaluated-default`'s
  matcher ("no constant value and not a `new`") would report `string.Empty`, `Guid.Empty`, `TimeSpan.Zero` and
  `DateTime.MinValue` (D4); `no-backslash-route`'s matcher would report a regex constraint such as
  `{id:regex(^\\d+$)}`.
- **Web app `Program.cs` compiles as an `Exe`** since plan 33 (the Web and Worker SDKs default `OutputType` to `Exe`),
  so its top-level statements no longer get CS8805. Minimal-API `Map*` calls live there (D9).

## Design

### Shared: `Queries/Controllers.cs` (D1)

- `IsController(type)`: `Microsoft.AspNetCore.Mvc.ControllerBase` is in the base chain (`Symbols.Is`).
- `IsApiController(type)`: `Microsoft.AspNetCore.Mvc.ApiControllerAttribute` on the type, on a base type, or on the
  assembly.
- `IsAction(method)`: an ordinary public instance method of a controller, not `[NonAction]`, not an override.
- `RedundantTaskWrapPattern.InControllerAction` switches to it; the only change there is that an override is no
  longer taken as an action. `TaintModel` keeps its name-based test.

### Shared: `Queries/RouteTemplates.cs`

The route template literals of a file: the `template` constructor argument of an attribute implementing
`IRouteTemplateProvider` (on a type or a method), and the `pattern` argument of a `Map*`/`MapGroup` method declared in
`Microsoft.AspNetCore.Builder`. Each with its literal and whether it sits on a type, an action or an endpoint call.
Also gives the handler (lambda or method group) of a `Map*` call, for row 8.

### 1. `client-evaluated-default` (Symbol)

`HasDefaultValue(value)` declared in a type under `Microsoft.EntityFrameworkCore` (by name when the call does not
bind, D3), whose argument is or contains an invocation (`Guid.NewGuid()`, `DateTime.Now.AddDays(1)`) or reads
`Now`/`UtcNow`/`Today` of `DateTime`/`DateTimeOffset` (D4). Not: constants, enum members, `new` expressions, static
readonly fields and properties. Finding on the argument; no replacement (the SQL function is provider-specific).
Generated files (EF's `.Designer.cs` and model snapshot carry `<auto-generated />`) are skipped.

### 2. `dynamic-sql` (Symbol, D2)

The `sql` argument of `RelationalQueryableExtensions.FromSqlRaw` or `RelationalDatabaseFacadeExtensions.ExecuteSqlRaw`,
`ExecuteSqlRawAsync` or `SqlQueryRaw` (by name when the call does not bind, D3) that is:
- an interpolated string, a `+` concatenation, or a `string.Format` call (by symbol);
- or a local whose declaration initializer is one of those and that is not written between declaration and call
  (`LocalFacts.WrittenBetween`, D5).

Not reported: anything with a constant value (`GetConstantValue`, which also covers `const` operands and constant
interpolated strings), a plain literal, a parameter or field. Finding on the argument. No replacement: switching to
`FromSql` turns `'{name}'` into the literal text `'@p0'`, so the quotes must go too; the message says so. Reported
alongside `sql-injection` when the value is also tainted (resolved).

### 3. `http-verb-attribute` (Symbol)

`Controllers.IsAction` on a method of an `IsApiController` type, with no attribute implementing
`IActionHttpMethodProvider` (`[HttpGet]`...`[AcceptVerbs]`). A `[Route]` alone does not count: it constrains the path,
not the verb. Static methods, overrides and `[NonAction]` are skipped (resolved). Finding on the method name.

### 4. `migration-narrow-column` (Syntax)

An `AlterColumn` call on the first parameter of an `Up(MigrationBuilder)` override, in a class whose base list names
`Migration`; the scaffolder always writes named arguments. Reported when, with constant values (D6):
- `maxLength` < `oldMaxLength`, or `maxLength` is set while `oldType` is unbounded (`(max)`, `text`);
- `precision` < `oldPrecision`, or `scale` < `oldScale`;
- the `type`/`oldType` strings narrow: `(n)` below `(m)` or `(max)`, or an integer type to a smaller one (`bigint` to
  `int`, `int` to `smallint`/`tinyint`, and the PostgreSQL `int8`/`int4`/`int2` names);
- `AlterColumn<int>` with `oldClrType: typeof(long)` (any narrower integer CLR type).

Skipped when a `Sql(...)` call on the same builder comes before it in the `Up` body (resolved), and in `Down`, which
undoes a widening. Generated files are skipped. Finding on the call; the detail names the column and both sizes.

### 5. `model-binding` (Symbol, narrowed)

An element access `X.Query[key]` or `X.Form[key]` where `Query`/`Form` is the property of
`Microsoft.AspNetCore.Http.HttpRequest` (any receiver: `Request`, `HttpContext.Request`), `key` has a constant string
value, and the innermost enclosing method is a `Controllers.IsAction` method. `Request.Body`, headers,
`TryGetValue` and non-constant keys are not reported (resolved). Finding on the element access; no replacement (the
fix changes the signature).

### 6. `no-backslash-route` (Symbol, D2)

A `RouteTemplates` literal whose value has a `\` outside `{...}` parameter segments; a backslash inside braces belongs
to a constraint (`{id:regex(^\\d+$)}`) and is kept. Finding on the literal; replacement: the literal with those
backslashes turned into `/`, when it is a regular or verbatim string (not raw or interpolated).

### 7. `no-rooted-action-route` (Symbol, D2)

A `RouteTemplates` literal on an action method (`Controllers.IsAction`) whose value starts with `/` or `~/`, in a
controller that has a type-level `IRouteTemplateProvider` attribute with a template, its own or inherited from a base
(`Inherited = true`). Finding on the literal; no replacement: the message asks the agent to confirm intent with the
user (resolved).

### 8. `required-value-input` (Compilation)

Inputs (D8): the parameter types of every `Controllers.IsAction` method, except `[FromServices]`/`[FromKeyedServices]`
parameters; the parameter types of `Map*` handlers that carry a binding attribute (`[FromBody]`, `[FromForm]`,
`[FromQuery]`, `[AsParameters]`); then, recursively, array and collection element types and the types of their
properties. Only classes, structs and records declared in the compilation's `SourceTrees` count.

Reported, for each such type in a `ReportableTrees` file: a public instance property with a `set` or `init`, or a
positional record parameter, whose type is a non-nullable value type (including enums, `DateTime`, `Guid`), that is
not `required` and has neither `[JsonRequired]` nor `[BindRequired]`; `[JsonIgnore]` and `[BindNever]` properties
are skipped. `[Required]` alone does not help. One Finding per property, on its identifier, with a detail naming one
action or endpoint that takes it.

### 9. `sql-keyword-whitespace` (Syntax)

The outermost `+` chain of string pieces whose literal text `SqlText.LooksLikeSql`. At each junction of two adjacent
pieces, the touching ends are glued when both are word characters; a non-literal piece, or an interpolation hole at the
edge of an interpolated string, counts as a word. Reported when one of the touching words is a SQL keyword from a new
`SqlText.IsKeyword` set (D7): `"SELECT id" + "FROM t"`, `"... = " + id + "AND x"`, `"SELECT * FROM" + table`. One
Finding per junction, on the right-hand piece. Replacement when the left piece is a regular string literal: the same
literal with a trailing space.

### Test and generated code

All nine include test files (plan 19, D7). Generated files are skipped by the two EF model rows (1, 4); the other rows
read hand-written declarations. None of the rows skips a file with compile errors (D9).

### Messages

| Row | Message |
|---|---|
| `client-evaluated-default` | This default is computed once, when EF Core builds the model, and is written into the migration as a constant, so every row gets the same value (the startup time, one fixed `Guid`). Use `HasDefaultValueSql(...)` with a database function (`CURRENT_TIMESTAMP`, `NEWID()`, `gen_random_uuid()`), or set the value in code when the entity is created. |
| `dynamic-sql` | Do not build the SQL text passed to `FromSqlRaw`, `ExecuteSqlRaw` or `SqlQueryRaw` from values: they become part of the query text instead of parameters. Use `FromSql`, `ExecuteSql` or `SqlQuery` with the interpolated string, which turns each `{value}` into a parameter (remove any quotes around it), or pass the values as parameters. |
| `http-verb-attribute` | Add an HTTP method attribute (`[HttpGet]`, `[HttpPost]`, ...) to this action: without one it answers every HTTP method, and OpenAPI generation fails on it. If it is not an action, mark it `[NonAction]` or make it non-public. |
| `migration-narrow-column` | This migration narrows a column without converting the data already in it: values that no longer fit make the migration fail or are truncated. Add a `migrationBuilder.Sql(...)` step before it that fixes those values, or keep the wider type. |
| `model-binding` | Bind this value as an action parameter (`[FromQuery(Name = "...")]` or `[FromForm(Name = "...")]`) instead of reading `Request.Query` or `Request.Form` by key: binding converts and validates it, and the action's signature shows what it reads. |
| `no-backslash-route` | Use `/` in route templates, not `\`: URL paths separate segments with `/`, so this route never matches the path it was meant for. |
| `no-rooted-action-route` | This action's route template starts with `/`, so it ignores the controller's `[Route]` prefix. Ask the user whether that is intended. If not, remove the leading `/` (or `~/`). If it is, keep it and add `// qlcheck-ignore: no-rooted-action-route checked-on:<YYYY-MM-DD>` on this line or the line above. |
| `required-value-input` | When a request leaves this value out, it silently becomes its default (`0`, `false`, the first enum member), and `[Required]` cannot tell. Make it nullable and `[Required]`, mark it `required`, or add `[JsonRequired]` (JSON body) or `[BindRequired]` (query, form, route). |
| `sql-keyword-whitespace` | These pieces of SQL are joined without a space, so a keyword runs into the next word (`idFROM`) and the query fails or means something else. Add a space at the end of the first piece or the start of the next. |

## Decisions

Resolved:

- **`client-evaluated-default` is revived as planned:** `HasDefaultValue(DateTime.UtcNow)` is evaluated once at model
  build (user, revival review 2026-12-05).
- **`dynamic-sql` is revived as planned and kept alongside `sql-injection`:** it judges the API choice and fires
  without taint; constant SQL is not reported (user, revival review 2026-12-05).
- **`http-verb-attribute` covers `[ApiController]` classes only** and skips `[NonAction]`, overrides and static
  methods (user, revival review 2026-12-05).
- **`migration-narrow-column` is exempt when a `Sql(...)` call comes before the `AlterColumn`** in the same `Up` (user,
  revival review 2026-12-05).
- **`model-binding` is narrowed** to `Request.Query[...]`/`Request.Form[...]` with a constant key inside a controller
  action; `Request.Body` and headers are not reported (user, revival review 2026-12-05).
- **`no-backslash-route` and `sql-keyword-whitespace` are revived as planned**, the latter reusing `SqlText.cs` (user,
  revival review 2026-12-05).
- **`no-rooted-action-route`'s message asks the author to confirm intent:** overriding the prefix can be deliberate
  (user, revival review 2026-12-05).
- **`required-value-input` is a Compilation row** over types used as controller action inputs, minimal-API parameters
  too if cheap (user, revival review 2026-12-05).
- **`controller-route` and `default-value-type` are dropped** (user, revival review 2026-12-05).
- **One theme file per plan, S-sized Checks first** (plan 01, D9); **fixtures compile and `good` is not an empty
  template** (plan 01, D3: guards G1 and G3).

Agreed with the recommendation (user, 2026-12-08):

- **D1. Recognising controllers.** Recommended: one `Queries/Controllers.cs` by qualified symbol (`ControllerBase` in
  the base chain; `[ApiController]` on the type, a base type or the assembly, all three allowed by the attribute), used
  by the ASP.NET rows and by `redundant-task-wrap`. `TaintModel` keeps its name-based test, where wider is the safe
  side for a source. Alternative: name-based everywhere, as `TaintModel` does, which also works without the reference
  pack but takes any user type named `ControllerBase`.
- **D2. Engines.** The theme file has `dynamic-sql`, `model-binding`, `no-backslash-route` and
  `no-rooted-action-route` as Syntax. Recommended: Symbol for all four: constant operands and constant interpolated
  strings need `GetConstantValue`; `Request` must be `HttpRequest`; route attributes are recognised by
  `IRouteTemplateProvider`, so a ServiceStack `[Route]` or a user `HttpGet` helper is not taken. Alternative: Syntax by
  names, which works without the reference pack or an EF restore.
- **D3. Unrestored EF Core.** Recommended: `dynamic-sql` and `client-evaluated-default` fall back to the method name
  (`FromSqlRaw`, `ExecuteSqlRaw`, `ExecuteSqlRawAsync`, `SqlQueryRaw`, `HasDefaultValue`) when the call does not bind,
  as `sql-injection` does (`TaintEngine.cs:212-213`); the names are EF's own. Alternative: symbol only, so an
  unrestored project gets nothing from these rows.
- **D4. `client-evaluated-default` candidates.** Recommended: an argument that is or contains an invocation, or reads
  `Now`/`UtcNow`/`Today` of `DateTime`/`DateTimeOffset`. Alternative: the theme file's "no constant value and not a
  value-type `new`", which also reports `string.Empty`, `Guid.Empty`, `TimeSpan.Zero` and `DateTime.MinValue`, all
  fixed values that are correct here.
- **D5. `dynamic-sql` through a local.** Recommended: follow a local to its initializer when it is not written before
  the call (`var sql = $"..."; ExecuteSqlRaw(sql)` is the common shape). Alternative: only the argument expression
  itself, as the theme file says.
- **D6. `migration-narrow-column` scope.** Recommended: lengths, precision and scale, `(n)`/`(max)` and integer widths
  in the type strings, and narrower integer CLR types. Making a column non-nullable is not included: the scaffolder
  adds a `defaultValue` for it, and it is a different failure. Alternative: the named integer arguments only
  (`maxLength`, `precision`, `scale` against their `old...` forms), with no type-string parsing.
- **D7. Keywords at a junction.** Recommended: a second set in `SqlText` (`IsKeyword`: the current words plus `AND`,
  `OR`, `NOT`, `IN`, `ON`, `AS`, `BY`, `IS`, `NULL`, `TOP`, `TABLE`), used only at the junction; `LooksLikeSql` keeps
  its set, because short words like `on` and `is` would make prose look like SQL to `string-concat` and `magic-literal`.
  Alternative: the current set only, which misses `"... = 1" + "AND ..."`.
- **D8. Which inputs `required-value-input` follows.** Recommended: controller action parameters (except
  `[FromServices]`/`[FromKeyedServices]`), their collection element types and nested property types; minimal-API
  handler parameters only when they carry a binding attribute, since a complex minimal-API parameter without one is
  often a DI service (a `DbContext`, a repository). Alternatives: every complex minimal-API parameter; or controllers
  only.
- **D9. Files with compile errors.** Recommended: these rows do not skip a file with errors (they read bound calls and
  literals, which still bind). The Web/Worker SDK `OutputType` default this decision first sent to a follow-up was
  fixed by plan 33 (step 1). Alternative: skip such files like the nullable rows.
- **D10. `sql-keyword-whitespace` and `StringBuilder`.** Recommended: `+` chains only, as planned. Alternative: also
  consecutive `Append("...")` calls on one builder, the same bug in another shape (`AppendLine` adds a newline, so it
  is never glued).

## Implementation steps (one commit each, test-first)

1. **`Controllers` and `RouteTemplates` queries.** Red: `ControllerBase` subclasses, `[ApiController]` on the class, on
   an abstract base and on the assembly; `[NonAction]`, static, override, private and non-controller methods are not
   actions; route literals from `[Route]`, `[HttpGet("x")]`, `[AcceptVerbs]`, `MapGet`, `MapGroup` (a `[HttpGet]`
   without a template gives none); `redundant-task-wrap` tests stay green. Green: both queries, new
   `tests/Qlcheck.Tests/Catalog/AspNetCoreStubs.cs`, `RedundantTaskWrapPattern` uses `Controllers`.
2. **`sql-keyword-whitespace`.** Red: `"SELECT id" + "FROM t"`, `"SELECT * FROM" + table`, `"WHERE a = " + id +
   "AND b = 1"`, `$"SELECT {c}" + "FROM t"`; two junctions give two Findings; the replacement adds a space. Not
   reported: pieces with spaces, `"a" + "b"` that is not SQL, `"WHERE a=" + id`, a `StringBuilder.Append` chain. Green:
   `SqlText.IsKeyword`, pattern, row (Syntax class), message, fixtures, counts +1.
3. **`dynamic-sql`.** Red: `FromSqlRaw($"...{name}...")`, `ExecuteSqlRaw("..." + id)`, `ExecuteSqlRawAsync`,
   `SqlQueryRaw(string.Format(...))`, a local with an interpolated initializer, an unresolved `FromSqlRaw` (D3). Not
   reported: a literal, a `const` concatenation, a constant interpolated string, `FromSql($"...")`, a parameter, a
   local reassigned before the call. Green: pattern, row (Symbol), message, fixtures (EF stubs), counts +1.
4. **`model-binding`.** Red: `Request.Query["name"]`, `Request.Form["name"]`, `HttpContext.Request.Query[Key]` with a
   `const` key, inside an action and inside a lambda in an action. Not reported: a variable key, `Request.Headers[...]`,
   `Request.Body`, `Query.TryGetValue`, a private helper method, a non-controller class. Green: pattern, row
   (Symbol), message, fixtures, counts +1.
5. **`no-backslash-route`.** Red: `[HttpGet("orders\\{id}")]`, `[Route(@"a\b")]` on a class, `MapGet("a\\b", ...)`;
   the replacement uses `/`. Not reported: `"orders/{id}"`, `"{id:regex(^\\d+$)}"`, a `\` in a non-route attribute.
   Green: pattern, row (Symbol), message, fixtures, counts +1.
6. **`no-rooted-action-route`.** Red: `[HttpGet("/all")]` and `[Route("~/all")]` under a class `[Route]`, and under a
   `[Route]` inherited from a base controller. Not reported: `"all"`, a rooted template with no class-level template,
   a class-level `"/api"`, `MapGet("/all")`. Green: pattern, row (Symbol), message, fixtures, counts +1.
7. **`http-verb-attribute`.** Red: a public action with no attribute, with only `[Route("x")]`; in a class with
   `[ApiController]`, a base with it, and `[assembly: ApiController]`. Not reported: `[HttpGet]`, `[AcceptVerbs]`,
   `[NonAction]`, static, override, private, a controller without `[ApiController]`. Green: pattern, row (Symbol),
   message, fixtures, counts +1.
8. **`client-evaluated-default`.** Red: `HasDefaultValue(DateTime.UtcNow)`, `(DateTimeOffset.Now)`, `(Guid.NewGuid())`,
   `(DateTime.UtcNow.Date)`, an unresolved `HasDefaultValue(Guid.NewGuid())`. Not reported: `0`, `"x"`, `Status.New`,
   `new DateTime(2020, 1, 1)`, `Guid.Empty`, `string.Empty`, `TimeSpan.Zero`, `HasDefaultValueSql(...)`, a generated
   model snapshot. Green: pattern, row (Symbol), message, fixtures (EF stubs extended with `PropertyBuilder<T>` and
   `RelationalPropertyBuilderExtensions`), counts +1.
9. **`migration-narrow-column`.** Red: `maxLength: 10, oldMaxLength: 50`; `maxLength: 10` with `oldType:
   "nvarchar(max)"`; `type: "int", oldType: "bigint"`; `precision: 10, oldPrecision: 18`; `AlterColumn<int>` with
   `oldClrType: typeof(long)`; the detail names the column. Not reported: a widening, the same call with a `Sql(...)`
   before it, the call in `Down`, a non-constant argument, a generated file. Green: pattern, row (Syntax), message,
   fixtures (stubs for `Migration` and `MigrationBuilder`), counts +1.
10. **`required-value-input`.** Red: `int`, `bool`, enum and `DateTime` properties of a `[FromBody]` model; a positional
    record parameter; a nested model's property and a `List<Line>` element's; a `[FromBody]` minimal-API lambda
    parameter; a model and controller in two files of one compilation. Not reported: `int?`, `required int`,
    `[JsonRequired]`, `[BindRequired]`, `[JsonIgnore]`, a get-only property, a `string` property, a `[FromServices]`
    parameter, an unattributed minimal-API parameter, a type never used as input, a type outside `ReportableTrees`.
    Green: pattern, row (Compilation class), message, fixtures, counts +1.
11. **Real reference pack, self-scan and docs.** One `[AspNetPackFact]` test compiles a controller, a request model
    and a `Program.cs` with `MapGet` against `SharedFrameworks.AspNetCore()` and expects one Finding from each of
    `model-binding`, `no-backslash-route`, `no-rooted-action-route`, `http-verb-attribute` and `required-value-input`.
    `./run .` and record the count (expected 0); README counts +9 (Symbol +6, Syntax +2, Compilation +1); the nine
    section headings in `01-placeholders/aspnet-ef.md` get "- revived by plan 29"; plans index row; plan done.
