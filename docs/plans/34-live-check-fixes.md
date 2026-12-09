# Plan 34: Live Check fixes

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 33 (chain order: 21 → 33 → 34 → 22); 03 (the taint sinks `sql-injection`
gains one); 12 (`QuietPatterns.IsAzureFunctionMember`, the Azure Function scope `reuse-client` already uses); 15
(`WeakHashPattern`, the model for a symbol-based `robust-cipher`, and its D4: `robust-cipher` without MD5)

## Progress

- **Step 1, `sql-injection`: `SqlQueryRaw`:** the facade sink is `ExecuteSqlRaw*|SqlQueryRaw`, with the same
  `Facade` name fallback. `EfCoreStubs` gained `DatabaseFacade`, `DbContext.Database` and both relational extension
  classes; `EfRawSqlSinkTests` covers every EF sink (string methods reported, `FormattableString` methods and a
  parameterized `SqlQueryRaw` not), and `UnresolvedSinkTests` the fallback for `ExecuteSqlRaw` and `SqlQueryRaw`.
  Self-scan 0.
- **Step 2, ADR 0008 wording:** the `no-inline-suppression` sentence now says `[SuppressMessage]` hides no Finding and
  `#pragma warning disable` hides the compiler-derived ones, as in design 2.
- **Step 3, `float-equality`: NaN:** an `==`/`!=` on `float`/`double` with a constant-NaN operand
  (`GetConstantValue`: `double.NaN`, `float.NaN`, `0.0 / 0.0`, a named `const`) gets the NaN message and
  `double.IsNaN(x)`/`!double.IsNaN(x)`/`float.IsNaN(x)`; no replacement when both sides are constant. Other
  comparisons keep the tolerance detail. The handler was split (`FloatOperandType`, `ReportFloatComparison`,
  `IsNanCall`) after the self-scan's complexity Findings on the first version. Self-scan 0.
- **Step 4, `no-blocking-async-function`:** reported only where `QuietPatterns.IsAzureFunctionMember` holds:
  `Wait`/`WaitAll`/`WaitAny` resolved on `System.Threading.Tasks.Task` (or a derived type) and the `Result` property
  of `Task<T>`, by symbol. A helper in the Function class counts; a plain class, `GetAwaiter().GetResult()`, a user
  `Wait`/`Result` and `SemaphoreSlim.Wait` do not. New message; `ReportCallsOnReceiver` removed; the bad fixture
  stubs `FunctionAttribute`, the good one is the same `task.Wait()` in a plain class. Self-scan 0.
- **Step 5, `robust-cipher`:** `WeakCipherPattern` reports `Create` on `DES`, `TripleDES`, `RC2` or a derived type,
  `new` of a derived type, and `SymmetricAlgorithm.Create`/`CryptoConfig.CreateFromName` with a constant name for
  one of them; not `Aes`, `AesGcm`, `MD5`, a variable name or a user `DES`. Addition to the design: the self-scan's
  `identical-method` on the two `Apply` bodies led to `Queries/CryptoFactories.cs` (the call-and-creation walk and
  the constant-name test), which `WeakHashPattern` now uses too. `StylePatterns.CipherCreate`, `CreatesWeakCipher`
  and their constants are gone; the MD5 test moved to `WeakCipherPatternTests`. New message. Self-scan 0.
- **Step 6, `restrict-cors`:** `CorsPattern` (`Row.Handle`, Symbol) resolves `CorsPolicyBuilder` and reports
  `AllowAnyOrigin()`, `WithOrigins`/`new CorsPolicyBuilder` with `"*"` as the only origin (also as a one-element
  array or collection expression), and `SetIsOriginAllowed` with an always-true lambda or anonymous method.
  `AllowCredentials()` in the same chain, or on the same local or parameter in the same function body, switches to
  the throws or the credentials message (`ReportCustom`, no suppression route). The row left `NameOnlyAllowlist`;
  the fixture's stub already had what it needs. New base message. Self-scan 0 after splitting `Apply`.
- **Step 7, `prefer-nameof`:** `Queries/ParamNameArguments.cs` gives the sites (`Literals`: a string literal whose
  `IArgumentOperation` binds to `paramName` of a constructor or static method of `ArgumentException` or a derived
  type) and `InScope` (name and written form of every parameter walking out to the type, `value` in
  set/init/add/remove accessors, primary-constructor parameters). `PreferNameofPattern` reports a site literal naming
  one, replacement `nameof(...)` as written (`nameof(@class)`). The row moved to `SymbolEngine` (Symbol class); the
  any-literal rule (`Patterns.PreferNameof`, `MatchesEnclosingParameter`) is gone. Keys, labels, a message argument,
  a dotted name and a name of no parameter are not reported. The fixture's bad case is now a constructor. New
  message. Self-scan 0.
- **Step 8, self-scan and docs:** `./run .` gives 0 Findings. README counts 345 (Syntax 161, Symbol 117). Plan 24b's
  D8 already read as planned (written so at the split). Plans 22 (ADR step), 28 (`argument-exception-name` reuses
  `ParamNameArguments`), 29, 30, 31 (Current state, D6) and 32 describe the fixed rows.

## Goal

Seven live Checks report the wrong thing, give the wrong advice, or miss shapes their message promises. They were
found while drafting the revival plans 22-32, and each of those drafts either leans on one of them or noted the
mismatch as a follow-up. This plan fixes them before the revivals land, one step each, smallest first:

1. **`sql-injection`** has no `SqlQueryRaw` sink, the one EF Core raw-SQL method it misses.
2. **ADR 0008** implies `[SuppressMessage]` hides qlcheck Findings. It does not; `#pragma warning disable` does.
3. **`float-equality`** tells `x == double.NaN` to "compare with a tolerance". That comparison is always false; the
   fix is `double.IsNaN(x)`.
4. **`no-blocking-async-function`** says "in Azure Functions" but reports every `Task.Wait()` anywhere, and misses
   `.Result`, the commonest blocking form, even inside a Function.
5. **`robust-cipher`** matches `DES.Create()` and `RC2.Create()` by text, missing `TripleDES`, `new
   DESCryptoServiceProvider()` and the other ways to get the same ciphers.
6. **`restrict-cors`** is a name-only `Row.Invoke` on `AllowAnyOrigin`: it reports any type's `AllowAnyOrigin()`,
   and misses `WithOrigins("*")` and `SetIsOriginAllowed(_ => true)`, the last being the dangerous one with
   `AllowCredentials()`.
7. **`prefer-nameof`** looks only inside a `MethodDeclaration`, so constructors, lambdas, local functions, operators,
   indexers and setters are missed. Worse, it reports **any** string literal equal to a parameter name, so nearly all
   its Findings are dictionary keys and JSON property names, not parameter names (Current state, 7).

```csharp
db.Database.SqlQueryRaw<int>("SELECT Id FROM T WHERE N = '" + name + "'");   // 1: not reported today
if (ratio == double.NaN) { }                       // 3: reported, with "use a tolerance"
void Report(Task t) => t.Wait();                   // 4: reported in any class, "in Azure Functions"
var c = TripleDES.Create();                        // 5: not reported
p.SetIsOriginAllowed(_ => true).AllowCredentials() // 6: not reported; widget.AllowAnyOrigin() is
json.TryGetProperty("email", out var e)            // 7: reported in `Find(string email)`
```

Acceptance:
- Red-first tests for each reported and skipped shape below; bad and good fixtures that compile for every row whose
  fixture changes (`no-blocking-async-function`, `restrict-cors`, `robust-cipher`, `prefer-nameof`).
- No catalog count changes (345, enabled 344). README class counts change only because `prefer-nameof` moves from the
  Syntax to the Symbol class (D7): Syntax 161, Symbol 117.
- `restrict-cors` leaves `NameOnlyAllowlist` (`CatalogTests.cs:56-68`), which shrinks to nine.
- Self-scan recorded (expected 0: qlcheck has no `Task.Wait`/`.Result`, CORS, cipher, EF Core or NaN code, and no
  `paramName` literal; checked with `rg`).
- The draft plans that describe these rows are brought in line (step 8).

## Current state

Each bug was reproduced on 2026-12-08 with the current build (`--check <id>` on a scratch `net10.0` web project that
references EF Core Relational 10.0.0), unless noted.

### 1. `sql-injection` and the EF Core raw-SQL family

- Sinks: `TaintEngine.cs:205-218`. EF Core has `FromSqlRaw` (`:212`, on `RelationalQueryableExtensions`) and
  `ExecuteSqlRaw*` (`:213`, on `RelationalDatabaseFacadeExtensions`, so `ExecuteSqlRawAsync` too), each with a name
  fallback for an unrestored package (`.Unresolved("Set")`, `.Unresolved("Facade")`; `Sink.cs:66-78`).
- The family, from the EF Core Relational 10.0.0 XML docs: string-taking `FromSqlRaw(DbSet<T>, string sql, params
  object[])`, `ExecuteSqlRaw` (2 overloads), `ExecuteSqlRawAsync` (3) and `SqlQueryRaw<T>(DatabaseFacade, string sql,
  params object[])`, all with the SQL in a parameter named `sql`; `FormattableString`-taking `FromSql`,
  `FromSqlInterpolated`, `ExecuteSql`, `ExecuteSqlAsync`, `ExecuteSqlInterpolated(Async)` and `SqlQuery<T>`. A
  `FormattableString` method turns each `{value}` into a `DbParameter`, and a plain `string` does not convert to
  `FormattableString`, so those are not sinks (plan 03 says so for `FromSql`/`ExecuteSql`). EF Core 8.0.8's
  Relational package has `SqlQueryRaw` too.
- Reproduced: `FromSqlRaw` and `ExecuteSqlRaw` with a concatenated parameter are reported; `SqlQueryRaw<int>` with
  the same SQL is not; `SqlQuery<int>($"...{name}")` is rightly not. Without the package restored,
  `facade.ExecuteSqlRaw(...)` on a `DatabaseFacade` parameter is reported through the fallback and
  `facade.SqlQueryRaw<int>(...)` is not.
- No test covers any EF sink (`rg FromSqlRaw tests` finds nothing). `EfCoreStubs.cs` has `DbContext`, `DbSet<T>` and
  `EntityFrameworkQueryableExtensions`, not the relational extension classes.
- The hint ("Pass it as a `DbParameter` ...") fits `SqlQueryRaw`, which takes parameters like the others.

### 2. ADR 0008 and `[SuppressMessage]`

- `docs/adr/0008-suppression-comments.md:11-14` contrasts the dated comment with `no-inline-suppression`, "a planned
  Check ... that would forbid permanently silencing a Check via `[SuppressMessage]`", which reads as if
  `[SuppressMessage]` silences a qlcheck Check.
- qlcheck reads neither `[SuppressMessage]` nor `<NoWarn>` nor `.editorconfig` severities: the only diagnostic
  option it sets is `CS8019` to `Warn` (`CSharpCompilations.cs:70-76`), and nothing in `src/` mentions the others.
  The compiler-derived rows read `Compilation.GetDiagnostics()` (`CompilationContext.cs:25`), which drops
  pragma-suppressed warnings.
- Checked in a scratch project (SDK 11.0.100): `[SuppressMessage("Compiler", "CS8602")]` (short and long id forms) on
  a method leaves `CS8602` in `dotnet build` **and** in qlcheck's `null-dereference`; `#pragma warning disable CS8602`
  removes it from both; `#pragma warning disable CS8019` around a `using` hides its `unused-using` Finding.
- So `#pragma warning disable` hides the Findings qlcheck takes from compiler diagnostics: the nine nullable ids
  (`CS8618`, `CS8602`, `CS8605`, `CS8670`, `CS8604`, `CS8600`, `CS8601`, `CS8625`, `CS8603`;
  `CompilationEngine.cs:15-43`) and `CS8019` (`unused-using`). `[SuppressMessage]` hides none.
- Draft plan 22 found the same (its Current state, `no-inline-suppression`) and planned the ADR correction in its step
  14, together with "the Check exists" once it is revived.

### 3. `float-equality` on `NaN`

- `EqualityPatterns.cs:19-32`: any `==`/`!=` whose operator takes `float` or `double` is reported with the detail
  "Compare the difference with a tolerance instead." Reproduced: `x == double.NaN`, `x != double.NaN` and
  `x == float.NaN` each get that advice. A NaN comparison is always false (`!=` always true), so a tolerance cannot
  help; `double.IsNaN(x)` is the fix. `x is double.NaN` works (a constant pattern uses `Equals` semantics) and is not
  an `==`, so it is not reported.
- Plan 24b revives `no-nan-compare` (design 3: `==`, `!=`, `<`, `<=`, `>`, `>=` with a `NaN` operand) and its D8
  has `float-equality` stop reporting NaN comparisons when that row lands.

### 4. `no-blocking-async-function`

- `SymbolEngine.cs:49` → `SymbolPatterns.NoBlockingAsyncFunction` (`SymbolPatterns.cs:409-410`) →
  `ReportCallsOnReceiver` (`:115-126`): any `x.Wait(...)` whose receiver type derives from a type **named** `Task`,
  anywhere. Nothing checks for Azure Functions, though the message (`checks.json:511-512`) says "in Azure Functions".
  Reproduced: `t.Wait()` in a plain class is reported. `ReportCallsOnReceiver` has no other caller.
- It never reports `.Result` or `Task.WaitAll`/`WaitAny`, so a Function that blocks with `.Result` gets no Finding.
- Azure Function scope already exists: `QuietPatterns.IsAzureFunctionMember` (`QuietPatterns.cs:518-522`, a member
  of a class with a `[Function]` or `[FunctionName]` attribute anywhere in it), used by `reuse-client`
  (`SymbolPatterns.cs:422`) and `azure-function-logs-failure` (`LogPatterns.cs:274`). `AzureFunctionPattern.cs`
  judges entry-point methods only, for `azure-function-error-handling`.
- Live blocking-wait Checks: `no-blocking-async` (`SymbolPatterns.cs:402-403`) reports every `TaskAwaiter.GetResult()`
  anywhere; qlcheck's two uses carry dated suppressions (`CoverageRunner.cs:280-282`). Plan 03's lock rows track
  `SemaphoreSlim.Wait`, which is not a `Task`.
- Draft plan 31 adds `prefer-awaitable` (`.Result`/`.Wait()` on a `Task` in an async function). Its D6 notes that a
  `.Wait()` in an async method would get both Findings, recommends accepting that, and records this row's
  message/scope mismatch as a follow-up: this plan.
- Tests: `SymbolPatternsTests.cs:437-450`; fixture `fixtures.json:622-625` (bad: `task.Wait()` in a plain class).

### 5. `robust-cipher`

- `SymbolEngine.cs:103` → `StylePatterns.CipherCreate` (`StylePatterns.cs:203-204`) → `CreatesWeakCipher` (`:803-804`):
  an invocation whose text is `Create` on a receiver written `DES` or `RC2` (`:33-37`). No symbol is read, so a user
  type named `DES` counts and an alias or a fully qualified `System.Security.Cryptography.DES.Create()` may not.
- Plan 15 (D4) dropped `MD5`, a hash, which `no-weak-hash` (`WeakHashPattern.cs`) now reports by symbol: `Create` and
  the static hash methods on the type or a derived one, `new` of a derived type, and `HashAlgorithm.Create(name)` /
  `CryptoConfig.CreateFromName(name)` with a constant name.
- Reproduced: `DES.Create()` and `RC2.Create()` are reported; `TripleDES.Create()`, `new DESCryptoServiceProvider()`,
  `new TripleDESCryptoServiceProvider()` and `new RC2CryptoServiceProvider()` are not.
- Reflection on .NET 10: the types derived from `DES`, `TripleDES` and `RC2` are `DESCryptoServiceProvider`,
  `TripleDESCng`, `TripleDESCryptoServiceProvider` and `RC2CryptoServiceProvider`. Each base has `Create()` and an
  obsolete `Create(string)`. `CryptoConfig.CreateFromName` and `SymmetricAlgorithm.Create` map `DES`, `3DES`,
  `TripleDES`, `Triple DES`, `RC2` and the `System.Security.Cryptography.*` full names of the three bases and three
  `CryptoServiceProvider` types to these ciphers.
- Draft plan 32's `secure-cipher-mode` (ECB) overlaps on a DES object in ECB mode; it accepts both Findings.

### 6. `restrict-cors`

- `SymbolEngine.cs:101`: `Row.Invoke("restrict-cors", CheckClass.Symbol, "AllowAnyOrigin")`, a name match
  (`InvokeMatch.cs`). It is on plan 01's G2 `NameOnlyAllowlist` (`CatalogTests.cs:56-68`) as "WORKS"
  (`01-placeholder-triage.md:126`). Reproduced: `widget.AllowAnyOrigin()` on a user type is reported;
  `WithOrigins("*")` and `SetIsOriginAllowed(_ => true).AllowCredentials()` are not.
- ASP.NET Core 10 behaviour, run in a scratch console app against `CorsPolicyBuilder` and `CorsService`:
  - `AllowAnyOrigin()`, `WithOrigins("*")` and `new CorsPolicyBuilder("*")` all build a policy with
    `AllowAnyOrigin == true` (`Access-Control-Allow-Origin: *`).
  - `"*"` among other origins (`WithOrigins("https://a.com", "*")`) allows nothing extra: `AllowAnyOrigin` is false and
    `CorsService` rejects other origins.
  - `AllowAnyOrigin()` or `WithOrigins("*")` with `AllowCredentials()` throws `InvalidOperationException` ("The CORS
    protocol does not allow specifying a wildcard (any) origin and credentials at the same time") when the policy is
    built; `CorsOptions.AddPolicy(name, configure)` builds it at once.
  - `SetIsOriginAllowed(_ => true).AllowCredentials()` builds fine and echoes every origin back with credentials
    allowed: any website can call the app with the user's cookies and read the response. This is the dangerous shape,
    and today it gets no Finding.
- Draft plan 30 mentions this row only as a neighbour (its Current state); no draft changes it.

### 7. `prefer-nameof`

- `SyntaxEngine.cs:136` → `Patterns.PreferNameof` (`Patterns.cs:306-315`) → `MatchesEnclosingParameter`
  (`:606-623`): a string literal whose text equals a parameter of the nearest enclosing `MethodDeclaration`. So a
  literal naming a constructor, operator, indexer, lambda, local-function or primary-constructor parameter, or a
  setter's `value`, is missed. Reproduced: in one file with each of these and a `throw new
  ArgumentNullException("...")`, only the method's is reported.
- **The bug is larger than the scope.** The literal can be anywhere in the method, used for anything. On three other
  C# repositories on this machine, `--check prefer-nameof` gives 252, 15 and 2 Findings; a syntax probe over the same
  files finds none of them in an argument-exception `paramName` position. They are JSON property names
  (`TryGetProperty("email", ...)`), dictionary keys (`["code"]`), tuple labels (`("seed", seed)`) and display text
  (`on ? "on" : "off"`) that happen to equal a parameter's name. Widening the scope alone (the probe's count) turns
  252 into 275. On qlcheck itself, a primary-constructor scope would add 4, all XML element names in
  `ProjectSettings.cs:27-55` (`SdkName = "Sdk"` in a record with a positional `Sdk`).
- No unit test exists; the fixture (`fixtures.json:1232-1235`) has `new ArgumentNullException("value")` in a method.
- `nameof` of the parameter compiles in every scope above (checked: a primary-constructor parameter in a field
  initializer, `value` in a setter and an event accessor, an indexer parameter, an outer parameter inside a `static`
  local function and a `static` lambda).
- Draft plan 28 revives `argument-exception-name`: a `paramName` literal of an `ArgumentException`-family constructor
  or static method (its D4) that names **no** parameter in scope, with the same scope list as above. Its Current state
  notes the scope gap here and leaves it.

## Design

### 1. `sql-injection`: `SqlQueryRaw`

`ExecuteSqlRaw*` becomes `ExecuteSqlRaw*|SqlQueryRaw` in the `RelationalDatabaseFacadeExtensions` sink (`Sink.Call`
takes `|` alternatives; same parameter `sql`, same `.Unresolved("Facade")` fallback). The `FormattableString` methods
stay non-sinks. Legacy APIs stay out (D6). Hint unchanged. `EfCoreStubs` gains `Infrastructure.DatabaseFacade`,
`DbContext.Database`, and the two relational extension classes with the string and `FormattableString` methods, so
each EF sink gets a test.

### 2. ADR 0008 wording

Lines 11-14 become:

> This differs from `no-inline-suppression`, a planned Check (not present today: its placeholder row was removed by
> plan 01) that would report `[SuppressMessage]` attributes and `#pragma warning disable` directives. Neither is a
> qlcheck suppression. qlcheck does not read `[SuppressMessage]`, and the compiler ignores it for its own warnings, so
> it never hides a Finding; it silences only the project's analyzers. A `#pragma warning disable` does hide the
> Findings qlcheck takes from compiler diagnostics (the nine nullable ids behind `null-dereference` and its siblings,
> and `CS8019` behind `unused-using`), with no date and no review. A dated comment is the only way qlcheck itself
> silences a Finding, and it expires.

"Planned" stays: plan 22 changes it when it revives the Check.

### 3. `float-equality`: NaN

An `==`/`!=` whose operator takes `float` or `double` and where one operand has a constant value that is NaN
(`Model.GetConstantValue`, so `double.NaN`, `float.NaN`, `0.0 / 0.0` and a user `const double Missing =
double.NaN` all count) is reported with its own message (`ReportCustom`, see Messages) instead of the tolerance
detail (D8). Replacement: `double.IsNaN(x)` for `==` and `!double.IsNaN(x)` for `!=`, with `float.IsNaN` when the
operator takes `float` and `x` the other operand's text; none when both operands are constant. Other comparisons are
unchanged. Relational operators (`x < double.NaN`) stay unreported until plan 24b's `no-nan-compare`.

### 4. `no-blocking-async-function`: Azure Functions only, every blocking wait

Reported only inside a class `QuietPatterns.IsAzureFunctionMember` accepts (D1), resolved by symbol (D2):
- `Wait` (any overload) on `System.Threading.Tasks.Task` or a derived type;
- the `Result` property of `System.Threading.Tasks.Task<TResult>`;
- `Task.WaitAll` and `Task.WaitAny`.

Not reported: `GetAwaiter().GetResult()` (live `no-blocking-async`, everywhere), a user type's `Wait` or `Result`,
`SemaphoreSlim.Wait`, and any of the above outside a Function class. Finding on the invocation or the `.Result`
member access; no replacement (making the member `async` changes its signature). `ReportCallsOnReceiver` is removed
with its only caller. A `.Wait()` or `.Result` in an async member of a Function class will also get plan 31's
`prefer-awaitable`; both ask for `await` (plan 31, D6).

### 5. `robust-cipher`: by symbol

`WeakCipherPattern`, modelled on `WeakHashPattern`. Reported, by symbol in `System.Security.Cryptography` (D5):
- `Create` (either overload) on `DES`, `TripleDES` or `RC2`, or on a type derived from them;
- `new` of a type derived from them (`DESCryptoServiceProvider`, `TripleDESCryptoServiceProvider`, `TripleDESCng`,
  `RC2CryptoServiceProvider`);
- `SymmetricAlgorithm.Create(name)` and `CryptoConfig.CreateFromName(name)` with a constant `name` that maps to one of
  them (the names in Current state, 5), ignoring case.

Not reported: `Aes`, `AesGcm`, `ChaCha20Poly1305`, `Rijndael`, a user type named `DES`, a non-constant name. Finding
on the call or creation. `StylePatterns.CipherCreate`, `CreatesWeakCipher` and their constants are removed; the
`MD5.Create()` test (`WeakHashPatternTests.cs:58`) moves to the new pattern's tests. The message gains a
dated-suppression route for a protocol that requires 3DES (payment PIN blocks, old devices), as `no-weak-hash` has.

### 6. `restrict-cors`: a real predicate

`CorsPattern`, a `Row.Handle` (Symbol class), so the row leaves `NameOnlyAllowlist`. Reported, by symbol on
`Microsoft.AspNetCore.Cors.Infrastructure.CorsPolicyBuilder`:
- `AllowAnyOrigin()`;
- `WithOrigins(...)` and `new CorsPolicyBuilder(...)` whose only origin is the constant `"*"` (one argument, or a
  one-element array or collection expression passed as the `params` array). `"*"` among other origins does nothing
  and is not reported;
- `SetIsOriginAllowed(f)` where `f` is a lambda or anonymous method whose body is the constant `true` (an expression
  body, or a block that is one `return true;`).

**Credentials:** when `AllowCredentials()` is called on the same builder (the same fluent chain, in either order, or a
call on the same parameter or local in the same function body), the Finding gets a stronger message: for the first
two shapes, that ASP.NET Core throws when the policy is built; for `SetIsOriginAllowed`, that any website can act as
the signed-in user. Neither offers the suppression route. Without credentials, the message is a judgment call (D3):
a public API with no cookies may allow any origin.

Not reported (D4): origins read from configuration, `CorsPolicy.Origins.Add("*")`, and `Access-Control-Allow-Origin`
headers written by hand. Finding on the reported call or creation, as today; no replacement.

### 7. `prefer-nameof`: parameter-name arguments, in every scope

`PreferNameofPattern`, moved to `SymbolEngine` as a Symbol row (it resolves the called member), over a shared
`Queries/ParamNameArguments.cs` that plan 28's `argument-exception-name` reuses:
- **Sites** (D7): an argument bound to a parameter named `paramName` of a constructor or static method declared on
  `System.ArgumentException` or a derived type (`new ArgumentNullException("x")`, `new ArgumentException(message,
  "x")`, `ArgumentNullException.ThrowIfNull(arg, "x")`, `ArgumentOutOfRangeException.ThrowIfNegative(n, "x")`), the
  same sites as plan 28's D4. Named and positional arguments both count.
- **Parameters in scope:** walking out from the literal, the parameters of every enclosing method, constructor,
  operator, conversion operator, local function, lambda and anonymous method; an enclosing indexer's parameters;
  `value` in a `set`, `init`, `add` or `remove` accessor; and the enclosing type's primary-constructor parameters. The
  walk stops at the type declaration.
- **Reported:** a string literal at a site whose text equals a parameter in scope (ordinal). A dotted or indexed name
  (`"options.Url"`) is not: `nameof(options.Url)` gives `"Url"`.

Finding on the literal. Replacement: `nameof(x)`, with the parameter's identifier as declared (so `@class` stays
escaped). The old literal-anywhere rule is dropped, which removes the noise in Current state, 7; the row stays on by
default.

### Messages

| Row | Old | New |
|---|---|---|
| `float-equality` (NaN only; the base message and tolerance detail stay for other comparisons) | Floating point numbers should not be tested for equality. Compare the difference with a tolerance instead. | A comparison with `NaN` is always false (`!=` always true), even when the value is `NaN`. Use `double.IsNaN(x)` or `float.IsNaN(x)`. |
| `no-blocking-async-function` | Calls to `async` methods should not be blocking in Azure Functions. | Do not block on a task in an Azure Function: `.Wait()`, `.Result`, `Task.WaitAll` and `Task.WaitAny` hold a worker thread until the task finishes, which starves the Functions host under load. Make the method `async` and `await` the task (`await Task.WhenAll(...)` for several). |
| `robust-cipher` | Cipher algorithms should be robust. | DES, 3DES (`TripleDES`) and RC2 are broken or deprecated ciphers. Use AES: `Aes.Create()`, or `AesGcm` for authenticated encryption. If a protocol or existing data requires this cipher, tell the user; once they confirm, add `// qlcheck-ignore: robust-cipher checked-on:<YYYY-MM-DD>` on this line or the line above. |
| `restrict-cors` | Cross-Origin Resource Sharing (CORS) policy should be restricted to trusted origins. | This CORS policy lets any website call this app from a browser and read the responses. List the trusted origins with `WithOrigins(...)`. If the app is a public API that takes no cookies or other credentials, tell the user; once they confirm, add `// qlcheck-ignore: restrict-cors checked-on:<YYYY-MM-DD>` on this line or the line above. |
| `restrict-cors` (any origin and `AllowCredentials()`) | as above | This CORS policy allows any origin and also `AllowCredentials()`, which ASP.NET Core rejects with an `InvalidOperationException` when the policy is built. List the trusted origins with `WithOrigins(...)`. |
| `restrict-cors` (`SetIsOriginAllowed(_ => true)` and `AllowCredentials()`) | as above | This CORS policy accepts every origin with credentials: any website can send requests with the user's cookies and read the responses. List the trusted origins with `WithOrigins(...)`. |
| `prefer-nameof` | `nameof` should be used. | This string names a parameter. Use `nameof(...)`, which the compiler checks and a rename updates. |

`sql-injection` is unchanged.

## Decisions

Agreed with the recommendation (user, 2026-12-08):

- **D1. `no-blocking-async-function`: narrow or reword.** Recommended: narrow it to members of Azure Function classes
  (`IsAzureFunctionMember`, as `reuse-client`), which is what its id and message say. A helper method in the
  Function class blocks the same host thread, so the class is the scope, not the entry method. Outside Functions,
  plan 31's `prefer-awaitable` covers blocking in async code; blocking in sync code (`Main`, a sync CLI) is often
  unavoidable and stays unreported, as `.Result` already is. Alternatives: reword the message to "anywhere" and keep
  the reach (the id still says "function", it duplicates `prefer-awaitable` everywhere, and it reports sync code with
  no async caller to unblock); or entry-point methods only (`AzureFunctionPattern.IsEntryPoint`), which misses helpers.
- **D2. Which blocking shapes.** Recommended: `Task.Wait`, `Task<T>.Result`, `Task.WaitAll` and `Task.WaitAny`, by
  symbol; `GetAwaiter().GetResult()` stays with `no-blocking-async`, which already reports it everywhere.
  Alternatives: `.Wait()` only (keeps the change minimal but leaves the commonest form, `.Result`, unreported in a
  Function); or `GetAwaiter().GetResult()` too, which gives two Findings for one call in a Function.
- **D3. `restrict-cors`: `AllowAnyOrigin()` without credentials.** Recommended: still reported, as a judgment call
  whose message offers the dated suppression for a public, cookie-less API (the `no-weak-hash` precedent). Most
  apps that allow any origin did not decide to. Alternative: report only the credentials shapes, which are always
  wrong, and leave any-origin policies alone.
- **D4. `restrict-cors` reach.** Recommended: the `CorsPolicyBuilder` API only (`AllowAnyOrigin`, a lone `"*"`,
  `SetIsOriginAllowed` returning `true`). Alternatives: also `CorsPolicy.Origins.Add("*")` (rare), and hand-written
  `Access-Control-Allow-Origin: *` headers (`Response.Headers.AccessControlAllowOrigin = "*"`, the indexer, `Append`),
  a real shape in custom middleware but a different API; a follow-up if wanted. Done by
  [plan 37](37-security-follow-ups.md) (D4 to D7): `*` and an echoed `Origin` written by hand, and `CorsPolicy` built
  by hand.
- **D5. `robust-cipher` scope.** Recommended: DES, TripleDES and RC2, including the name-based factories, as
  `no-weak-hash` does for hashes. NIST disallows 3DES for encryption after 2023 (SP 800-131A Rev. 2), and its
  64-bit block is open to Sweet32. Alternatives: DES and RC2 only, as today (3DES still appears in payment
  protocols; the message's suppression route covers them); or also `Rijndael`/`RijndaelManaged` (obsolete, but with
  a 128-bit block it is AES, not weak).
- **D6. `sql-injection`: legacy EF APIs.** Recommended: EF Core's current raw-SQL methods only; this plan adds
  `SqlQueryRaw`. Alternatives: also EF6 (`System.Data.Entity.Database.SqlQuery`/`ExecuteSqlCommand(Async)`,
  `DbSet.SqlQuery`) and EF Core 2.x `FromSql(RawSqlString)`/`ExecuteSqlCommand`: cheap rows, but the parameter names
  cannot be checked against a restored package here, and both are .NET Framework-era.
- **D7. `prefer-nameof`: which literals.** Recommended: only `paramName` arguments of the `ArgumentException`
  family, the sites plan 28's `argument-exception-name` reads, so the two rows split one site by "names a parameter"
  and "names none". The current any-literal rule reports keys and labels that merely equal a parameter name (Current
  state, 7), and widening the scope as the bug report asks would add more of them. This makes the row Symbol class
  (README: Syntax 161, Symbol 117). Alternatives: keep any literal and only widen the scope (more noise); or also the
  `parameterName` of `[NotNullIfNotNull]` and `[CallerArgumentExpression]` (C# 11 allows `nameof` of a parameter
  there; rare in application code, and plan 28 would have to read them too).
- **D8. `float-equality` and NaN until `no-nan-compare` lands.** Recommended: report NaN comparisons with the right
  message and an `IsNaN` replacement now; plan 24b then moves this branch to `no-nan-compare` unchanged, and
  `float-equality` skips NaN operands from then on. A NaN comparison is a real bug (the branch never runs), so it
  should not go unreported between plans. Alternative: `float-equality` stops reporting NaN comparisons now, and
  nothing reports them until plan 24b.

## Implementation steps (one commit each, test-first)

1. **`sql-injection`: `SqlQueryRaw`.** Red: a tainted parameter concatenated into `FromSqlRaw`, `ExecuteSqlRaw`,
   `ExecuteSqlRawAsync` and `SqlQueryRaw<int>` is reported, each naming its method; `FromSql`, `ExecuteSql`,
   `ExecuteSqlInterpolated` and `SqlQuery<int>` with an interpolated string, and `SqlQueryRaw` with a constant, are
   not; an unresolved `facade.SqlQueryRaw<int>("..." + id)` on a `DatabaseFacade` matches by name
   (`UnresolvedSinkTests`). Green: the sink alternative; `EfCoreStubs` gains `DatabaseFacade`, `DbContext.Database`
   and the two relational extension classes.
2. **ADR 0008 wording.** Docs only: lines 11-14 replaced with the text in design 2.
3. **`float-equality`: NaN.** Red: `x == double.NaN` (replacement `double.IsNaN(x)`), `x != double.NaN`
   (`!double.IsNaN(x)`), `f == float.NaN` (`float.IsNaN(f)`), `x == Missing` with `const double Missing =
   double.NaN`, `double.NaN == x`, each with the NaN message; `x == 0.5` keeps the tolerance detail; `double.NaN ==
   double.NaN` has no replacement; `x is double.NaN` and `x < double.NaN` are not reported. Green: the NaN branch
   in `EqualityPatterns.FloatEquality`.
4. **`no-blocking-async-function`.** Red, inside a class with a `[Function("Run")]` method: `t.Wait()`,
   `t.Wait(1000)`, `t.Result` on a `Task<int>`, `Task.WaitAll(a, b)`, `Task.WaitAny(a, b)`, in the entry method and
   in a private helper; the same with `[FunctionName]`. Not reported: `t.Wait()` and `t.Result` in a plain class,
   `t.GetAwaiter().GetResult()` in a Function class, a user `Timer.Wait()` and a user type's `Result`,
   `SemaphoreSlim.Wait()`. Green: the handler, message; `ReportCallsOnReceiver` removed; the bad fixture gets a
   stubbed `FunctionAttribute` so it compiles, and the good fixture is the same `task.Wait()` in a plain class.
5. **`robust-cipher`.** Red: `DES.Create()`, `TripleDES.Create()`, `RC2.Create()`, `DES.Create("DES")`,
   `DESCryptoServiceProvider.Create()`, `new DESCryptoServiceProvider()`, `new TripleDESCryptoServiceProvider()`,
   `new RC2CryptoServiceProvider()`, `SymmetricAlgorithm.Create("3DES")`, `CryptoConfig.CreateFromName("triple
   des")`, `System.Security.Cryptography.DES.Create()` written in full. Not: `Aes.Create()`, `new AesGcm(key, 16)`,
   `MD5.Create()`, `SymmetricAlgorithm.Create("AES")`, a name from a variable, a user class `DES` with a `Create`
   method. Green: `WeakCipherPattern`, the row's handler, message; the `StylePatterns` code removed and its test moved.
6. **`restrict-cors`.** Red: `AllowAnyOrigin()`, `WithOrigins("*")`, `WithOrigins(new[] { "*" })`,
   `new CorsPolicyBuilder("*")`, `SetIsOriginAllowed(_ => true)` and `SetIsOriginAllowed(delegate { return true; })`
   with the base message; `AllowAnyOrigin().AllowCredentials()`, `AllowCredentials().WithOrigins("*")` and
   `p.AllowAnyOrigin(); p.AllowCredentials();` in one lambda with the throws message;
   `SetIsOriginAllowed(_ => true).AllowCredentials()` with the credentials message. Not: a user type's
   `AllowAnyOrigin()`, `WithOrigins("https://a.com")`, `WithOrigins("https://a.com", "*")`, `WithOrigins(fromConfig)`,
   `SetIsOriginAllowed(origin => allowed.Contains(origin))`. Green: `CorsPattern`, `Row.Handle`, messages; fixture
   stub gains `SetIsOriginAllowed` and `AllowCredentials`; `restrict-cors` leaves `NameOnlyAllowlist`.
7. **`prefer-nameof`.** Red: `new ArgumentNullException("x")` for a parameter of a method, constructor, operator,
   indexer, local function, lambda, anonymous method and primary constructor (in a field initializer), `"value"` in
   a setter and an `add` accessor; `new ArgumentException("bad", "x")`, `new ArgumentException("bad", paramName:
   "x")`, `ArgumentNullException.ThrowIfNull(x, "x")`; a user exception derived from `ArgumentException`; replacement
   `nameof(x)`, and `nameof(@class)` for a parameter `@class`. Not reported: `TryGetProperty("email", out _)`,
   `dict["code"]` and `("seed", seed)` in a method with those parameters; `new ArgumentNullException("other")`
   naming no parameter (plan 28's row); `new ArgumentException("x")` (a message, not `paramName`);
   `"options.Url"`; `new InvalidOperationException("x")`; `nameof(x)`. Green: `Queries/ParamNameArguments.cs`,
   `PreferNameofPattern`, the row moved to `SymbolEngine` (Symbol class), message; `Patterns.PreferNameof` and
   `MatchesEnclosingParameter` removed; the fixture's bad case moves to a constructor.
8. **Self-scan and docs.** `./run .` (expected 0; record and fix anything found). README class counts (345; Syntax
   161, Symbol 117). Plans index: a row for 34 between 21 and the revival table, and plan 22's "Depends on" becomes
   34. Stale lines in the drafts: plan 22 step 14 keeps only "ADR 0008 says the Check exists"; plan 24b D8 reads
   "`no-nan-compare` takes over `float-equality`'s NaN branch (plan 34) and adds the relational operators" (written
   so at the plan 24 split, 2026-12-08: check it still does); plan 28's
   Current state and design 2 reuse `Queries/ParamNameArguments.cs`; plan 29's and plan 30's Current state, plan
   31's Current state and D6 (overlap only in Azure Function classes), and plan 32's Current state describe the fixed
   rows. Plan done.
