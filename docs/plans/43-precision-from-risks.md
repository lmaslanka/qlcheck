# Plan 43: precision fixes from plans 37 and 39's risks

Status: Done 2026-12-09 (agreed 2026-12-09, drafted 2026-12-09) · Depends on: 37 (`CorsHeaderWrites`, `JsonTypeNames`, `CookiePolicy`, the shared test
stubs) and 39 (`field-used-as-local`, `prefer-async-overload`), both done; chain order after 42, with no code
dependency on 40-42 (plan 40 owns `prefer-async-overload`'s `NewerTwins` table, which this plan does not touch)

## Progress

- **Step 1, shared stubs (D5):** `AspNetCoreStubs.Source` is `OptionsStubs.Source` followed by its own text (a
  `const` concatenation) and no longer declares `IServiceCollection`. `SharedStubsTests`: each of the five stub
  sources compiles alone; `AspNetCoreStubs`, `EfCoreStubs`, `JsonNetStubs` and `LoggingStubs` compile together (red
  with `OptionsStubs` among them: CS0101); `AspNetCoreStubs.Source` alone binds
  `services.AddOptions<Smtp>().ValidateOnStart()` (red: CS1061). Every test that uses either stub unchanged and green.
  Self-scan 0.
- **Step 2, `restrict-cors` validators and check locals (D1, D2):** `CorsHeaderWrites.IsChecked` counts a condition
  that holds today's origin test or a validator (`IsValidator`: an invocation whose method is outside the `System` and
  `Microsoft` namespaces with an argument, an extension's `this` included, typed or derived from `HttpContext`,
  `HttpRequest` or `IHeaderDictionary`), and a condition that reads a local of the function whose initializer holds
  either, one step. `CorsPatternTests`: `IsAllowedContext(context)` direct and through the origin local,
  `IsAllowedRequest(context.Request)`, the extension `context.Request.IsTrusted()`, `var ok = allowed.Contains(origin)`
  and `var ok = IsAllowedContext(context)` each skipped, with and without the credentials header; `Headers.ContainsKey("Origin")`,
  `Request.Path == "/x"`, `var ok = string.IsNullOrEmpty(origin)`, a local two steps from the check and a validator
  outside any condition still reported. `SecurityPackTests`: middleware behind `origins.IsAllowed(context)` with the
  credentials header, against the real pack, not reported. The ASP.NET Core stub gains `IHeaderDictionary.ContainsKey`,
  `HttpRequest.Path` and a `PathString` with its string conversion and `==`. **Change from the design:** a local that
  only copies the origin (`var copy = origin;`) is not a check local, so `if (string.IsNullOrEmpty(copy)) return;`
  stays a presence test and the echo stays reported (test added); without this, the origin local itself would count as
  a check through D2. Self-scan 0.
- **Step 3, `deserialization-injection` default settings (D3, D4):** new `Queries/JsonDefaults.cs`:
  `JsonDefaults.Binder(compilation)` (cached in a `ConditionalWeakTable`, generated trees skipped through
  `CookiePolicy.IsGenerated`, now public) gives a `JsonDefaultBinder` (`None` < `Unknown` < `AllowList`, the strongest
  over every unconditional assignment to `JsonConvert.DefaultSettings`, by symbol). A lambda or anonymous method is
  judged by the values it returns (`ValueTrace.Origin` to a creation, then `ObjectSetup.Members` and
  `JsonBinders.AnyAllowList`); a method group, a delegate from a field or parameter, or returned settings that cannot
  be traced give `Unknown`. `CookiePolicy.IsConditional` moved to `StmtFacts.IsConditional`. `JsonTypeNames.HasBinder`:
  a `JsonConvert` call whose own settings (traced, or none) set no binder, and a serializer from `CreateDefault` whose
  settings and receiver set none, have a binder when the defaults are not `None`; `IsBinderless` applies the defaults
  to `CreateDefault` only, not `Create` or `new JsonSerializer()`. New `JsonBinders.AnySet`. `JsonNetSinkTests` (a
  second file assigns the defaults): an expression lambda, a block lambda on a local, the call's own
  `new JsonSerializerSettings()`, `CreateDefault()` and `CreateDefault(new JsonSerializerSettings())`, a method group
  and `() => Shared` (a mutable field) not reported; defaults without a binder, defaults inside `if (development)`,
  `Create()`, `Create(settings)` and `new JsonSerializer()` under an allow-list default, and own settings (or
  `CreateDefault` settings) with `new DefaultSerializationBinder()` reported. `CookiePolicyTests` unchanged and green.
  The Json.NET stub gains `JsonSerializer.CreateDefault()`. **Changes from the design:** (1) a call's own settings with
  `SerializationBinder = null` do not set a binder of their own, so the default binder still applies (not reported):
  Json.NET copies only a non-null binder from settings (scratch probe against 13.0.3: `CreateDefault` with a `null`
  binder keeps the default's, with `new DefaultSerializationBinder()` replaces it). (2) Assigning `null` to
  `DefaultSettings`, or a lambda returning `null`, counts as `None`. (3) The `CreateDefault` tests read through
  `Deserialize(reader, typeof(Envelope))`, since the stub's `Deserialize<T>` takes a `JsonReader` and the test's source
  is a `TextReader`. Self-scan 0.
- **Step 4, self-scan and docs:** `./run .` gives `"findings": []` (qlcheck's `src` writes no CORS header and calls no
  Json.NET). README unchanged (no row added or moved). Plan 37's Risks entries for `DefaultSettings` and the echo's
  check test point here, and so do its cookie-policy, header-shape and generic-wrapper entries, accepted here. Plan
  39's back-reference, unseen-reader and `prefer-async-overload` noise entries point here, accepted. The plans index
  row for 43 already names the work and stays. **Change from the design:** the design names plan 39's "two" Risks
  entries; §4 triaged three (back-references, unseen readers, noise), so all three point here. Self-scan 0. Plan done.

## Goal

Plans 37 and 39 closed with known limits in their `## Risks` sections. Each was triaged on 2026-12-09 against the
code, a scratch probe and, for the two plan 39 rows, a scan of four local repositories. Three limits are worth fixing
now: each is a confirmed wrong result, costs a few hours, and stays inside one function or one compilation (ADR 0013).
1. **`restrict-cors` reports a checked echo** when the check is a validator handed the request
   (`if (!origins.IsAllowed(context)) return;`) or a `bool` local (`var allowed = origins.Contains(origin); if
   (!allowed) return;`). Neither condition names the origin, so D5's test of plan 37 misses both.
2. **`deserialization-injection` ignores `JsonConvert.DefaultSettings`.** Json.NET's own hardening advice is a binder
   set once in the default settings. Every `JsonConvert` call then reads with that binder, but the row reports each
   call to an attribute-typed `DeserializeObject<T>` as binderless.
3. **The shared test stubs `AspNetCoreStubs` and `OptionsStubs` both declare `IServiceCollection`.** A test that
   includes both gets CS0101. The test harness never looks at compile errors, and five rows return nothing on a file
   with errors, so such a test can pass for the wrong reason.

Everything else in those Risks sections is accepted with a reason (Accepted, not planned).

```csharp
if (!origins.IsAllowed(context)) return;                                   // 1: validator handed the request
context.Response.Headers.AccessControlAllowOrigin = context.Request.Headers.Origin;   // reported today, should not be

JsonConvert.DefaultSettings = () => new JsonSerializerSettings { SerializationBinder = new KnownTypesBinder() };
JsonConvert.DeserializeObject<Envelope>(json);                             // 2: reported today, should not be
```

Acceptance:
- Red-first tests for every reported and skipped shape in the steps.
- No catalog count changes (448): every change is to an existing row or to test code.
- Self-scan recorded, expected 0: qlcheck's `src` writes no CORS header and calls no Json.NET (plan 37, Acceptance).

## Current state

Bare file names are in `src/Qlcheck/Languages/CSharp/Catalog/` (`Queries/` and `Dataflow/` under it). Test files are
in `tests/Qlcheck.Tests/Catalog/`. Probes ran on 2026-12-09 with a Release build of HEAD (`d937c58`) on scratch projects
in `/tmp/claude-1000/s/619453272547/scratchpad/p43/`, against SDK 10.0, the ASP.NET Core reference pack and
Newtonsoft.Json 13.0.3 from the local package cache.

### 1. `restrict-cors`: the echo's check test

- `CorsHeaderWrites.IsUncheckedEcho` (`CorsHeaderWrites.cs:74-86`) reports an `Origin` read, or a local initialized
  from one, unless `IsChecked` (`:101-106`) finds that read, or that local, inside a condition (`Conditions`,
  `:108-131`) in some position other than a null or empty test (`IsEmptyTest`, `:133-146`). Nothing else in a
  condition counts.
- **Confirmed (scratch web project, real pack).** In the shape below, both versions are reported, one with the
  credentials message and one with the base message. The first is `if (!origins.IsAllowed(context)) { await
  next(context); return; }` followed by `AccessControlAllowOrigin = context.Request.Headers.Origin` and
  `AccessControlAllowCredentials = "true"`. The second is the same with `IsAllowed(context.Request)` and the origin in
  a local. **A second false positive the risk did not name:** `var origin = ...Origin.ToString(); var allowed =
  origins.Contains(origin); if (!allowed) { ...; return; }` followed by the echo is reported too: the condition names
  `allowed`, not the origin.
- Still right: `if (origins.Contains(origin)) { ...echo... }` is not reported. An echo behind
  `if (context.User.Identity?.IsAuthenticated != true) return;` is reported, because authentication is not an origin
  check.
- Tests: `CorsPatternTests.cs:155-163` (`Apply_skips_a_checked_replaced_or_other_origin`) skips `if (!IsAllowed(origin))
  return;`, where the validator takes the origin itself (`IsAllowed(string)`, `:290`). The stub has `HttpContext` and
  `HttpRequest` (`AspNetCoreStubs.cs:114`, `:121`).

### 2. `deserialization-injection`: Json.NET default settings

- The two sinks carry `.TypeNames()` (`TaintEngine.cs:73-74`). `Sink.TypeNamesMatch` asks `JsonTypeNames.AreRead`
  (`Dataflow/Sink.cs:73-74`, `Queries/JsonTypeNames.cs:119-123`). `HasBinder` (`:213-223`) returns false for a call
  with no `settings` argument (`:221-222`), so such a call counts as binderless. `IsBinderless` (`:227-236`) treats
  `JsonSerializer.Create(settings)` and `CreateDefault(settings)` alike (`:232`). Nothing reads
  `JsonConvert.DefaultSettings`.
- Json.NET 13.0.3 (`~/.nuget/packages/newtonsoft.json/13.0.3/lib/net6.0/Newtonsoft.Json.xml`): `DefaultSettings` is
  "automatically used by serialization methods on `JsonConvert`" (`:1372-1379`). `JsonSerializer.CreateDefault` "will
  use default settings" (`:3085-3093`). `Create(settings)` and `Create()` "will not" (`:3060-3083`). A `JsonConvert`
  call with its own settings is built with `CreateDefault(settings)`, so it keeps the default binder unless its own
  settings set one.
- **Confirmed (scratch library, real package).** The project sets `JsonConvert.DefaultSettings = () => new
  JsonSerializerSettings { SerializationBinder = new KnownTypesBinder() }`, and `Envelope` has
  `[JsonProperty(TypeNameHandling = Auto)] object? Body`. Two calls are reported:
  `public Envelope? Read(string json) => JsonConvert.DeserializeObject<Envelope>(json);`, and the same call with
  `new JsonSerializerSettings { MaxDepth = 8 }`. Both read with the allow-list binder.
- Precedent for a fact about the whole compilation that a Symbol or Taint row reads: `Queries/CookiePolicy.cs:29-47`
  (`ConditionalWeakTable`, non-generated trees). Its "outside any `if`, `?:`, `switch` or loop, through lambdas" test
  is private (`IsConditional`, `:74-77`).
- Not in the corpus at hand: none of the four repositories in §4 names `TypeNameHandling` or `DefaultSettings` in a
  Json.NET sense (`rg`). The fix rests on the probe and Json.NET's documented hardening pattern, not on observed noise.

### 3. The shared test stubs

- `OptionsStubs.cs:13` and `AspNetCoreStubs.cs:152` both declare `Microsoft.Extensions.DependencyInjection.IServiceCollection`.
  A scratch library holding the five shared stub sources (`AspNetCoreStubs`, `EfCoreStubs`, `JsonNetStubs`,
  `LoggingStubs`, `OptionsStubs`) gets one error, that CS0101. Each stub compiles alone with no error.
- No test includes both today. The only `OptionsStubs` user is `OptionsValidateOnStartPatternTests.cs:49`.
- **Why it is a silent trap, not a loud one.** `MatchFixtures.Context` (`Match/MatchFixtures.cs:42-60`) compiles
  without looking at diagnostics. Calls on the duplicated interface still bind (scratch build: only CS0101). Five rows
  skip a file with errors: `RedundantCastPattern.cs:22`, `RedundantNullCheckPattern.cs:20`, `PublicArgumentPattern.cs:27`,
  `RedundantTypeTestPattern.cs:21`, `RedundantNullForgivingPattern.cs:26`. A "not reported" test of one of those rows
  that combined the two stubs would pass whatever the row did.

### 4. The rest, checked and left

- **Hand-written headers outside `IHeaderDictionary`.** `HeaderWrites` matches by the type
  `Microsoft.AspNetCore.Http.IHeaderDictionary` (`Queries/HeaderWrites.cs:194`, `:234`). The classic ASP.NET form,
  `Response.AppendHeader`/`AddHeader`, is on `System.Web.HttpResponse`. Compilations bind against the running .NET
  platform, the project's assets and hint paths, and the ASP.NET Core pack only (`CSharpCompilations.cs:44`,
  `SharedFrameworks.cs:6-8`), so `System.Web` never resolves and a symbol match cannot fire. `HttpResponseMessage.Headers`
  binds, but a `DelegatingHandler` writing CORS headers is server-side only in ASP.NET Web API 2 on .NET Framework. In
  ASP.NET Core it is client code or a test double, and `restrict-cors` reports test files. Corpus: no
  `Access-Control-Allow-*` write by hand and no `AppendHeader` in 2,112 files. The only hits are assertions in a test.
- **The cookie policy in another project.** The scratch probe was a class library whose `UseWebDefaults()` calls
  `UseCookiePolicy(new CookiePolicyOptions { HttpOnly = Always, Secure = Always })`, and a web project that calls it
  and appends a cookie. The web project gets both `cookie-httponly` and `cookie-secure`. The same policy inline in the
  web project gives neither. The risk occurs. Seeing it needs the other project's source and the fact that this project
  calls the helper, which is a cross-method fact (ADR 0013). Corpus: no `CookiePolicy`, `Cookies.Append` or
  `new CookieOptions`.
- **Generic Json.NET wrappers.** `T Read<T>(string json) => JsonConvert.DeserializeObject<T>(json)` has no type to
  judge, and the caller's type is in another method. ADR 0013 (`docs/adr/0013-taint-is-intra-procedural-symbol-dataflow.md:22-25`): "Data passed to a helper is
  therefore not followed." The test `JsonNetSinkTests.cs:56` pins it as not reported. Accepted by decision. No
  change.
- **`field-used-as-local`: back-references and unseen readers.** Barriers are calls on `this`, `this` handed out,
  delegates held outside locals, non-auto properties on `this`, lambdas that name the type's members, `await` and
  `yield return` (`FieldUsedAsLocalPattern.cs:151-162`). A callback through another object that was handed `this`
  earlier is not one. Corpus scan: 1 Finding in 2,112 C# files (381 files declare `_`-prefixed private fields), and
  it is right. It is quartersection's per-iteration date field, the one plan 39 step 7 recorded. No
  back-reference false positive. No `.xaml` file and no reflection on a private field by name (`GetField(` with
  `NonPublic`) outside two architecture/test helpers.
- **`prefer-async-overload` noise beyond D9.** The exemptions are `PreferAsyncOverloadPattern.cs:39-43`, applied in
  `IsExempt` (`:117`). Corpus scan: 1 Finding across about 1,800 `async Task`/`ValueTask` methods, and it is right:
  `CancellationTokenSource.Cancel()` in an async test on `net10.0`, the one plan 39 step 7 recorded. No noise to add to
  the list. Target-framework gaps belong to plan 40.

**Noise scan** (`--check <id>`, 2026-12-09, read-only):

| Repository | C# files | `prefer-async-overload` | `field-used-as-local` |
|---|---|---|---|
| controlplane | 436 | 1 (true) | 0 |
| requisitionops | 1,129 | 0 | 0 |
| spendgate | 288 | 0 | 0 |
| quartersection | 259 | 0 | 1 (true) |

spendgate has no `project.assets.json`, so its package types do not bind. Its zeros are a lower bound.

## Design

### 1. `restrict-cors`: what else counts as a check

`CorsHeaderWrites.IsChecked` keeps today's test. It also counts two more things, and both look only inside the
function (`ObjectSetup.Function`):
- **A validator handed the request (D1).** A condition (today's `Conditions`) contains an invocation whose method is
  declared outside the `System` and `Microsoft` namespaces, with an argument typed `Microsoft.AspNetCore.Http.HttpContext`,
  `HttpRequest` or `IHeaderDictionary` (derived types count). For an extension method, that includes its `this`
  argument. Examples: `origins.IsAllowed(context)`, `await _cors.IsAllowedAsync(context.Request)`,
  `context.Request.IsTrustedOrigin()`. A framework call such as `Headers.ContainsKey("Origin")` or
  `HttpMethods.IsOptions(...)` is not a validator, and neither is `next(context)` (a `RequestDelegate`).
- **A check held in a local (D2).** A condition reads a local whose initializer holds an origin check. That can be
  today's (the origin local or an `Origin` read other than as a null or empty test) or a validator under D1. Only one
  step is followed: `var ok = origins.Contains(origin); if (!ok) return;` counts, while a local initialized from `ok`
  does not.

An echo behind an unrelated condition, such as authentication or a path test, is still reported. The messages are
unchanged.

### 2. `deserialization-injection`: `JsonConvert.DefaultSettings`

New `Queries/JsonDefaults.cs`. `JsonDefaults.Binder(compilation)` is computed once per compilation, as
`CookiePolicy` is (non-generated trees, `ConditionalWeakTable`). It looks at every simple assignment to the property
`Newtonsoft.Json.JsonConvert.DefaultSettings`, by symbol, that is outside any `if`, `?:`, `switch` or loop of its
member, looking through lambdas. That test moves from `CookiePolicy.IsConditional` to `StmtFacts.IsConditional`, shared.
The result is one of three:
- **`AllowList`:** some such assignment is a lambda or anonymous method whose returned value traces (`ValueTrace.Origin`)
  to a `JsonSerializerSettings` creation whose `ObjectSetup.Members` set an allow-list binder (`JsonBinders.AnyAllowList`).
- **`Unknown`:** some such assignment cannot be traced: a method group, a delegate from a field or parameter, or a
  returned settings object from a mutable field (D4).
- **`None`:** no assignment, or only ones that trace to settings without an allow-list binder.

`JsonTypeNames.HasBinder` uses it (D3) for calls that read with the default settings: every `JsonConvert` sink call,
and a `JsonSerializer` receiver traced to `JsonSerializer.CreateDefault(...)`. It does not use it for `Create(...)`,
`Create()` or `new JsonSerializer()`. For such a call:
- If the call's own traced settings or serializer set a binder (`SerializationBinder`/`Binder`, any value), they
  decide, as today.
- Otherwise `AllowList` or `Unknown` means a binder is in play, so the call is not a sink.
- `None` keeps today's result.

`IsBinderless` stops treating `CreateDefault` like `Create`: only `CreateDefault` inherits the defaults.

`json-type-name-handling` is unchanged. A `TypeNameHandling` set inside `DefaultSettings` is already reported there, on
the assignment.

### 3. The shared stubs

`AspNetCoreStubs.Source` becomes `OptionsStubs.Source` followed by its own text, and drops its `IServiceCollection`.
Concatenating `const` strings keeps it a `const`. The real ASP.NET Core shared framework ships
`Microsoft.Extensions.Options` and `Microsoft.Extensions.DependencyInjection.Abstractions`, so the stub now has the
same layering. A test that needs both uses `AspNetCoreStubs.Source` alone. New `SharedStubsTests` compiles each
shared stub alone, and `AspNetCoreStubs`, `EfCoreStubs`, `JsonNetStubs` and `LoggingStubs` together, and asserts no
error diagnostic. That catches the next duplicate at once.

## Decisions

Agreed 2026-12-09 (run-plans): every open decision below with its recommendation.

Open:

- **D1. `restrict-cors`: does a validator handed the request count as a check?** (changes what a Check reports: fewer
  Findings) **Recommended:** yes. Count a call in a condition to a method outside `System`/`Microsoft` that is given
  the `HttpContext`, `HttpRequest` or header dictionary. It is the shape plan 37's risk named, and it reads the origin
  where qlcheck cannot follow (ADR 0013). Framework calls are excluded, so `Headers.ContainsKey("Origin")`, a
  presence test, still does not count. The cost is a false negative when the guard checks something else through the
  request (`if (!IsInternal(context)) return;` before an unchecked echo). **Alternative:** also require the method
  name to contain `Origin`, `Cors` or `Allow`. That gives fewer false negatives, but `Validate(context)` and
  `IsTrusted(request)` would still be reported, and plan 37's D5 rejected matching recognized validators for the same
  reason.
- **D2. `restrict-cors`: does a check held in a `bool` local count?** (changes what a Check reports: fewer Findings)
  **Recommended:** yes, one step: a local read in a condition whose initializer holds an origin check (today's test or
  D1's). It is the ordinary way to write the check, and the probe shows it reported today. **Alternative:** leave it.
  The Finding asks for "the list check that would make it visibly safe", and the user can inline the condition.
- **D3. `deserialization-injection`: read `JsonConvert.DefaultSettings`?** (changes what a Check reports: fewer
  Findings) **Recommended:** yes, per compilation, unconditional assignments only, applied to the calls Json.NET
  applies them to (`JsonConvert`, `CreateDefault`), with a call's own binder taking precedence. A global allow-list
  binder is Json.NET's hardening pattern, and today every attribute-typed call in such a project is a false Finding
  that needs a dated suppression. It is one cached query, the `CookiePolicy` precedent. **Alternative:** accept, as
  plan 37 did: rare, and the hint names the binder.
- **D4. Default settings that cannot be traced** (changes what a Check reports). **Recommended:** `Unknown` means
  "not judged", so calls that use the defaults are not sinks. This is plan 37's D3 rule for settings that cannot be
  traced, applied to the defaults. **Alternative:** treat `Unknown` as binderless. That keeps the Findings in projects
  that set `DefaultSettings = CreateSettings` only for casing, but it reports projects whose binder is built in that
  method.
- **D5. The duplicated `IServiceCollection` stub.** **Recommended:** fix it now (§3, step 1). It is an hour's work, and
  the harness's blindness to compile errors makes a combined test pass silently for five rows. **Alternative:** leave
  it until a test needs both stubs, and fix it then.

## Implementation steps (one commit each, test-first)

1. **Shared stubs (D5).** Red: `SharedStubsTests` compiles the five stub sources together and asserts no error
   diagnostic (CS0101 today). It also compiles each stub alone. Green: `AspNetCoreStubs.Source = OptionsStubs.Source +
   ...` without its own `IServiceCollection`. The combined test then lists `AspNetCoreStubs`, `EfCoreStubs`,
   `JsonNetStubs` and `LoggingStubs`, and a test asserts that `AspNetCoreStubs.Source` alone binds
   `services.AddOptions<T>().ValidateOnStart()`. Every test that uses `AspNetCoreStubs` or `OptionsStubs` stays green.
   Self-scan 0.
2. **`restrict-cors`: validators and check locals (D1, D2).** Red, in `CorsPatternTests`
   (`Apply_skips_a_checked_replaced_or_other_origin` and its reported counterparts). Not reported:
   - `if (!IsAllowedContext(context)) return;` then the echo, direct and through a local;
   - `if (!IsAllowedRequest(context.Request)) return;`;
   - an extension `context.Request.IsTrusted()`;
   - `var ok = allowed.Contains(origin); if (!ok) return;`;
   - `var ok = IsAllowedContext(context); if (!ok) return;`;
   - each of these with the credentials header.

   Still reported:
   - `if (!context.Request.Headers.ContainsKey("Origin")) return;`;
   - `if (context.Request.Path == "/x") return;`;
   - `var ok = string.IsNullOrEmpty(origin); if (ok) return;`;
   - a local two steps from the check;
   - a validator called outside any condition.

   `SecurityPackTests` gains the `IsAllowed(context)` middleware against the real pack, not reported. Green: the two
   branches in `CorsHeaderWrites.IsChecked`. Self-scan 0.
3. **`deserialization-injection`: default settings (D3, D4).** Red, `JsonNetSinkTests` with a second source file
   (`MatchFixtures.Context(otherFiles:)`) that assigns `JsonConvert.DefaultSettings`. Not reported:
   - `DeserializeObject<Envelope>(json)` under `() => new JsonSerializerSettings { SerializationBinder = new
     KnownTypes() }`;
   - the same under a block lambda that sets the binder on a local and returns it;
   - the same with the call's own settings `new JsonSerializerSettings()`;
   - `JsonSerializer.CreateDefault().Deserialize<Envelope>(reader)` with `reader` a source;
   - `DefaultSettings = Build` (a method group, D4).

   Still reported:
   - the call under defaults without a binder;
   - the defaults assigned only inside `if (env.IsDevelopment())`;
   - `JsonSerializer.Create().Deserialize<Envelope>(reader)` and `new JsonSerializer()` under a binder in the
     defaults;
   - a call whose own settings set `SerializationBinder = new DefaultSerializationBinder()`.

   `CookiePolicyTests` stay green after `IsConditional` moves to `StmtFacts`. Green: `Queries/JsonDefaults.cs`, the
   `HasBinder`/`IsBinderless` changes, `StmtFacts.IsConditional`. Self-scan 0.
4. **Self-scan and docs.** `./run .` (expected 0; record and fix anything found). README unchanged (448; no row added or
   moved between classes). Plan 37's Risks entries for the echo heuristic and `DefaultSettings`, and plan 39's two Risks
   entries triaged here, get "→ plan 43". The plans index gets a row for 43. Plan done. Self-scan 0.

## Accepted, not planned

- **Header shapes outside `IHeaderDictionary`:** `System.Web` never resolves in qlcheck's compilations, and a CORS
  write on `HttpResponseMessage` is server code only in .NET Framework Web API 2 (test doubles elsewhere); none in the
  corpus.
- **The cookie policy set in another project:** the probe confirms the Findings stay, but seeing it needs a helper's
  body in another compilation (ADR 0013). The messages keep their "tell the user" route.
- **Generic wrappers hide the Json.NET sink:** confirmed and left. The type is the caller's, in another method
  (ADR 0013).
- **`field-used-as-local` back-references through other objects:** no false positive in 2,112 files. A barrier for
  "any call on an object that was once handed `this`" needs a type-wide escape fact for a shape not seen.
- **`field-used-as-local` readers qlcheck cannot see (reflection, non-Razor markup, package generators):** no `.xaml`
  and no reflection on private fields in the corpus. XAML binds properties, and generators that read fields need an
  attribute, which D7 of plan 39 already skips.
- **`prefer-async-overload` noise beyond D9:** 1 Finding, and it is right, across about 1,800 async methods. Nothing to
  exempt. Framework gaps are plan 40's.
- **Noticed, not in either Risks section:** an echo through `Headers.TryGetValue("Origin", out var origin)` is not
  read as an `Origin` read, so an unchecked one is not reported (scratch probe; a false negative). It is left for a
  later plan if a real repository shows it.

## Risks

- **D1 trades a false positive for a false negative.** A guard that hands the request to an unrelated check
  (`IsInternal(context)`) now hides an unchecked echo. That form seems less common in echo middleware than the
  validator form, but this rests on judgment, not on corpus evidence: the corpus has no hand-written echo.
- **Default settings in another project** (a shared `JsonDefaults.Configure()` in a library) are still not seen, the
  same limit as the cookie policy.
- **`Unknown` default settings silence the row** for every `JsonConvert` call in that compilation (D4). In a project
  that sets `DefaultSettings` by method group only for casing, attribute-typed calls are no longer reported.

## Effort

About a day. Step 1 is an hour, step 2 is two to three hours (two branches in one test, plus a pack test), step 3 is
three to four hours (one cached query, a moved helper, two changed predicates), and docs take half an hour.
