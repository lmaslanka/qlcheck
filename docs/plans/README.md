# Plans

Agreed 2026-10-29. Each plan states its dependencies and records its resolved decisions. Land them in this order.

| # | Plan | Depends on | ADR |
|---|---|---|---|
| 00 | [Compilation fidelity](00-compilation-fidelity.md): global usings, csproj `Nullable`/`OutputType`, ASP.NET reference pack | none | 0011 |
| 01 | [Placeholder cleanup](01-placeholder-cleanup.md): remove 176 name-only checks (509 → 333) and add guards. [Triage](01-placeholder-triage.md) and [revival plans by theme](01-placeholders/) | 00 | none |
| 05 | [Secrets](05-secrets.md): C# detectors, then a `config` Language (phase 2) | 01 | 0012 |
| 02 | [Nullable](02-nullable.md): the compiler's nullable warnings as Checks | 00 | none |
| 03 | [Taint and flow](03-taint-flow.md): taint followed within each method over the control-flow graph | 00 | 0013 |
| 04 | [Duplication](04-duplication.md): `duplicate-code` and a real `identical-method` | none | none |
| 06 | [Architecture](06-architecture.md): `.qlcheck_architecture` Constraints | 00 | 0014 |
| 07 | [Redundant null checks](07-redundant-null-check.md): `redundant-null-check` on never-null method results | 02 | none |
| 08 | [Public API visibility](08-public-api-visibility.md): `no-list-in-public-api`, `no-public-const` and `exception-public` judge reachability like the compiler | none | none |
| 09 | [Output review fixes](09-output-review-fixes.md): one handler per row, precise matchers, honest `identical-method` advice, case-sensitive built-in ignores, runtime-only references | 08 | none |
| 10 | [Checker precision, round 2](10-checker-precision.md): `commented-code` parses comments, `disposable-pattern` exemptions, `magic-literal-shared` usable consts and sinks, `test-has-assertion` follows helpers, `no-nested-generic-signature` visibility, `prefer-linq` advice | 09 | none |
| 11 | [SDK source generators](11-sdk-source-generators.md): compilations run the installed SDK's generators (`[GeneratedRegex]` and others), never a package's | 00 | 0015 |
| 12 | [Shared handlers](12-shared-handlers.md): the 21 baselined groups get one handler per row; 37 rows get real code, 9 are removed or merged (335 → 326) | 09 | none |
| 13 | [Self-scan cleanup](13-self-scan-cleanup.md): fix the review's valid Findings, suppress deliberate ones, coverage cache in the user cache folder, triage the four large groups (self-scan 381 → 167; four plan 14 candidates) | 10, 11, 12 | none |
| 14 | [Checker precision on test code](14-test-code-precision.md): `dispose-created` skips writers and streams that release nothing, `string-concat` skips brace-bearing and literal-only joins, `magic-literal` counts per test method (self-scan 167 → 0) | 13 | none |
| 15 | [Finish incomplete checks](15-finish-incomplete-checks.md): real predicates for `no-plaintext-password` (fast hash of a password, plaintext on EF entities) and `password-salt` (constant salt in a KDF); `no-trace-write`, `no-weak-hash`, `no-unsafe` and `no-async-identifier` cover what their messages say; `robust-cipher` drops MD5 (self-scan stays 0) | 14 | none |
| 16 | [Redundant collection lookups](16-redundant-collection-lookups.md): `redundant-contains-guard`, `double-dictionary-lookup` (self-scan stays 0) | 15 | none |
| 17 | [Exceptions that lose their cause](17-exception-loses-cause.md): `exception-loses-cause`; qlcheck's two cases fixed (self-scan stays 0) | 16 | none |
| 18 | [Lookups, the precise Checks](18-precise-lookup-checks.md): glossary terms Lookup, Required/Optional lookup (required = `Single`); `prefer-single`, `vague-lookup-exception`, `options-validate-on-start` (self-scan stays 0) | 16 | none |
| 19 | [Redundant code, round 2](19-redundant-code.md): `redundant-empty-guard`, `redundant-type-test`, `redundant-task-wrap`; revives `redundant-null-forgiving`, `redundant-cast`, `redundant-to-array` (qlcheck's three cases fixed; self-scan stays 0) | 16 | none |
| 20 | [Lookups, the judgment calls](20-lookup-judgment-checks.md): `lookup-silent-fallback`, `catch-hides-failure` (self-scan stays 0) | 18 | none |
| 21 | [`!` where nullable warnings are off](21-null-forgiving-needs-nullable.md): revives `null-forgiving-needs-nullable` (self-scan stays 0) | 19 | none |

Bug fixes found while drafting the revival plans. Drafted and agreed 2026-12-08; they land before plan 22.

| # | Plan | Depends on | ADR |
|---|---|---|---|
| 33 | [Compilation fidelity, round 2](33-compilation-fidelity-2.md): Web/Worker/BlazorWebAssembly SDKs default `OutputType` to Exe; parse with the project's `<LangVersion>` (and, open, its preprocessor symbols) | 21, 00 | 0011 (amended) |
| 34 | [Live Check fixes](34-live-check-fixes.md): `no-blocking-async-function`, `restrict-cors`, `robust-cipher`, `sql-injection` (`SqlQueryRaw`), `prefer-nameof`, `float-equality` on NaN; ADR 0008 on `[SuppressMessage]` | 33, 03, 12, 15 | 0008 (corrected) |

Revival plans, drafted 2026-12-08 from the [revival review](revival-review.md) (one theme file each, plan 01 D9; `uri.md` revives nothing). All agreed 2026-12-08; plan 24 split into 24a and 24b (its D1).

| # | Plan | Depends on | ADR |
|---|---|---|---|
| 22 | [Attributes](22-revive-attributes.md): 13 Checks (`attribute-usage`, `caller-info-last`, `obsolete-needs-reason`, `no-inline-suppression`, the `[ThreadStatic]` pair, EF and Blazor attributes; self-scan stays 0) | 34 | none |
| 23 | [Keywords and enums](23-revive-keywords-enums.md): 6 Checks (`escape-field-keyword`, four `[Flags]` Checks, `no-is-this`; self-scan stays 0) | 22 | none |
| 24a | [The clock and regex](24a-revive-clock-regex.md): 7 Checks (the clock, regex); `testable-clock` opt-in via `!id`; the target-framework gate; self-scan stays 0 | 23, 03 | none |
| 24b | [Casts, numbers and strings](24b-revive-casts-numbers-strings.md): 9 Checks (casts, numbers, strings); self-scan stays 0 | 24a | none |
| 25 | [LINQ and collections](25-revive-linq-collections.md): 12 Checks (`prefer-any`, `single-orderby`, array covariance, read-only collection properties); self-scan stays 0 | 24b, 19 | none |
| 26 | [Logging](26-revive-logging.md): `logger-generic-matches-type`; `no-trace-write` gains `WriteIf`/`WriteLineIf`; self-scan stays 0 | 25, 15 | none |
| 27 | [Types, equality and events](27-revive-types-equality.md): 8 Checks (#47-49 merged into `generic-event-handler`); qlcheck's three namespace-named types renamed; self-scan stays 0 | 26, 08 | none |
| 28 | [API design](28-revive-api-design.md): 12 Checks; the liveness pass shared as `Dataflow/Liveness.cs`, member references as `Queries/MemberReferences.cs`; self-scan stays 0 | 27, 12 | none |
| 29 | [ASP.NET Core and EF Core](29-revive-aspnet-ef.md): 9 Checks (routes, actions, request models, SQL text, migrations); shared `Controllers`, `RouteTemplates` and `RequestInputs` queries, checked against the real reference pack; self-scan stays 0 | 28, 19 | none |
| 30 | [Security configuration](30-revive-security-config.md): 12 Checks (TLS, cookies, certificates, XXE, CSP, `hardcoded-ip`; `restrict-deserialized-types` revived as `json-type-name-handling`); shared `SetValues` and `ObjectSetup` queries; self-scan stays 0 | 29 | none |
| 31 | [Async and threading](31-revive-async-threading.md): 6 Checks (`begin-invoke-end-invoke` revived as `no-delegate-begin-invoke`); `configure-await-false` opt-in; shared `LibraryCode` query; self-scan stays 0 | 30, 24a, 19 | none |
| 32 | [Cryptography](32-revive-crypto.md): 4 Checks (`strong-crypto-key`, `unpredictable-iv`, `secure-cipher-mode`, `validate-xml-signature`) in `CryptoPatterns`; shared `FixedBytes.IsFixedValue`; AEAD nonces a follow-up; self-scan stays 0 | 31, 30, 15 | none |

Follow-up plans, drafted 2026-12-08 from the follow-ups plans 28-34 recorded. Agreed 2026-12-09 with every recommendation, except plan 36 D8 (the alternative: two API gates in that plan). Land them in order.

| # | Plan | Depends on | ADR |
|---|---|---|---|
| 35 | [Crypto follow-ups](35-crypto-follow-ups.md): `unique-aead-nonce`; `FixedBytes` sees `AsSpan` writes and `stackalloc` (fixes an `unpredictable-iv` false positive); `unpredictable-random` only in a security context; `jwt-strong-signature` reports known-weak algorithms; self-scan stays 0 | 32, 05, 30 | 0008 (amended) |
| 36 | [Advice the language version can compile](36-language-version-gate.md): `CSharpFeatures.Allow` beside 24a's framework gate; 11 rows reword or skip advice the oldest target's C# version cannot compile (`init`/`required` also need their framework types); `double-dictionary-lookup`'s `GetValueOrDefault` and `redundant-contains-guard`'s `TryAdd` gated by target framework | 33, 24a | none |
| 37 | [Security follow-ups in C# code](37-security-follow-ups.md): Json.NET sink for `deserialization-injection` where the type turns type names on by attribute and no binder is visible; `restrict-cors` on hand-written `*` and echoed-`Origin` headers and `CorsPolicy`; cookie rows read the global `CookiePolicyOptions` | 32, 30, 34, 03 | none |
| 38 | [Security Checks in config files](38-config-security-checks.md): `config-cleartext-protocol` (single-label hosts, listen-address and schema keys, `Development` files and test paths skipped); the URL test shared as `Qlcheck.Network` (L10); `ConfigLanguage` runs a rule table, the secret rules one rule | 32, 30, 05 | 0012 (amended) |
| 39 | [The deferred dataflow Checks](39-deferred-dataflow-checks.md): `field-used-as-local` (per-member liveness of a field of `this`, calls on `this` and `await` as barriers), `prefer-async-overload` (twins gated by target framework); `no-empty-collection-access` dropped; `Liveness` follows exceptions into `catch` (fixes an `unused-assignment` and a `no-ignored-initial-value` false positive); shared `AsyncFunctions` and `Overloads` queries; self-scan stays 0 | 28, 31 | none |

Second round of follow-ups, drafted 2026-12-09 from plans 35-39's Risks and deferred items. All agreed 2026-12-09 (run-plans, every recommendation). Land
41 before 40 (plan 40 adds older wordings to messages plan 41 changes), then 42, then 43.

| # | Plan | Depends on | ADR |
|---|---|---|---|
| 40 | [Advice every target framework has, round 2](40-framework-gate-2.md): a generated, checked-in index of when each platform API appeared replaces the hand tables (`NewerTwins`, `NetCore20Types`, `TargetFrameworks`' named constants); `ApiAvailability` gains .NET Framework; 12 message rows reworded below their API; CS8618's `required` sentence cut where it cannot compile | 36, 39, 24a; after 41 | none (binding fidelity recorded as a future ADR) |
| 41 | [Crypto precision, round 2](41-crypto-precision-2.md): `unpredictable-random` skips time, delay and comparison uses; `unique-aead-nonce` reports a nonce reused across a loop; element `++` counts as a write (fixes a false positive in three rows); `EdDSA` is strong | 35 | none |
| 42 | [More security rows in config files](42-config-security-rows.md): `config-restrictive-csp` (IIS `<customHeaders>`), `config-verify-server-certificate`, `Encrypt=False` under `config-cleartext-protocol`; `amqp`, `mqtt`, `redis` for both Languages; OpenAPI and Helm doc links skipped; the CSP judgment shared as `Qlcheck.Network.ContentSecurityPolicy`; `<customHeaders>` entries named by header (a secret there now reports); `<httpCookies>` and `MaxRequestBodySize: null` dropped | 39, 38, 30, 05 | 0012 (amended) |
| 43 | [Precision fixes from plans 37 and 39's risks](43-precision-from-risks.md): `restrict-cors` echo checks via a validator or a `bool` local; `JsonConvert.DefaultSettings` binders; the duplicate `IServiceCollection` test stub; the other risks accepted | 37, 39 | none |

Out of scope by decision: taint across methods or files, abstract interpretation, symbolic execution, dependency (SCA) and licence scanning, cohesion metrics, scanning git history for secrets.
