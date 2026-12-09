# Revival review

Started 2026-12-03. One decision per Check still open in the plan 01 revival backlog (`01-placeholders/`), 148 in
all. Revive = goes into a numbered plan; Defer = stays in the backlog; Drop = moves to "Not worth reviving".

Finished 2026-12-05: 103 Revive, 43 Drop, 2 Defer. #1-55 were asked one by one; for #56-148 the user accepted the
recommendations. The Revive rows give about 99 new Checks: #47-49 become one, `logger-matches-type` folds into
`logger-generic-matches-type`, and `no-trace-write-line-if` widens the live `no-trace-write`.

| # | Theme | Check | Decision | Note |
|---|---|---|---|---|
| 1 | linq-collections | `collection-size-compare` | Revive | as planned |
| 2 | linq-collections | `filter-before-sort` | Revive | `Enumerable` only; skip `Queryable` (same SQL) |
| 3 | linq-collections | `generic-collection` | Revive | as planned |
| 4 | linq-collections | `no-array-covariance` | Revive | as planned; all implicit covariant array conversions |
| 5 | linq-collections | `no-array-for-params` | Revive | as planned; an inline empty array is reported too (fix: omit it); skip a single element whose type is itself the array type (removing it changes meaning) |
| 6 | linq-collections | `no-collection-copy-property` | Revive | as planned |
| 7 | linq-collections | `no-empty-collection-access` | Defer | park until the flow engine has reaching definitions → plan 39 (dropped, D1) |
| 8 | linq-collections | `no-multidimensional-array` | Drop | rectangular arrays are legitimate for grids and matrices |
| 9 | linq-collections | `no-obsolete-base-type` | Revive | as planned, `ApplicationException` included |
| 10 | linq-collections | `no-public-multidimensional` | Drop | same reason as #8: a rectangular array is a legitimate parameter type |
| 11 | linq-collections | `prefer-any` | Revive | widened: `Enumerable` and `Queryable`, with or without a predicate; whether EF `CountAsync() > 0` → `AnyAsync()` is in scope is left to the plan |
| 12 | linq-collections | `prefer-find` | Drop | small speed gain; ties code to `List<T>`; conflicts with the lookup Checks (plans 18, 20) |
| 13 | linq-collections | `prefer-generic` | Revive | creations + declared member types (fields, properties, parameters, returns); not locals |
| 14 | linq-collections | `prefer-index` | Drop | LINQ already indexes lists in O(1); taste only |
| 15 | linq-collections | `prefer-linked-list-ends` | Revive | as planned, `First()` and `Last()` |
| 16 | linq-collections | `readonly-collection-property` | Revive | exempt `init` and data classes (all members auto-properties: DTOs, request models, Options, records) |
| 17 | linq-collections | `single-orderby` | Revive | walk back through `Where`/`Select`; stop at `Take`, `Skip`, `GroupBy`, `Distinct` and similar |
| 18 | expressions | `datetime-utc` | Revive | default-on (D6); message suggests `DateTimeOffset.UtcNow`, or `DateTime.UtcNow` when the member must stay `DateTime` |
| 19 | expressions | `indexof-not-positive` | Revive | Symbol engine: BCL `IndexOf` only (string, `List<T>`, arrays, spans); mirrored forms too; message says to write "not at start" explicitly when meant |
| 20 | expressions | `no-datetime-now-timing` | Revive | default-on (D6); `DateTimeOffset.Now/UtcNow` too |
| 21 | expressions | `no-duplicate-cast` | Revive | as planned |
| 22 | expressions | `no-nan-compare` | Revive | as planned |
| 23 | expressions | `no-new-guid` | Revive | `new Guid()` and target-typed `new()` with no arguments; not `default(Guid)` |
| 24 | expressions | `prefer-char-overload` | Revive | as planned |
| 25 | expressions | `prefer-range` | Revive | CA1846 semantics (span overloads); reword the message to "pass `AsSpan(...)` instead of allocating a substring" |
| 26 | expressions | `prefer-string-create` | Revive | as planned |
| 27 | expressions | `regex-timeout` | Revive | Taint engine: the `input` argument as a sink next to `regex-dos`'s `pattern` sink, without `matchTimeout`/`NonBacktracking`; the plan must cover instance calls on a `Regex` built without a timeout |
| 28 | expressions | `regular-number-pattern` | Revive | decimal literals only (groups after the first are 3 wide); hex and binary not checked |
| 29 | expressions | `safe-cast` | Revive | widened: impossible casts/`as` via `object` or generics, plus `Cast<T>()`/`OfType<T>()` whose element type can never be `T` |
| 30 | expressions | `testable-clock` | Revive | opt-in, off by default (D6); message also covers UTC so it subsumes `datetime-utc` when enabled; skip tests and composition root |
| 31 | expressions | `timezone-id-direct` | Revive | `TimeZoneConverter.TZConvert` by symbol; .NET 6+ targets only; message mentions the ICU caveat |
| 32 | expressions | `use-unix-epoch` | Revive | as planned; message also mentions `DateTimeOffset.FromUnixTimeSeconds` |
| 33 | expressions | `valid-regex` | Revive | parse constant patterns with their options at analysis time; skip `[GeneratedRegex]` only if the plan confirms its generator error already reaches the user |
| 34 | keywords-enums | `enum-not-reserved` | Drop | rare; usually mirrors a wire protocol or file-format spec on purpose |
| 35 | keywords-enums | `escape-extension-keyword` | Drop | C# 14 compiler rejects it; vanishingly rare |
| 36 | keywords-enums | `escape-field-keyword` | Revive | the silent C# 14 meaning change; report only when a member or local named `field` exists |
| 37 | keywords-enums | `escape-partial-return` | Drop | C# 14 compiler rejects it; vanishingly rare |
| 38 | keywords-enums | `escape-scoped` | Drop | C# 11 compiler rejects it; vanishingly rare |
| 39 | keywords-enums | `flags-attribute-only-flags` | Revive | widened: (a) a value using a bit no single-bit member defines, (b) a multi-bit value written as a numeric literal instead of an OR of members |
| 40 | keywords-enums | `flags-initialized` | Revive | as planned |
| 41 | keywords-enums | `flags-none` | Revive | as planned |
| 42 | keywords-enums | `no-bitwise-non-flags` | Revive | only enums declared in the scanned source; skip enums from referenced assemblies |
| 43 | keywords-enums | `no-is-this` | Revive | Symbol engine; only `T` that derives from the containing type; interface tests not reported |
| 44 | types-equality | `comparable-equals` | Revive | require `Equals(object)` + `==`/`!=`; ordering operators optional; records exempt |
| 45 | types-equality | `equatable-sealed` | Revive | as planned; records and abstract classes exempt |
| 46 | types-equality | `equatable-value-type` | Revive | only structs that override `Equals(object)` (CA1066); `record struct` exempt |
| 47 | types-equality | `event-args` | Revive (merged) | one Check for #47-49: a public event on a public type (effective accessibility, like plan 08) uses `EventHandler`/`EventHandler<T>`, any `T`; the plan picks the surviving id |
| 48 | types-equality | `event-handler-signature` | Revive (merged) | into #47 |
| 49 | types-equality | `generic-event-handler` | Revive (merged) | into #47 |
| 50 | types-equality | `hashcode-immutable` | Revive | as planned |
| 51 | types-equality | `no-anonymous-unsubscribe` | Revive | as planned |
| 52 | types-equality | `no-delegate-subtraction` | Drop | real but very rare outside events |
| 53 | types-equality | `no-public-pointer` | Drop | rare outside interop; interop structs need public handle fields |
| 54 | types-equality | `suppress-finalize-needs-destructor` | Revive | as planned |
| 55 | types-equality | `type-name-not-namespace` | Revive | only namespaces declared in the scanned code (the CS0118 case); no fixed BCL list |
| 56 | api-design | `accessor-expected-field` | Revive | as planned; catches copy-paste bugs where `Width` reads `_height` |
| 57 | api-design | `argument-exception-name` | Revive | narrowed: only a `paramName` literal that names no parameter of the enclosing member (a typo); the "use `nameof`" half is the live `prefer-nameof` |
| 58 | api-design | `argument-order` | Revive | only when the argument is an identifier named exactly like a *different* parameter and the types are compatible |
| 59 | api-design | `auto-property` | Revive | redundant-code family; only when the field is used nowhere outside the two accessors (no `ref`/`out`, no other reads or writes) |
| 60 | api-design | `field-used-as-local` | Defer | needs dataflow across methods (L); parked with `no-empty-collection-access` → plan 39 |
| 61 | api-design | `group-overloads` | Drop | member order is style, not a bug |
| 62 | api-design | `implement-partial` | Drop | an unimplemented `partial void` is the feature's purpose; package generators supply implementations qlcheck can't see |
| 63 | api-design | `no-case-only-field-difference` | Drop | rare; C# is case-sensitive, so no error |
| 64 | api-design | `no-default-argument` | Drop | passing the default explicitly is often deliberate and pins behaviour if the default changes |
| 65 | api-design | `no-ignored-initial-value` | Revive | parameters only (not `out`/`ref`); reuse the liveness pass `unused-assignment` already has over the control-flow graph (plan 12) |
| 66 | api-design | `no-literal-localized-arg` | Drop | attribute-only detection fires almost only on WinForms; most projects aren't localized |
| 67 | api-design | `no-optional-parameter` | Drop | optional parameters are idiomatic; the real bug is the live `override-keeps-defaults` |
| 68 | api-design | `no-overlapping-overload` | Revive | as planned; the overload with an optional parameter can never be called with the default |
| 69 | api-design | `no-shadow` | Revive | locals and lambda/local-function parameters named exactly like a field or property of the containing type; primary-constructor and record positional parameters exempt |
| 70 | api-design | `no-shadow-outer-static` | Drop | rare |
| 71 | api-design | `no-write-only-property` | Revive | as planned (CA1044) |
| 72 | api-design | `omit-redundant-name` | Drop | style |
| 73 | api-design | `parameter-base-type` | Drop | full version is L for modest value; narrow version too rare |
| 74 | api-design | `parameter-name-matches-base` | Revive | as planned (CA1725); named arguments behave differently through base and derived references |
| 75 | api-design | `parameter-name-not-method` | Drop | naming taste |
| 76 | api-design | `prefer-params` | Drop | `__arglist` is practically extinct |
| 77 | api-design | `type-param-in-signature` | Drop | `GetValue<T>(string key)` is the idiomatic BCL shape |
| 78 | api-design | `unassigned-member` | Revive | private fields and private auto-properties never assigned; skip attributed members (`[JsonInclude]`, `[DataMember]`...); qlcheck doesn't surface CS0649 today, so fields may reuse it the way plan 02 reuses nullable warnings |
| 79 | api-design | `unused-type-parameter` | Revive | dead code; overrides and interface implementations exempt |
| 80 | api-design | `use-value-keyword` | Revive | as planned (S3237); skip accessor bodies that only throw |
| 81 | attributes | `attribute-usage` | Revive | abstract attribute bases exempt; `[AttributeUsage]` inherited from a base in source counts as present |
| 82 | attributes | `blazor-query-param-type` | Revive | by symbol; add `DateOnly`/`TimeOnly` (and their nullable/array forms) to the allowed set on .NET 8+ targets; the unsupported type throws at runtime |
| 83 | attributes | `caller-info-last` | Revive | as planned; a caller-info parameter before another optional parameter gets filled by positional arguments by mistake |
| 84 | attributes | `coverage-exclusion-reason` | Revive | as planned; stops an agent quietly excluding code to get past the opt-in `coverage` Check |
| 85 | attributes | `debugger-display-member` | Drop | a typo only affects the debugger view, never runtime; M-size parsing for little payoff |
| 86 | attributes | `default-parameter-value` | Drop | rare legacy interop attribute; C# `= value` defaults replace it |
| 87 | attributes | `js-invokable-public` | Revive | by symbol (`Microsoft.JSInterop.JSInvokableAttribute`); Blazor can't call a non-public method at runtime |
| 88 | attributes | `no-datetime-primary-key` | Revive | `[Key]` by symbol; the `Id`/`<Type>Id` naming convention counts only when a `DbSet<T>` for the type exists in the compilation |
| 89 | attributes | `no-expected-exception` | Revive | by symbol (MSTest/NUnit); `[ExpectedException]` passes if any line throws, the arrange step included |
| 90 | attributes | `no-explicit-caller-info` | Revive | exempt forwarding the current method's own caller-info parameter, and `nameof(...)` passed to `[CallerMemberName]` (the `OnPropertyChanged(nameof(Other))` pattern) |
| 91 | attributes | `no-inline-suppression` | Revive | `[SuppressMessage]`/`[UnconditionalSuppressMessage]`, plus `#pragma warning disable` only when it disables a diagnostic qlcheck itself reports (e.g. plan 02's nullable Checks); message stays in step with ADR 0008 |
| 92 | attributes | `no-optional-ref` | Drop | rare legacy interop attribute; no modern use |
| 93 | attributes | `no-thread-static-initializer` | Revive | as planned; the initializer runs on the first thread only |
| 94 | attributes | `obsolete-needs-reason` | Revive | as planned; the message tells callers what to use instead |
| 95 | attributes | `optional-attribute-pair` | Drop | rare legacy interop attribute; C# `= value` defaults replace it |
| 96 | attributes | `pure-returns-value` | Drop | `[Pure]` belongs to the abandoned Code Contracts; rare |
| 97 | attributes | `serialization-callback` | Drop | formatter-era callbacks, same reasoning as the already-dropped `optional-field-deserialize`/`iserializable-correct`; rare |
| 98 | attributes | `single-key-attribute` | Revive | `Key` by symbol (`System.ComponentModel.DataAnnotations`); EF Core rejects several `[Key]` attributes as a composite key when it builds the model |
| 99 | attributes | `sta-thread` | Drop | WinForms templates already add `[STAThread]`; rare, and the fixture needs WinForms stubs |
| 100 | attributes | `thread-static-on-static` | Revive | as planned; the attribute is silently ignored on an instance field |
| 101 | attributes | `wrap-native-method` | Drop | CA1401 library-design guideline; rare outside interop code |
| 102 | aspnet-ef | `client-evaluated-default` | Revive | as planned; `HasDefaultValue(DateTime.UtcNow)` is evaluated once at model build, so every row gets the same value |
| 103 | aspnet-ef | `controller-route` | Drop | action-level templates without a class `[Route]` are valid; consistency preference only |
| 104 | aspnet-ef | `default-value-type` | Drop | EF model validation rejects a mistyped default at startup with a clear message |
| 105 | aspnet-ef | `dynamic-sql` | Revive | as planned; kept alongside `sql-injection` (judges the API choice, fires without taint); constant SQL not reported |
| 106 | aspnet-ef | `http-verb-attribute` | Revive | `[ApiController]` classes only; skip `[NonAction]`, overrides and static methods |
| 107 | aspnet-ef | `migration-narrow-column` | Revive | exempt when a `Sql(...)` call comes before the `AlterColumn` in the same `Up` |
| 108 | aspnet-ef | `model-binding` | Revive | narrowed: `Request.Query[...]`/`Request.Form[...]` with a constant key inside a controller action; `Request.Body` and headers not reported |
| 109 | aspnet-ef | `no-backslash-route` | Revive | as planned |
| 110 | aspnet-ef | `no-rooted-action-route` | Revive | message asks the author to confirm intent; overriding the prefix can be deliberate |
| 111 | aspnet-ef | `required-value-input` | Revive | Compilation engine; only types used as controller action inputs (minimal-API parameters too, if cheap) |
| 112 | aspnet-ef | `sql-keyword-whitespace` | Revive | as planned; reuse `SqlText.cs` |
| 113 | async-threading | `begin-invoke-end-invoke` | Revive | reworded: do not use delegate `BeginInvoke` (throws `PlatformNotSupportedException` on .NET Core; use `Task.Run`); skip `Control`/`Dispatcher.BeginInvoke` |
| 114 | async-threading | `configure-await-false` | Revive | opt-in, off by default; only in non-test compilations with no entry point |
| 115 | async-threading | `prefer-awaitable` | Revive | `.Result`/`.Wait()` on a `Task` inside async methods and lambdas; `GetAwaiter().GetResult()` stays with live `no-blocking-async`; the "sync overload when an `...Async` exists" half is deferred → plan 39 (`prefer-async-overload`) |
| 116 | async-threading | `prefer-cancellation-token` | Revive | as planned (CA2016): only when a token is in scope and an overload takes one |
| 117 | async-threading | `use-lambda-parameter` | Revive | as planned |
| 118 | async-threading | `validate-before-async` | Drop | callers almost always await at once, so the deferred exception surfaces in the same place |
| 119 | async-threading | `validate-before-yield` | Revive | public and protected members; validation in an iterator waits until enumeration |
| 120 | security-config | `cookie-httponly` | Revive | ASP.NET Core `CookieOptions` only; report a missing `HttpOnly`, not an explicit `false` (a visible choice, e.g. an XSRF cookie the SPA reads); one parameterised handler shared with `cookie-secure` |
| 121 | security-config | `cookie-secure` | Revive | same shape as `cookie-httponly` for `Secure`; no global-policy reading in v1; message names `CookiePolicyOptions.Secure = Always` |
| 122 | security-config | `csrf-enabled` | Revive | `[IgnoreAntiforgeryToken]` and `.DisableAntiforgery()` by symbol; judgment-call message (fine for bearer-token APIs), like `jwt-strong-signature` |
| 123 | security-config | `hardcoded-ip` | Revive | as planned: exclude loopback, `0.0.0.0`, `::`, broadcast, documentation ranges, version contexts; skip test files |
| 124 | security-config | `no-cleartext-protocol` | Revive | `http://`, `ftp://`, `telnet://` literals and `SmtpClient.EnableSsl = false`; exclude loopback, `*.local`, XML namespace/schema URIs, `example.*`, attribute arguments, test files |
| 125 | security-config | `no-weak-tls` | Revive | by symbol: `Ssl2`, `Ssl3`, `Tls`, `Tls11`; suggest `Tls12 \| Tls13` or `SslProtocols.None` (OS default) |
| 126 | security-config | `no-world-accessible-file` | Revive | narrowed to world-writable: `UnixFileMode.OtherWrite`, Everyone/`WorldSid` write/modify/full control; 0644/0755 not reported |
| 127 | security-config | `no-xxe` | Revive | .NET Core semantics: `DtdProcessing.Parse` or a non-null `XmlResolver`; no overlap with taint `xml-injection` |
| 128 | security-config | `request-size-limit` | Revive | narrowed to unbounded bodies: `[DisableRequestSizeLimit]`, `MaxRequestBodySize = null`; no size threshold |
| 129 | security-config | `restrict-deserialized-types` | Revive | repurposed: Newtonsoft `TypeNameHandling` other than `None` with no `SerializationBinder`; the `BinaryFormatter` part dropped (SYSLIB0011, removed in .NET 9; untrusted flows are `deserialization-injection`); id and message to be reworded |
| 130 | security-config | `restrictive-csp` | Revive | narrowed to `script-src`/`default-src`: `'unsafe-eval'`, `'unsafe-inline'`, bare `*`; fluent CSP builders later |
| 131 | security-config | `verify-server-certificate` | Revive | by symbol: an accept-all callback (every return constant `true`) on the four callback properties, plus `DangerousAcceptAnyServerCertificateValidator` |
| 132 | crypto | `no-custom-crypto` | Drop | rare; most `HashAlgorithm` subclasses are non-security checksums (CRC32, xxHash) |
| 133 | crypto | `no-insecure-random` | Drop | covered by live `unpredictable-random` (which may itself be too broad: follow-up) |
| 134 | crypto | `secure-cipher-mode` | Revive | `CipherMode.ECB`, `EncryptEcb`/`DecryptEcb`, `RSAEncryptionPadding.Pkcs1` for encryption, `rsa.Encrypt(data, false)`; `PaddingMode.None` not reported |
| 135 | crypto | `strong-crypto-key` | Revive | key sizes only (RSA/DSA < 2048, EC < 224), constant-evaluated, thresholds in `Thresholds.cs`; PBKDF2 iterations later, next to `password-salt` |
| 136 | crypto | `unpredictable-iv` | Revive | as planned, plus `CreateEncryptor(key, constantIv)` |
| 137 | crypto | `validate-xml-signature` | Revive | `SignedXml.CheckSignature()` with no arguments (trusts the embedded key); a discarded result stays with live `unused-return` |
| 138 | logging | `logger-generic-matches-type` | Revive | `ILogger<T>` constructor/primary-constructor parameter where `T` isn't the containing type (copy-paste bug); fixture stubs `ILogger<T>` |
| 139 | logging | `logger-matches-type` | Revive (merged) | into `logger-generic-matches-type`: `CreateLogger<T>()`, `CreateLogger(typeof(T))`, `GetLogger(typeof(T))`; `CreateLogger("literal")` not reported |
| 140 | logging | `logger-name` | Drop | naming preference; `_logger` is the template convention |
| 141 | logging | `logger-private-static` | Drop | rare in DI code; live `field-private` covers non-private ones |
| 142 | logging | `no-trace-write-line-if` | Revive (merged) | into live `no-trace-write`: add `WriteIf`/`WriteLineIf` |
| 143 | uri | `no-hardcoded-uri` | Drop | well-known endpoints are legitimately constant; risky literals covered by `hardcoded-ip`/`no-cleartext-protocol` |
| 144 | uri | `uri-not-string-argument` | Drop | CA2234 churn; string overloads are fine |
| 145 | uri | `uri-overload-calls-uri` | Drop | precise but rare |
| 146 | uri | `uri-parameter-not-string` | Drop | CA1054 framework-design guideline |
| 147 | uri | `uri-property-not-string` | Drop | CA1056; DTOs/Options keep string URLs on purpose |
| 148 | uri | `uri-return-not-string` | Drop | CA1055; same reasoning |
