# Plan 37: security follow-ups in C# code

Status: Done 2026-12-09 (agreed 2026-12-09, drafted 2026-12-08) · Depends on: 32 (chain order: the last plan of the revival chain; no code dependency); 30
(`cookie-httponly`/`cookie-secure`, `json-type-name-handling`, `RestrictiveCspPattern`'s header matching, `ObjectSetup`,
and its D11 and D13, which recorded two of these follow-ups); 34 (`CorsPattern` and its D4, the third); 03 and ADR 0013
(the Taint engine and its sink conditions)

## Progress

- **Step 1, `Queries/HeaderWrites.cs`:** `HeaderWrites.Values(ctx, headerName, propertyName)` yields `(Write, Value)`
  (the assignment or the call) for the typed property, the indexer and `Append`/`Add`/`TryAdd` on an
  `IHeaderDictionary`, the key a constant (case ignored) or the `HeaderNames` field; `IsHeaders`, `IsProperty` and
  `IsName` are public for the echo test of step 3. `RestrictiveCspPattern` calls it; its `Values`, `IsHeaders` and
  `IsPolicyName` are gone, `RestrictiveCspPatternTests` unchanged and green. `HeaderWritesTests` (14). Self-scan 0.
- **Step 2, `restrict-cors`: `*` headers (D4, D6):** `CorsHeaderWrites`, called at the end of `CorsPattern.Apply`:
  `Access-Control-Allow-Origin` written as the constant `"*"` gets the base message on the value, or
  `CorsPattern.WildcardCredentialsMessage` when the same function (`ObjectSetup.Function`) writes
  `Access-Control-Allow-Credentials` as a constant `"true"` (case ignored). Base message reworded (json). The stub's
  `IHeaderDictionary` gains the three properties, `HeaderNames` the three fields; `CorsPatternTests.Run` compiles with
  `AspNetCoreStubs.Source`. Self-scan 0.
- **Step 3, `restrict-cors`: echoed origin (D4, D5):** `CorsHeaderWrites` also reports an `Access-Control-Allow-Origin`
  value that is, under parentheses, casts, `!` and `.ToString()`, an `Origin` read (`HeaderWrites.IsRead`, new: the
  property or the indexer by name), directly or through a local initialized from one and not written before the
  header (`LocalFacts.WrittenBetween`), unless the local or an `Origin` read appears in a condition of the function
  (`if`, `?:`, `while`, `do`, `for`, `switch` statement or expression, `when`, `is` pattern, `&&`/`||`) other than as a
  null or empty test. With the credentials header it gets `CorsPattern.CredentialsMessage`, reworded. **Change from
  the design:** `.Length` counts as an empty test beside `.Count` (`Count` is `StringValues`', `Length` the same test on
  the `string` it converts to; the stub's header values are strings). Self-scan 0.
- **Step 4, `restrict-cors`: `CorsPolicy` (D7):** `CorsPolicyObjects`, called from `CorsPattern.Apply`: per
  `CorsPolicy` creation, the `Origins = { ... }` elements plus `local.Origins.Add(...)` on the local it initializes;
  per other receiver (a parameter, a field, a local not initialized by a creation), its `Origins.Add` calls in the
  function, matched by `ObjectSetup.IsSameReceiver` (new, the test `Members(model, receiver, function)` used). `"*"` as
  the only origin gets the base message or, with `SupportsCredentials = true` in `ObjectSetup.Members`,
  `CorsPattern.PolicyThrowsMessage` (new); `IsOriginAllowed` set to a lambda `CorsPattern.AlwaysTrue` accepts (now
  taking the expression) gets the base or the credentials message. `CorsPackTests` compiles the header, echo and
  `CorsPolicy` shapes against the 10.0 reference pack and gets the same five Findings. Self-scan 0.
- **Step 5, cookie flags: the global policy (D8):** `Queries/CookiePolicy.Enforces(compilation, flag)`, cached per
  compilation (`ConditionalWeakTable`), over the non-generated trees (`CSharpCompilations.IsGenerated` and
  `GeneratedFiles`): a call to `CookiePolicyAppBuilderExtensions.UseCookiePolicy` and an unconditional assignment of
  the flag's `Always` to `CookiePolicyOptions.HttpOnly`/`.Secure`, by symbol. `CookieFlagPattern.Apply` returns before
  reporting when the flag is enforced; it asks only when the file writes a cookie, so a compilation without cookie
  code never builds the index. Stubs gain `CookiePolicyOptions`, `HttpOnlyPolicy`, `CookieSecurePolicy`,
  `IApplicationBuilder`, `UseCookiePolicy`, `IServiceCollection` and `AddCookiePolicy`. `CorsPackTests` is renamed
  `SecurityPackTests` and gains a cookie-policy program (`HttpOnly = Always`, `Secure = SameAsRequest`): two
  `cookie-secure` Findings, no `cookie-httponly`; its compile-and-walk loop and `AspNetPackRowsTests`' move to
  `AspNetPack` (the self-scan's `duplicate-code`). **Change from the design:** "not inside an `if`, `?:`, `switch` or
  loop of its function" is read up to the enclosing member, through lambdas: the options are set inside the
  `AddCookiePolicy` lambda, and Bitwarden's Development-only `if` is outside it, so stopping at the lambda would count
  that policy. Self-scan 0.
- **Step 6, `deserialization-injection`: Json.NET (D1 to D3):** two sinks, `JsonConvert.DeserializeObject|PopulateObject`
  (`value`) and `JsonSerializer.Deserialize|Populate` (`reader`), with `.TypeNames()`: `Sink.RequiresTypeNames`,
  `Sink.TypeNamesMatch` (checked beside `BoundMatches` in `TaintFlow.Check`) asking `Queries/JsonTypeNames.AreRead`
  (type from the type argument, a `typeof` as `type`/`objectType`, or `target`'s static type; walk through members,
  base types, arrays and generic arguments; binder traced from `settings` or the receiver, `Create`/`CreateDefault`
  followed). `Sink.MatchesUnresolved` is false for such a sink (red first: the unrestored call matched by
  `JsonConvert` before the guard). The binder test moves to `Queries/JsonBinders.AnyAllowList`, used by
  `JsonTypeNameHandlingPattern` too. Hint extended. Tests: `Dataflow/JsonNetSinkTests` (12 reported, 15 not) over the
  new shared `JsonNetStubs`, which `JsonTypeNameHandlingPatternTests` now uses (its MVC options stub stays inline);
  `UnresolvedSinkTests` gains the unrestored call. **Change from the design:** the trace shared with `RegexCalls` is
  extracted up front as `Queries/ValueTrace.Origin` (conversions, unwritten local initializers, read-only field
  initializers, four steps), not after a self-scan Finding; `RegexCalls.IsUnboundedReceiver` now switches on its
  result. The walk also follows base types (inherited `[JsonProperty]` members are read the same way). Self-scan 0.
- **Step 7, self-scan and docs:** `./run .` 0. README unchanged (444 rows; none added or moved between classes).
  Plan 30's D11 and D13 and plan 34's D4 point here; plans index row names the echo and the binder condition. Plan
  done.

## Goal

Three follow-ups the security plans recorded and left out. Each was checked against the code on 2026-12-08: none is
done.

1. **`deserialization-injection` has no Json.NET sink** (plan 30, D13: "a Taint follow-up"). Its only sink is
   `IFormatter.Deserialize`. Json.NET is safe by default; it creates arbitrary types only where type names are turned
   on. `json-type-name-handling` reports the settings that turn them on; nothing reports the attributes that do
   (`[JsonProperty(TypeNameHandling = ...)]`), which plan 30 left out because the binder lives on the serializer.
2. **`restrict-cors` sees only `CorsPolicyBuilder`** (plan 34, D4: "a follow-up if wanted"). Hand-written
   `Access-Control-Allow-Origin` headers and a `CorsPolicy` built by hand get no Finding, including the dangerous
   shape: the request's `Origin` echoed back with `Access-Control-Allow-Credentials: true`.
3. **`cookie-httponly` and `cookie-secure` ignore the global cookie policy** (plan 30, D11: "a follow-up if the rows
   prove noisy"). With `CookiePolicyOptions.HttpOnly = HttpOnlyPolicy.Always` and `Secure = CookieSecurePolicy.Always`,
   every Finding of both rows is false (Current state, 3).

```csharp
JsonConvert.DeserializeObject<Envelope>(json);   // 1: Envelope has [JsonProperty(TypeNameHandling = Auto)] object Body
context.Response.Headers.AccessControlAllowOrigin = context.Request.Headers.Origin;   // 2: not reported
context.Response.Cookies.Append("sid", id);      // 3: two Findings, though UseCookiePolicy enforces both flags
```

Acceptance:
- Red-first tests for each reported and skipped shape below, plus one `[AspNetPackFact]` test that compiles the CORS
  header and cookie-policy shapes against the real `Microsoft.AspNetCore.App` reference pack.
- No catalog count changes (444): every change is to an existing row.
- Self-scan recorded, expected 0: qlcheck's `src` has no Json.NET, cookie-policy or CORS code (checked with `rg`;
  the only hits are qualified names in pattern constants).

## Current state

Bare file names are in `src/Qlcheck/Languages/CSharp/Catalog/` (`Queries/` and `Dataflow/` under it); test files are
in `tests/Qlcheck.Tests/Catalog/`. Probes ran on 2026-12-08 against SDK 10.0 and the 10.0.13 ASP.NET Core reference
pack (scratch console app), and with a build of HEAD on a scratch web project.

### 1. `deserialization-injection` and Json.NET

- The row: `TaintEngine.cs:69-75`, one sink `Sink.Call("System.Runtime.Serialization.IFormatter", "Deserialize",
  "serializationStream")`, hint "Use a serializer that does not resolve types from the data, such as
  `System.Text.Json` with known types.", `PublicParameters = true`. Message "Do not deserialize untrusted input."
  (`checks.json:223-224`). Fixture `fixtures.json:262-265`. Nothing in `src` names a Json.NET type except
  `JsonTypeNameHandlingPattern`.
- `json-type-name-handling` (`SymbolEngine.cs:65`, `JsonTypeNameHandlingPattern.cs`): a constant non-`None`
  `TypeNameHandling` assigned on `JsonSerializerSettings` or `JsonSerializer` (`:40-43`), unless the same object gets
  an allow-list binder (`IsAllowListBinder`, `:65-68`, private). It reports the setting wherever it is, whatever data
  is later read, so `JsonConvert.DefaultSettings`, settings built in a constructor and `AddNewtonsoftJson` are all
  covered. Attribute-level `TypeNameHandling` is not read (plan 30, D13).
- Json.NET 13.0.3 (`~/.nuget/packages/newtonsoft.json/13.0.3`, XML docs): `JsonConvert.DeserializeObject` (generic
  and `Type` overloads, with settings or converters), `DeserializeAnonymousType`, `PopulateObject`, all with the JSON
  in a parameter named `value`; `JsonSerializer.Deserialize`/`Deserialize<T>`/`Populate` take a `reader`
  (`JsonReader` or `TextReader`); `JToken.ToObject` reads its receiver. Attribute settings:
  `JsonPropertyAttribute.TypeNameHandling` and `.ItemTypeNameHandling`, `JsonContainerAttribute.ItemTypeNameHandling`
  (base of `JsonObject`, `JsonArray` and `JsonDictionary`). A property-level setting overrides the serializer's, so
  `[JsonProperty(TypeNameHandling = TypeNameHandling.Auto)] object Body` reads `$type` with default settings and the
  default binder, which allows every type.
- Sink conditions exist: `Sink.Unbounded()` (`Dataflow/Sink.cs:57-64`) asks `RegexCalls.IsUnbounded(model, call)`,
  which traces an instance call's receiver to a creation, a local's initializer not written since, or a `static
  readonly` field's initializer (`Queries/RegexCalls.cs:77-109`). `TaintFlow.Check` applies it to every bound call
  (`Dataflow/TaintFlow.cs:562`).
- **The unresolved fallback ignores sink conditions.** When a package is not restored, `CheckUnresolved` matches
  every sink by member name and receiver-name suffix (`Dataflow/TaintFlow.cs:627-633`, `Sink.MatchesUnresolved`,
  `Dataflow/Sink.cs:83-87`); for a static call the suffix is the name written before the dot. A Json.NET sink would
  match `JsonConvert.DeserializeObject(...)` in every project that has not restored its packages, whatever the types.
- Readers carry no taint: only `string`, `StringBuilder` and `Uri` built from tainted arguments are tainted
  (`Dataflow/TaintModel.cs:109-113`), so `new StringReader(json)` and `new JsonTextReader(...)` are clean, and the
  request body (`Dataflow/TaintModel.cs:42-45`) reaches no `reader` parameter through them.
- Tests: no taint test names Json.NET. `JsonTypeNameHandlingPatternTests.cs:8-34` stubs Json.NET inline (settings,
  serializer, `JsonConvert.DefaultSettings`, a `JsonPropertyAttribute` with `TypeNameHandling`).
  `Dataflow/EfRawSqlSinkTests.cs` and `Dataflow/UnresolvedSinkTests.cs` are the models for sink tests.

### 2. `restrict-cors` and hand-written CORS

- `CorsPattern.cs` (`SymbolEngine.cs:167`) reads only `CorsPolicyBuilder` (`:15`): `AllowAnyOrigin()`, a lone `"*"`
  (`OnlyAnyOrigin`, `:83-100`), `SetIsOriginAllowed` always true (`AlwaysTrue`, `:102-114`), with `AllowCredentials()`
  in the chain or on the same local or parameter in the function (`UsesCredentials`, `:116-135`) switching to the
  throws or credentials message (`:27-29`). It does not call `SecurityFiles.IsSkipped`: test files are reported.
  Base message `checks.json:1427-1428`.
- Reproduced with a HEAD build: `Response.Headers.AccessControlAllowOrigin = "*"`, `Headers["Access-Control-Allow-Origin"]
  = "*"`, `Headers.Append("Access-Control-Allow-Origin", "*")`, `AccessControlAllowCredentials = "true"` and
  `AccessControlAllowOrigin = Request.Headers.Origin` give no `restrict-cors` Finding (only `magic-literal`).
- The header matching exists once: `RestrictiveCspPattern.cs:57-90` finds values written to an `IHeaderDictionary`
  through the indexer, `Append`/`Add`/`TryAdd` (`:37`) or a typed property, with the key as a constant (case ignored)
  or the `HeaderNames` field of the same name as the property.
- Reference pack 10.0.13: `IHeaderDictionary.AccessControlAllowOrigin`, `.AccessControlAllowCredentials` and `.Origin`
  are properties (default interface members, so the receiver must be typed `IHeaderDictionary`, as
  `HttpResponse.Headers` is); `HeaderNames.AccessControlAllowOrigin`, `.AccessControlAllowCredentials` and `.Origin`
  are `static readonly` fields; values are `StringValues`; `Append` is the extension
  `HeaderDictionaryExtensions.Append(IHeaderDictionary, string, StringValues)`.
- Probe, `CorsPolicy` by hand: `policy.Origins.Add("*")` gives `AllowAnyOrigin == true`; `"*"` after another origin
  gives `false` and allows nothing extra. With `SupportsCredentials = true`, `CorsOptions.AddPolicy(name, policy)` does
  not throw, but `CorsService.EvaluatePolicy` throws `ArgumentException` ("The CORS protocol does not allow
  specifying a wildcard (any) origin and credentials at the same time") on every request. `CorsPolicy.IsOriginAllowed`
  is settable; `_ => true` with `SupportsCredentials` echoes every origin with credentials, as
  `SetIsOriginAllowed(_ => true).AllowCredentials()` does.
- Browsers refuse a credentialed response whose `Access-Control-Allow-Origin` is `*` (Fetch standard, CORS check), so
  `*` with `Access-Control-Allow-Credentials: true` breaks credentialed calls instead of opening them. Echoing the
  request's `Origin` with credentials opens them to every site.
- Stubs: `CorsPatternTests.cs:56-96` stubs `CorsPolicyBuilder` and `CorsOptions` inline. `AspNetCoreStubs.cs:103-110`
  has `IHeaderDictionary` with the indexer, `Append`/`Add`/`TryAdd` and `ContentSecurityPolicy` only;
  `:143-147` has `HeaderNames` with the two CSP fields.

### 3. `cookie-httponly`, `cookie-secure` and `CookiePolicyOptions`

- `CookieFlagPattern.cs:30-46` (`SymbolEngine.cs:33-34`): a parameterless `CookieOptions` creation that never sets
  the flag (`:48-52`), and a two-argument `IResponseCookies.Append` (`:40-41`). Nothing reads `CookiePolicyOptions`.
  Both messages say "If the app enforces it for every cookie with `CookiePolicyOptions...`, tell the user"
  (`checks.json:187-192`).
- Probe, `CookiePolicyMiddleware` with `HttpOnly = Always`, `Secure = Always`, on an `http` request: `Append("a",
  "1")`, `Append("b", "2", new CookieOptions { Path = "/" })` and even `new CookieOptions { HttpOnly = false, Secure =
  false }` all come out `secure; httponly`. `SameAsRequest` sets `Secure` only on HTTPS requests; `HttpOnlyPolicy.None`
  and `CookieSecurePolicy.None` enforce nothing.
- **Noisy where the policy is set, and the noise is total.** A HEAD build on a scratch web project with
  `AddCookiePolicy(o => { o.HttpOnly = HttpOnlyPolicy.Always; o.Secure = CookieSecurePolicy.Always; })`,
  `UseCookiePolicy()` and two cookie writes gives four Findings, all false: two dated suppressions per cookie, renewed
  yearly, for something the project already enforces.
- **Rare in the corpus at hand.** Bitwarden server configures `CookiePolicyOptions` in two projects
  (`src/Identity/Startup.cs:84`, `bitwarden_license/src/Sso/Startup.cs:61`), inside `if (Environment.IsDevelopment())`
  and only for `MinimumSameSitePolicy`/`OnAppendCookie`, and writes no cookie by hand; Jellyfin has neither. Both give
  0 Findings for the two rows, with or without a policy reader.
- A whole-project fact does not need a Compilation-engine row, as D11 assumed: per-compilation caches read from Symbol
  rows already exist (`Queries/LibraryCode.cs:25-32`, `Queries/EntityTypes.cs:16`, `Queries/ConstantUsage.cs:11`).
  qlcheck builds one compilation per project (ADR 0011), and the policy is usually set in the web project that writes
  the cookies.

## Design

### 1. `deserialization-injection`: a Json.NET sink for attribute-level type names

Two new sinks on the row, both with a new condition `.TypeNames()`:
- `Sink.Call("Newtonsoft.Json.JsonConvert", "DeserializeObject|PopulateObject", "value")`;
- `Sink.Call("Newtonsoft.Json.JsonSerializer", "Deserialize|Populate", "reader")`.

`.TypeNames()` sets `Sink.RequiresTypeNames`; `Sink.TypeNamesMatch(model, call)` (next to `BoundMatches`, checked at
`TaintFlow.cs:562`) asks `Queries/JsonTypeNames.AreRead(model, call)`, true when both hold:
- **The deserialized type turns type names on by attribute.** The type is the method's type argument
  (`DeserializeObject<T>`, `Deserialize<T>`), a `typeof(X)` passed as `type`/`objectType`, or the static type of
  `target` (`PopulateObject`, `Populate`); a type parameter, a non-`typeof` `Type` and the untyped overloads (which
  return `JObject`/`object`) give no type, so no match. Walking from it, each type once: a `JsonObject`/`JsonArray`/
  `JsonDictionary` attribute (any `JsonContainerAttribute`) with a constant non-`None` `ItemTypeNameHandling`, or a
  property or field with `[JsonProperty]` whose `TypeNameHandling` or `ItemTypeNameHandling` is constant and not
  `None`. The walk follows property and field types, array elements and generic arguments, and skips `System.*` and
  `Microsoft.*` types.
- **No allow-list binder at the call** (D3). The `settings` argument, or the `JsonSerializer` receiver, is traced as
  `RegexCalls.IsUnboundedReceiver` traces a `Regex` (creation, unwritten local initializer, `static readonly` field
  initializer; `JsonSerializer.Create(settings)`/`CreateDefault(settings)` traces its argument). The traced creation's
  `ObjectSetup.Members` must not set an allow-list `SerializationBinder`/`Binder`; that test moves from
  `JsonTypeNameHandlingPattern.IsAllowListBinder` to `Queries/JsonBinders.cs`, shared. A call with no settings (default
  settings) has no binder. A settings or serializer that cannot be traced (a parameter, a mutable field) is not
  judged: no match.

Settings-level type names stay with `json-type-name-handling` (D1): a call whose settings set `TypeNameHandling.Auto`
on a type with no such attribute is not a sink, so that setting keeps one Finding, on the assignment. A call where both
hold gets both Findings: removing the setting leaves the attribute.

**Unresolved packages:** `Sink.MatchesUnresolved` returns false for a sink with `RequiresTypeNames` (and the
condition reads symbols, so nothing else could judge it); an unrestored Json.NET call is never a sink.

Not sinks (D2): `DeserializeAnonymousType` (an anonymous type carries no attributes), `JToken.ToObject` (the JSON is
the receiver, and sinks are arguments), `DeserializeXmlNode`, `System.Text.Json` (reads only `[JsonDerivedType]`
discriminators). Readers stay clean (`TaintModel` unchanged), so the `reader` sink fires only for a reader that is
itself a source (a public `TextReader` parameter). Hint extended (Messages). Finding on the call, as for every Taint
row: "`json` (...) reaches `JsonConvert.DeserializeObject(value)`. ..."

### 2. `restrict-cors`: hand-written headers and `CorsPolicy`

**Shared: `Queries/HeaderWrites.cs`.** `RestrictiveCspPattern`'s matching moves here, unchanged in behaviour:
`HeaderWrites.Values(ctx, headerName, propertyName)` yields `(Write, Value)` for each value written to a
`Microsoft.AspNetCore.Http.IHeaderDictionary` (by type) through the typed property `propertyName`, the indexer, or
`Append`/`Add`/`TryAdd`, with the key a constant equal to `headerName` (case ignored) or the
`Microsoft.Net.Http.Headers.HeaderNames` field named `propertyName`. `RestrictiveCspPattern` calls it with
`("Content-Security-Policy", "ContentSecurityPolicy")`.

**Header writes** (new `CorsHeaderWrites`, called from `CorsPattern.Apply`), for the values of
`("Access-Control-Allow-Origin", "AccessControlAllowOrigin")`:
- **Any origin:** the value is the constant `"*"`.
- **Echoed origin (D4):** the value, through conversions and `.ToString()`, is a read of the `Origin` header (the
  `Origin` property, or the indexer with `"Origin"`/`HeaderNames.Origin`, on an `IHeaderDictionary`), directly or
  through a local initialized from one and not written before the write (`LocalFacts.WrittenBetween`). Not reported
  when the origin is checked (D5): the local, or an `Origin` read, appears in a condition (`if`, `?:`, `while`,
  `switch`, pattern, `&&`/`||` operand) of the same function body other than as a null or empty test
  (`string.IsNullOrEmpty`, `string.IsNullOrWhiteSpace`, `StringValues.IsNullOrEmpty`, `== null`, `!= null`,
  `is null`, `is not null`, `.Count`).
- **Credentials:** the same function body also writes `("Access-Control-Allow-Credentials",
  "AccessControlAllowCredentials")` with the constant `"true"` (case ignored). Any origin plus credentials gets the
  wildcard-credentials message (D6); an echoed origin plus credentials gets the credentials message. Without
  credentials, both get the base message.

Finding on the value, as `restrictive-csp`. Not reported: any other constant origin, an interpolated or computed
value, a checked echo, `Content-Security-Policy` and other headers, response-header reads in tests
(`HttpResponseMessage.Headers` is not an `IHeaderDictionary`).

**`CorsPolicy` by hand** (new `CorsPolicyObjects`, called from `CorsPattern.Apply`), by symbol on
`Microsoft.AspNetCore.Cors.Infrastructure.CorsPolicy` (D7):
- **Any origin:** `"*"` added to its `Origins` (an `Add` call whose receiver is the `Origins` property, or an element
  of an `Origins = { ... }` collection initializer) when it is the only origin added to that object in the function
  body (initializer elements and `Add` calls on a receiver matched as `ObjectSetup` matches one). `"*"` among others
  allows nothing extra (Current state, 2) and is not reported.
- **Always-true check:** `IsOriginAllowed` set (initializer or assignment) to a lambda or anonymous method that is
  `CorsPattern.AlwaysTrue`.
- **Credentials:** `ObjectSetup.Members` of the same object sets `SupportsCredentials` to constant `true`. Any origin
  gets the policy-throws message, the always-true check the credentials message.

Finding on the `"*"` element or the `IsOriginAllowed` assignment. The row's file policy is unchanged: test files are
reported, as today.

### 3. `cookie-httponly`, `cookie-secure`: the global policy

`Queries/CookiePolicy.cs`, computed once per compilation (`ConditionalWeakTable<Compilation, ...>`, the
`LibraryCode` precedent): `CookiePolicy.Enforces(compilation, flag)` is true when the compilation's source trees
(generated ones excluded) contain both
- a call resolving to `Microsoft.AspNetCore.Builder.CookiePolicyAppBuilderExtensions.UseCookiePolicy`; and
- an assignment of the constant `Microsoft.AspNetCore.CookiePolicy.HttpOnlyPolicy.Always` to
  `CookiePolicyOptions.HttpOnly` (for `HttpOnly`), or of `Microsoft.AspNetCore.Http.CookieSecurePolicy.Always` to
  `CookiePolicyOptions.Secure` (for `Secure`), by property symbol, in an initializer or a statement, that is not inside
  an `if`, `?:`, `switch` or loop of its function (a Development-only policy, Bitwarden's shape, does not count).

`CookieFlagPattern.Apply` returns early for a flag the compilation enforces (D8). Each row is judged alone:
`HttpOnly = Always` with `Secure = SameAsRequest` silences only `cookie-httponly`. A policy set in another project
(a shared `AddWebDefaults()` library) is not seen; the messages keep their "tell the user" route for it.

### Messages

| Row | Old | New |
|---|---|---|
| `restrict-cors` (base) | This CORS policy lets any website call this app from a browser and read the responses. List the trusted origins with `WithOrigins(...)`. If the app is a public API that takes no cookies or other credentials, tell the user; once they confirm, add `// qlcheck-ignore: restrict-cors checked-on:<YYYY-MM-DD>` on this line or the line above. | This CORS policy lets any website call this app from a browser and read the responses. List the trusted origins: `WithOrigins(...)` in the CORS middleware, or, where the header is written by hand, echo the request's `Origin` only when it is on that list. If the app is a public API that takes no cookies or other credentials, tell the user; once they confirm, add `// qlcheck-ignore: restrict-cors checked-on:<YYYY-MM-DD>` on this line or the line above. |
| `restrict-cors` (always-true check or echoed origin, with credentials) | This CORS policy accepts every origin with credentials: any website can send requests with the user's cookies and read the responses. List the trusted origins with `WithOrigins(...)`. | This CORS policy accepts every origin with credentials: any website can send requests with the user's cookies and read the responses. List the trusted origins with `WithOrigins(...)`, or echo the request's `Origin` only when it is on that list. |
| `restrict-cors` (`*` header with the credentials header; new) | | This response allows any origin (`Access-Control-Allow-Origin: *`) and also sends `Access-Control-Allow-Credentials: true`. Browsers refuse that pair, so every request that sends cookies fails. Echo the request's `Origin` only when it is on a list of trusted origins, or use the CORS middleware with `WithOrigins(...)`. |
| `restrict-cors` (`CorsPolicy` with `"*"` and `SupportsCredentials`; new) | | This `CorsPolicy` allows any origin and also sets `SupportsCredentials`, which ASP.NET Core rejects: every CORS request it evaluates fails with an `ArgumentException`. List the trusted origins in `Origins`. |
| `deserialization-injection` (hint; message unchanged) | Use a serializer that does not resolve types from the data, such as `System.Text.Json` with known types. | Use a serializer that does not resolve types from the data, such as `System.Text.Json` with known types. For Json.NET, remove `TypeNameHandling` and `ItemTypeNameHandling` from the attributes of the deserialized type, or set a `SerializationBinder` that allows only known types. |

The builder throws message (`CorsPattern.cs:27`), `cookie-httponly`, `cookie-secure` and `json-type-name-handling`
are unchanged.

## Decisions

Agreed 2026-12-09 (user): every open decision below with its recommendation.

- **D1. Json.NET: when is a call a sink?** (changes what a Check reports) Recommended: only when the deserialized
  type turns type names on by attribute and no allow-list binder is visible at the call. That is the case
  `json-type-name-handling` cannot judge (plan 30, D13: the binder is not in the attribute's file) and the call can:
  it sees both the type and the settings. Settings-level type names keep their one Finding on the assignment, so one
  bug is not reported twice. Alternatives: (a) every Json.NET call on untrusted data: Json.NET without type names is
  safe, and with `PublicParameters` every public `Parse(string json)` helper would be reported; (b) also when the
  traced settings turn type names on: the same setting then gets `json-type-name-handling` on the assignment and this
  row on each call, one fix and two or more Findings; (c) no sink: `json-type-name-handling` reports the attributes
  itself with a "confirm the binder" message, plan 30's D13 alternative, which also reports types only ever read from
  trusted data.
- **D2. Which Json.NET APIs.** Recommended: `JsonConvert.DeserializeObject` and `PopulateObject` (`value`), and
  `JsonSerializer.Deserialize`/`Populate` (`reader`), with readers left clean, so the reader sinks fire only for a
  reader that is itself a source. Alternatives: also make `StringReader`, `StreamReader` and `JsonTextReader` taint
  carriers, which finds `serializer.Deserialize<T>(new JsonTextReader(new StringReader(json)))` but changes the
  dataflow for every row (a `StreamReader` over `Request.Body` would become tainted); or `JsonConvert` only.
- **D3. A binder the call cannot see.** Recommended: settings or a serializer from a parameter or a mutable field are
  not judged (ADR 0013: no cross-method facts); a call with no settings has the default binder and is judged.
  Alternative: treat an untraceable settings object as binderless, which reports helpers that receive correctly
  configured settings.
- **D4. `restrict-cors`: hand-written reach.** (changes what a Check reports) Recommended: `Access-Control-Allow-Origin`
  written by hand with `"*"` or with the request's `Origin` echoed unchecked, plus `CorsPolicy` (D7). The echo is the
  hand-written form of `SetIsOriginAllowed(_ => true)` and the one that, with credentials, lets any site act as the
  user. Alternative: the constant `"*"` only, as plan 34's D4 listed, leaving the echo unreported.
- **D5. When is an echoed origin checked?** Recommended: the origin appears in some condition of the function other
  than as a null or empty test. Echo middleware typically guards with `if (!string.IsNullOrEmpty(origin))`, which
  must not count. Alternatives: any other use of the origin counts as a check (misses that middleware); or only a
  recognised allow-list test (`Contains`, `Equals`, `StartsWith` on a set or list), which misses user validators
  such as `CoreHelpers.IsCorsOriginAllowed(origin, settings)`.
- **D6. `*` with `Access-Control-Allow-Credentials: true`.** (changes what a Check reports) Recommended: its own
  message, without the suppression route: browsers refuse the pair, so it is a bug, not a policy choice, like plan
  34's throws message. Alternative: the base message, whose suppression route then invites hiding a broken response.
- **D7. `CorsPolicy` by hand.** (changes what a Check reports) Recommended: `"*"` as the only element of `Origins`,
  and `IsOriginAllowed` always true, each with its `SupportsCredentials` message. Alternative: `Origins.Add("*")`
  only, the shape plan 34's D4 named; `IsOriginAllowed = _ => true` is the same hole as `SetIsOriginAllowed` and costs
  one call to `AlwaysTrue`.
- **D8. Read the global cookie policy?** (changes what a Check reports: fewer Findings) Recommended: yes, narrowly:
  `UseCookiePolicy()` and an unconditional constant `Always` for the flag, in the same compilation. Where that holds,
  every Finding of the row is false (the probe: `Always` overrides even an explicit `false`), and the "tell the user"
  route costs two dated suppressions per cookie, renewed each year. The cost is one cached query, not the
  Compilation-engine row D11 assumed. Alternative: not now, since neither real repository at hand writes a cookie by
  hand under an enforcing policy (Current state, 3); the messages already name the policy.

## Implementation steps (one commit each, test-first)

1. **`Queries/HeaderWrites.cs`.** Red: `HeaderWritesTests` with `AspNetCoreStubs`: the property, the indexer with
   the name in another case, `Append`, `Add`, `TryAdd`, the `HeaderNames` field are found; a `Dictionary<string,
   string>` indexer, a user `IHeaderDictionary` in another namespace and a different header are not. Green: the
   query; `RestrictiveCspPattern.Values`, `IsHeaders` and `IsPolicyName` replaced by it;
   `RestrictiveCspPatternTests` unchanged and green. Self-scan 0.
2. **`restrict-cors`: `*` headers.** Red, in `CorsPatternTests` (its `Run` gains `AspNetCoreStubs.Source`; the stub's
   `IHeaderDictionary` gains `AccessControlAllowOrigin`, `AccessControlAllowCredentials` and `Origin`, `HeaderNames`
   their fields): `Response.Headers.AccessControlAllowOrigin = "*"`, `Headers["access-control-allow-origin"] = "*"`,
   `Headers.Append(HeaderNames.AccessControlAllowOrigin, "*")` with the base message; each with
   `AccessControlAllowCredentials = "true"` in the same lambda with the wildcard-credentials message. Not:
   `"https://a.com"`, a value from configuration, `"*"` on another header, `"*"` in a `Dictionary<string, string>`.
   Green: `CorsHeaderWrites`, messages (`ReportCustom`), base message reworded. Self-scan 0.
3. **`restrict-cors`: echoed origin.** Red: `AccessControlAllowOrigin = Request.Headers.Origin`, `= Request.Headers["Origin"].ToString()`,
   through `var origin = context.Request.Headers.Origin;`, and inside `if (!string.IsNullOrEmpty(origin))`, with the
   base message; each with the credentials header with the credentials message. Not: inside `if
   (allowed.Contains(origin))`, after `if (!IsAllowed(origin)) return;`, a local reassigned to a constant before the
   write. Green: the echo branch, credentials message reworded. Self-scan 0.
4. **`restrict-cors`: `CorsPolicy`.** Red, the inline stub gaining `CorsPolicy` (`Origins` as `IList<string>`,
   `SupportsCredentials`, `IsOriginAllowed`): `p.Origins.Add("*")`, `new CorsPolicy { Origins = { "*" } }`,
   `p.IsOriginAllowed = _ => true` with the base message; `"*"` with `SupportsCredentials = true` with the
   policy-throws message; `IsOriginAllowed = _ => true` with `SupportsCredentials = true` with the credentials
   message. Not: `Origins.Add("https://a.com"); Origins.Add("*");`, a user `CorsPolicy`, `IsOriginAllowed = o =>
   allowed.Contains(o)`. Green: `CorsPolicyObjects`, message. Then `CorsPackTests` (`[AspNetPackFact]`, as
   `AspNetPackRowsTests.cs:66`): the header, echo and `CorsPolicy` shapes compile against the real pack (`StringValues`
   values, the `Append` extension) and give the same Findings. Self-scan 0.
5. **Cookie flags: the global policy.** Red, `CookiePolicyTests` and new `CookieFlagPatternTests` cases (stubs gain
   `CookiePolicyOptions`, `HttpOnlyPolicy`, `CookieSecurePolicy`, `UseCookiePolicy`, `AddCookiePolicy`): with
   `AddCookiePolicy(o => { o.HttpOnly = HttpOnlyPolicy.Always; o.Secure = CookieSecurePolicy.Always; })` and
   `app.UseCookiePolicy()` in another file of the same compilation, `Append("k", v)` and `new CookieOptions()` give no
   Finding for either row; with `Secure = SameAsRequest`, only `cookie-httponly` is silenced; not silenced: the policy
   without `UseCookiePolicy`, the policy inside `if (env.IsDevelopment())`, `UseCookiePolicy` alone, `HttpOnlyPolicy.None`.
   `CorsPackTests` (renamed `SecurityPackTests` if it reads better) gains the cookie-policy file against the real
   pack. Green: `Queries/CookiePolicy.cs`, the early return in `CookieFlagPattern.Apply`. Self-scan 0.
6. **`deserialization-injection`: Json.NET.** Red, `Dataflow/JsonNetSinkTests` over new shared
   `Catalog/JsonNetStubs.cs` (`JsonConvert`, `JsonSerializer` with `Create`, `JsonSerializerSettings`, the binder
   types, `JsonPropertyAttribute` with `TypeNameHandling` and `ItemTypeNameHandling`, `JsonObjectAttribute` with
   `ItemTypeNameHandling`; `JsonTypeNameHandlingPatternTests` moves onto it): a tainted `string json` reaching
   `DeserializeObject<Envelope>(json)`, `DeserializeObject(json, typeof(Envelope))`, `PopulateObject(json, envelope)`,
   `DeserializeObject<Outer>(json)` where `Outer` has an `Envelope` property, and `[JsonObject(ItemTypeNameHandling =
   All)]` on a list type, is reported, also with `new JsonSerializerSettings()` without a binder. Not: a type with no
   such attribute, `TypeNameHandling.None` on the attribute, `DeserializeObject<T>(json)` in a generic method,
   `DeserializeObject(json)`, settings with an allow-list binder (inline, on a local, on a `static readonly` field),
   settings from a parameter, a clean constant JSON. `UnresolvedSinkTests`: an unrestored
   `JsonConvert.DeserializeObject<Envelope>(json)` gives nothing. Green: the sinks, `Sink.TypeNames`/`TypeNamesMatch`,
   `MatchesUnresolved` guard, `Queries/JsonTypeNames.cs`, `Queries/JsonBinders.cs` (used by
   `JsonTypeNameHandlingPattern` too), hint. If the self-scan flags the settings trace as duplicating `RegexCalls`',
   extract the shared walk (plan 34 step 5's `CryptoFactories` precedent). Self-scan 0.
7. **Self-scan and docs.** `./run .` (expected 0; record and fix anything found). README unchanged (444; no row added
   or moved between classes). Plan 30's Current state notes for D11 and D13, and plan 34's D4, point to this plan.
   Plans index row for 37. Plan done.

## Risks

- **Generic wrappers hide the Json.NET sink.** `T Read<T>(string json) => JsonConvert.DeserializeObject<T>(json)`
  has no concrete type, and the caller's type is in another method (ADR 0013). Most real calls go through such a
  helper, so the sink finds fewer bugs than the attribute count suggests. Accepted: no cross-method taint by decision.
  Confirmed again in [plan 43](43-precision-from-risks.md).
- **`JsonConvert.DefaultSettings` with a binder.** A call without settings uses the project's default settings; if
  those set an allow-list binder, the Finding is false. Rare; the hint names the binder, and a confirmed case takes a
  dated suppression. [Plan 43](43-precision-from-risks.md) D3, D4: an unconditional `DefaultSettings` with an
  allow-list binder, or one that cannot be traced, reaches `JsonConvert` calls and `CreateDefault` serializers.
- **The echo's check test is a heuristic.** A validator that runs before the origin is read into a local
  (`if (!IsAllowed(context)) return;`) does not mention the origin and is missed, so the echo is reported. The message
  asks for the list check that would make it visibly safe. [Plan 43](43-precision-from-risks.md) D1, D2: a validator of the user's handed the
  `HttpContext`, `HttpRequest` or headers, or a local holding an origin check, in a condition counts as the check.
- **The cookie policy in another project.** A shared library's `AddWebDefaults()` that sets the policy is not in the
  web project's compilation, so its Findings stay. The messages still name the policy. Confirmed and accepted in
  [plan 43](43-precision-from-risks.md) (ADR 0013).
- **Header shapes outside `IHeaderDictionary`** (`HttpResponseMessage.Headers` in a delegating handler,
  `Response.AppendHeader` in classic ASP.NET) are not read. ASP.NET Core middleware writes `IHeaderDictionary`. Accepted in
  [plan 43](43-precision-from-risks.md): `System.Web` never resolves, and none in the corpus.

## Effort

M overall. Steps 1, 2, 4 and 5 are S each (a query moved, constant matches, one cached index); step 3 is M (the
condition test); step 6 is M (a new sink condition, a type walk and a shared binder test, plus the unresolved guard).
