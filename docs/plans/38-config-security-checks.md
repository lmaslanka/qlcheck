# Plan 38: security Checks in config files

Status: Done 2026-12-09 (agreed 2026-12-09, drafted 2026-12-08) · Depends on: 32 (chain order: the last revival plan landed); 30 (`no-cleartext-protocol`
and `CleartextProtocolPattern`, whose host lists step 1 moves out of the C# Language; its D17 and "Config fit"
deferred this plan); 05 (the `config` Language, ADR 0012). Coordinate with 37: if 37 edits `CleartextProtocolPattern`
or its host lists, the later of the two plans rebases step 1.

## Progress

- **Step 1, `Qlcheck.Network.CleartextUrls`:** `Host(value)` and `IsNamespaceHost(host)` in
  `src/Qlcheck/Network/CleartextUrls.cs`, the schemes, local hosts and suffixes, example domains and namespace hosts
  moved unchanged from `CleartextProtocolPattern`, which calls both and keeps its C# contexts. L10 in
  `LayeringTests.cs` (no baseline). `CleartextUrlsTests` (17); `CleartextProtocolPatternTests` and the C# fixtures
  unchanged and green. Self-scan 0.
- **Step 2, config rule table:** `ConfigFile(Path, Name, Text, Entries, IsTest)`, `ConfigHit(Id, Line, Column,
  Detail)` and `ConfigRule(Ids, Find)`; `ConfigLanguage.Execute` reads each file once and runs `Rules`, skipping a
  rule none of whose ids is selected, through an internal static overload that takes the rule list. The secret rule
  is `ConfigSecretRules.Rule`: today's classification, `CheckFor` and raw-text pass, whose "line already hit" test sees
  only its own hits; `Classify`, `ClassifyLine`, `CheckFor` and `Find` are now private, and `ConfigLanguage` no longer
  names `Qlcheck.Secrets`. Header comment rewritten. Two `ConfigLanguageTests` against a stub rule; the skip test
  failed red on its call count, the private-key test is a guard (the secret rule owns its pass, so it held on the
  scaffold too). **Change from the design:** `ConfigSecretRules.Find` is private behind `ConfigSecretRules.Rule`
  (the rule carries its ids beside the function, which the skip needs). Every existing config test unchanged and
  green. Self-scan 0.
- **Step 3, `config-cleartext-protocol`:** `ConfigCleartextRule.Rule`, second in `ConfigLanguage.Rules`: an entry
  whose value `CleartextUrls.Host` accepts, not a namespace host, not a single-label host (`Uri.CheckHostName` is
  `Dns` and the host has no `.`, so an IPv6 literal still counts), not under a skipped key, outside test paths and
  `Development` files; finding at the entry, no detail. The row in `Languages/Config/checks.json` (the plan's
  message), its `fixtures.json` pair (path `appsettings.json`), `CatalogTests.ConfigEnabledCount` 4 → 5 and
  `QlcheckAppTests`' "Checks run" 442 → 443. `ConfigCleartextRuleTests`: 7 reported (JSON, `<add>`, `<endpoint>`,
  `NuGet.config`, compose `- KEY=VALUE`, OpenAPI `- url:`, `ftp://`), 17 quiet, the tracked `.env` and a Development
  file that still reports its secret; `ConfigCliTests` gains the `//` comment and the `"_qlcheck"` property (D11).
  **Changes from the design:** key sections split on `__` as well as `:`, so the environment-variable forms
  (`Kestrel__Endpoints__Http__Url` in a compose list or `.env`) get the D7 skip as .NET configuration reads them
  (the plan's "last `:`-segment" would have missed them); a `Development` name segment is split on `.`, `-` and
  `_` (`values-development.yaml` counts, no other name does); in XML the finding is at the attribute, where
  `XmlConfigReader` places every attribute entry (the secret rows do the same). A mutation run (skips removed)
  fails all 11 quiet cases that depend on a skip. Self-scan 0.
- **Step 4, self-scan and docs:** `./run .` 0 (the repository still has no file the `config` Language claims).
  ADR 0012 amended as listed (the mirror rule names `config-cleartext-protocol`, `Qlcheck.Network` and L10, the
  rule-table bullet, the trade-off). README: 446 checks, the Config row 5 "Hard-coded secrets and clear-text URLs",
  "How it's built", and the config suppression forms with the `"_qlcheck"` property (D11) under "Suppressing a
  finding". Plan 30's "Config fit" bullet and D17 point here; the plans index row names the skips. **Change from the
  design:** README went 445 → 446, not 444 → 445: plan 35 had already added a row. Plan done.

## Goal

Give the `config` Language its first non-secret Check, `config-cleartext-protocol`: a clear-text URL (`http://`,
`ws://`, `ftp://`, `telnet://`) to a real, non-local host in a configuration file. In a .NET service the base URLs
of the APIs it calls, its WCF endpoints, NuGet package sources and webhook targets live in `appsettings*.json`,
`*.config`, compose and Helm YAML, and `.env`, not in C# literals, so the C# `no-cleartext-protocol` misses most of
them.

```json
{ "Payments": { "BaseUrl": "http://payments.corp.io/api" } }     // config-cleartext-protocol
```
```xml
<add key="nuget.internal" value="http://nuget.corp.io/v3/index.json" />   <!-- config-cleartext-protocol -->
```

No config analogue of `hardcoded-ip` (D2): configuration is where the C# message sends an address.

Acceptance:
- Red-first tests for each reported and skipped shape below, in every format the `config` Language reads; a bad and a
  good fixture in `tests/Qlcheck.Tests/Languages/Config/fixtures.json`.
- C# results byte-for-byte unchanged (step 1 is a move).
- Counts +1: Config 4 → 5, enabled by default.
- Self-scan 0: qlcheck's repository has no file the `config` Language claims (checked 2026-12-08: `git ls-files` and
  `find` list no `appsettings*.json`, `*.config`, `*.yml`, `*.yaml` or `.env*`), and the fixtures live inside
  `fixtures.json`, which is not claimed.

## Current state

- **The brief's source, plan 30.** Its "Config fit" bullet (`docs/plans/30-revive-security-config.md:91-95`) keeps
  `hardcoded-ip` and `no-cleartext-protocol` C#-only because "config is also where addresses and URLs belong", and
  points at D17. D17 itself (`30-revive-security-config.md:374-377`) lists different analogues: `<httpCookies
  httpOnlyCookies="false" requireSSL="false">`, `"MaxRequestBodySize": null`, a CSP in `<customHeaders>`. Those are
  not this plan (D9).
- **Ids are unique across Languages, in code.** `CheckDiscovery.All` throws on a second Check with the same id
  (`src/Qlcheck/Run/CheckDiscovery.cs:14-23`); ADR 0012 fixes the `config-` prefix and calls it hard to reverse
  (`docs/adr/0012-config-files-are-a-language.md:12-15`). Plan 05 phase 2 mirrored the C# ids with the prefix and
  without `no-` (`no-hardcoded-jwt-secret` → `config-hardcoded-jwt-secret`, `docs/plans/05-secrets.md:111-115`). So
  "the same id from a second Language" is not open without amending ADR 0005 and 0012 and the throw (D1).
- **What `config` reads.** Bare file names below are in `src/Qlcheck/Languages/Config/`. `ConfigLanguage.FormatOf`
  (`ConfigLanguage.cs:95-115`) claims `appsettings*.json` (`:97`, prefix and extension), every `*.config` (web,
  app, `NuGet.config`, `nlog.config`), every `*.yml`/`*.yaml` (compose, Helm, Kubernetes, CI workflows, OpenAPI),
  and `.env`/`.env.*` only when git tracks them (`:42`, `:118-134`). `launchSettings.json` and other JSON are not
  claimed, so its `applicationUrl` is never read and needs no exemption.
- **Readers** yield `ConfigEntry(KeyPath, Value, Line, Column, IsConnectionString)` (`Readers/ConfigEntry.cs:6`),
  string values only: JSON emits only `String` tokens (`Readers/JsonSettingsReader.cs:9`, `:81`); XML maps
  `<add key value>` to the key, other attributes to `element:attribute`, element text to `element`, and already
  drops `xmlns` and `xmlns:*` attributes (`Readers/XmlConfigReader.cs:91`); YAML skips flow collections, anchors
  and tags (`Readers/YamlReader.cs:7`). A URL is a string, so no reader needs a change; the string-only limit plan
  30 D17 names matters only for `null`/boolean settings.
- **`Execute` is secrets-shaped.** It maps every hit's `SecretKind` through `ConfigSecretRules.CheckFor`
  (`ConfigLanguage.cs:48-58`, `:54`), builds the message from `SecretHit.Detail` (`:60`), and `Hits` runs a
  raw-text pass for token formats on lines no entry reported (`:63-83`, `:72-80`). `CheckFor`'s default arm maps
  any other kind to `config-hardcoded-secret` (`ConfigSecretRules.cs:34-40`), so a non-secret rule cannot ride the
  `SecretKind` enum.
- **Catalog.** `ConfigCatalog.Checks` reads id and message rows from the embedded `checks.json`
  (`ConfigCatalog.cs:17`, `:28`); `ConfigCheck` has no `EnabledByDefault` override (`ConfigCheck.cs:6-12`), so it
  takes `ICheck`'s `true` (`src/Qlcheck/Checks/ICheck.cs:9`). Each of the four messages ends with the suppression
  clause in each format's comment syntax (`checks.json`). The enabled count test holds `ConfigEnabledCount = 4`
  (`tests/Qlcheck.Tests/Catalog/CatalogTests.cs:18`).
- **The C# rows.** `hardcoded-ip` (`Languages/CSharp/Catalog/checks.json:415-416`) says "Read it from configuration
  (`appsettings.json`, an environment variable)". `no-cleartext-protocol` (`checks.json:687-688`) names no place.
  `CleartextProtocolPattern` keeps its URL test Roslyn-free but private in the C# Language: schemes
  (`CleartextProtocolPattern.cs:33`), local hosts and suffixes (`:35`, `:37`), example domains (`:39`), namespace
  hosts (`:41-44`), `CleartextHost` (`:77-80`), `IsLocal` (`:82-86`), `IsNamespaceHost` (`:88-89`). Its other
  exemptions are C# contexts (`XNamespace`, `System.Xml` parameters, `...Namespace` consts, attribute arguments).
  Both rows skip test files and generated code (`SecurityFiles.cs:8`, plan 30 D1).
- **Layering.** L8 forbids `Languages/Config/` from using `Qlcheck.Languages.CSharp` and points shared logic to a
  Language-neutral namespace (`tests/Qlcheck.ArchitectureTests/Rules/LayeringTests.cs:55-58`, `:109-113`); L7 keeps
  `Qlcheck.Secrets` free of qlcheck and Roslyn (`:50-53`, `:103-106`). So the config rule cannot call
  `CleartextProtocolPattern`.
- **Suppression in JSON.** `Suppressions` matches `qlcheck-ignore:` anywhere on the finding's line or the line above
  (`src/Qlcheck/Run/Suppressions.cs:48-49`, `:59`), and `JsonSettingsReader` skips comments, so a `//` comment
  works in `appsettings.json` (`tests/Qlcheck.Tests/Languages/Config/ConfigCliTests.cs:26`). Plan 05 recorded that
  strict JSON consumers reject it (`05-secrets.md:539-540`). A property on the line above whose value holds the
  comment text also matches, since the match is on raw text.
- **`Uri.TryCreate` on config shapes** (probe, 2026-12-08, .NET 10): `http://*:5000`, `http://+:80` and
  `;`-joined lists (`http://0.0.0.0:5000;https://0.0.0.0:5001`) do not parse; `http://[::]:80` parses with host
  `[::]`; `http://api:8080` parses with the single-label host `api`; an `xsi:schemaLocation` pair
  (`"http://a.example.io/x http://b.example.io/y.xsd"`) parses as one URI with host `a.example.io`.
- **Test paths.** The config Language already computes `TestPaths.IsTest` per file (`ConfigLanguage.cs:65`;
  `src/Qlcheck/Scan/TestPaths.cs:10`, a path containing `Test`). `bin/` and `obj/` (where build copies of
  `appsettings.json` land) are default ignores (`src/Qlcheck/Scan/IgnorePatterns.cs:35-39`).
- **Docs.** README: 444 checks (`README.md:54`, `:187`), the Config row "4, hard-coded secrets" (`:199`), "How it's
  built" says the `config` Language scans for hard-coded secrets (`:337-338`).

## Design

### 1. The shared URL test: `Qlcheck.Network`

`src/Qlcheck/Network/CleartextUrls.cs`, Roslyn-free and depending on nothing else in qlcheck (new layering rule L10,
as L7 for `Secrets`):

- `Host(string value) → string?`: the host when the whole value parses as an absolute URI (`UriKind.Absolute`) with a
  non-empty host, a clear-text scheme (`http`, `ftp`, `telnet`, `ws`) and a host that is not local (`localhost`,
  `0.0.0.0`, `[::]`, `*.localhost`, `*.local`, `*.example`, loopback addresses) or an example domain
  (`example.com|org|net` and subdomains); null otherwise.
- `IsNamespaceHost(string host)`: the namespace host list and `schemas.*`.

`CleartextProtocolPattern` calls both and keeps its C# contexts. The lists move unchanged (D5).

### 2. Config rules as a table

`ConfigLanguage.Execute` reads each file once into a `ConfigFile(Path, Name, Text, Entries, IsTest)` and runs a fixed
list of rules, each `ConfigFile → IEnumerable<ConfigHit>` with `ConfigHit(Id, Line, Column, Detail)`. It reports a
hit whose id is selected, with the row's message and the hit's detail. A rule whose ids are all unselected is not
run.

- `ConfigSecretRules.Find(ConfigFile)`: today's `Hits` (classification, `CheckFor`, the raw-text pass). Its
  "a line with an entry hit" test for the raw-text pass counts only secret hits, so a URL on a line never hides a
  private key block.
- `ConfigCleartextRule.Find(ConfigFile)`: design 3.

Secrets keep their behaviour and tests unchanged (D4).

### 3. `config-cleartext-protocol`

An entry whose value `CleartextUrls.Host` accepts, in any format the Language reads. Skipped:
- **Hosts:** the shared local and example list; namespace hosts (`www.w3.org`, `json-schema.org`, `schemas.*`, ...);
  single-label hosts (`http://api:8080`, `http://seq`), which are compose and cluster service names (D6).
  `*.svc.cluster.local` is already local.
- **Keys** (last `:`-segment, case-insensitive): a `$`-prefixed segment (`$schema`, `$id`, `$ref`); `Urls`,
  `ASPNETCORE_URLS`, `DOTNET_URLS`, and `Url` under `Kestrel:Endpoints:<name>` (listen addresses, D7);
  `schemaLocation` and `noNamespaceSchemaLocation` (XML schema hints, read as `element:schemaLocation`).
- **Files:** test paths (`TestPaths.IsTest`) and files with a `Development` name segment (`appsettings.Development.json`,
  `.env.development`, `docker-compose.Development.yml`) (D8).

Free: `AllowedHosts` (`*` or bare host names, never a URI); `http://*:5000`, `http://+:80` and `;`-joined `Urls`
lists (do not parse); `xmlns` (dropped by the reader); comments (not entries). Finding at the entry's value
position; no detail, no replacement (D10).

### Message

| Row | Message |
|---|---|
| `config-cleartext-protocol` | Do not point a setting at a clear-text URL (`http://`, `ws://`, `ftp://`, `telnet://`): anyone on the network path can read and change the traffic, credentials and tokens included. Use the TLS form (`https://`, `wss://`, `ftps://`, SSH). If the server does not offer TLS, or this URL is only an identifier that is never fetched, do not change it yourself: tell the user. If the user confirms it must stay, add a `qlcheck-ignore: config-cleartext-protocol checked-on:<YYYY-MM-DD>` comment on this line or the line above (`//` in JSON, `#` in `.env` and YAML, `<!-- -->` in XML). |

## Decisions

Agreed 2026-12-09 (user): every open decision below with its recommendation.

- **D1. Same id from a second Language, or a new id?** Recommended: a new id, `config-cleartext-protocol`, following
  plan 05's mirror rule (`config-` plus the C# id without `no-`). Ids are unique by ADR 0005 and 0012 and by the
  throw in `CheckDiscovery`; users already disable and suppress per Language (`config-hardcoded-secret` beside
  `hardcoded-secret`), and a repository can keep one on and the other off. Alternative: report
  `no-cleartext-protocol` from both Languages, which means one `ICheck` owned by two Languages, amending ADR 0005,
  ADR 0012 and `CheckDiscovery`, and one `.qlcheck_disable` line silencing both; or a fresh name such as
  `config-cleartext-url`, which breaks the mirror. (changes what a Check reports)
- **D2. A config analogue of `hardcoded-ip`?** Recommended: no. The C# message sends the address to
  `appsettings.json` or an environment variable; reporting it there would contradict that advice and leave it
  nowhere to go, and per-environment files are the mechanism that fixes "differs between environments". The scheme
  is different: a clear-text URL is wrong in code and in config alike, so moving `"http://10.0.0.5/api"` out of C#
  (where it gets both rows) into config clears `hardcoded-ip` and leaves `config-cleartext-protocol`, which is the
  consistent answer. Alternative: `config-hardcoded-ip` only in the base `appsettings.json` and not in environment
  overlays, which guesses at deployment layout and still contradicts the message.
- **D3. Enabled by default?** Recommended: yes, like the four config rows; the skip lists in design 3 keep it
  quiet on template output. Alternative: opt-in via `!config-cleartext-protocol`, which hides the commonest real
  case (an internal API over `http://` in `appsettings.Production.json`). (changes what a Check reports)
- **D4. How a non-secret rule plugs in.** Recommended: the rule table of design 2, with secrets as one rule;
  `ConfigLanguage` stops naming `SecretHit` outside the secret rule, and later rows (D9) are one more entry.
  Alternative: a second hard-coded pass in `Execute` beside the secret one, smaller now, and the third rule makes
  `Execute` a list of special cases.
- **D5. Where the URL test lives.** Recommended: move it to `Qlcheck.Network` (design 1) with L10, so both
  Languages share one host list and a fix to it lands in both. Alternative: copy the lists into the config
  Language, which L8 allows but `duplicate-code` and drift do not reward.
- **D6. Single-label hosts** (`http://api:8080`, `http://seq:5341`, `http://otel-collector:4317`). Recommended: skip
  in config. They resolve only on a compose or cluster network, they fill every `docker-compose.yml` and Helm
  `values.yaml`, and switching them to `https://` breaks the service; `*.svc.cluster.local` is already skipped as
  `*.local`. The C# row still reports them; aligning it is plan 37's call. Alternative: report them as C# does.
  (changes what a Check reports)
- **D7. Listen addresses** (`Urls`, `Kestrel:Endpoints:Http:Url`, `ASPNETCORE_URLS`). Recommended: skip by key,
  as plan 30 D3 skips wildcard listen hosts: they say where this process listens, usually behind a proxy that
  terminates TLS, not where it sends data. `*`, `+` and `;` lists do not parse anyway; the key skip covers a named
  host (`http://app.corp.io:5000`). Alternative: report any parsed URL under those keys.
  (changes what a Check reports)
- **D8. Test paths and development files.** Recommended: skip both. Test paths mirror the C# rows (plan 30 D1);
  `Development` files configure a developer's machine and point at dev services, and `localhost` is already
  skipped. Secrets in those files stay reported: the skip is this row's. Alternative: test paths only, or also
  `Dev`/`Local`/`docker-compose.override.yml` names, which guesses at naming conventions.
  (changes what a Check reports)
- **D9. Plan 30 D17's own examples** (`<httpCookies requireSSL="false">`, `MaxRequestBodySize: null`, a CSP in
  `<customHeaders>`), and SQL Server's `Encrypt=False`/`TrustServerCertificate=True`. Recommended: out of this plan;
  they need non-string JSON entries and their own predicates, and design 2's table makes each one row later.
  Alternative: add `<httpCookies>` here, since XML attributes are already string entries.
  [Plan 42](42-config-security-rows.md) took these up: `config-restrictive-csp`, `config-verify-server-certificate`
  and `Encrypt=False` under this row; `<httpCookies>` and `MaxRequestBodySize: null` dropped.
- **D10. Schemes, message and fix.** Recommended: the C# four (`http`, `ftp`, `telnet`, `ws`) from the shared list;
  the message above, with the config rows' suppression clause because the fix (TLS on the server) is often outside
  the repository (ADR 0008); no replacement, because the server may not speak TLS. `amqp://`, `ldap://`,
  `mqtt://`, `redis://` are a follow-up for both Languages at once. Alternative: add those four schemes here only,
  which splits the shared list. [Plan 42](42-config-security-rows.md) D10 added `amqp`, `mqtt` and `redis` for both
  Languages and left `ldap` out.
- **D11. Suppression in strict JSON.** Recommended: no new mechanism. The `//` comment works with .NET's loader; a
  file that strict tools also read can put the text in a property on the line above
  (`"_qlcheck": "qlcheck-ignore: config-cleartext-protocol checked-on:2026-12-08",`), which `Suppressions` already
  matches. Covered by a test, written down in the README, not in the message. Alternative: a sidecar suppression
  file, which ADR 0008's "in the code, dated" rule does not have.

## Implementation steps (one commit each, test-first)

1. **`Qlcheck.Network.CleartextUrls`.** Red: `tests/Qlcheck.Tests/Network/CleartextUrlsTests.cs`: `Host` returns
   the host for `http://payments.corp.io/x`, `ftp://files.corp.io/`, `ws://feed.corp.io`, `http://10.0.0.5:5000`;
   null for `https://`, `http://localhost:5000`, `http://127.0.0.1`, `http://[::]:80`, `http://0.0.0.0:5000`,
   `http://printer.local`, `http://a.svc.cluster.local`, `http://api.example.com`, `"http://"`, `"http://*:5000"`;
   `IsNamespaceHost` for `www.w3.org` and `schemas.microsoft.com`. L10 in `LayeringTests.cs` ("Network depends on
   nothing else in qlcheck and on no Roslyn type", empty baseline). Green: the type; `CleartextProtocolPattern`
   calls it and loses its lists. `CleartextProtocolPatternTests` and the C# fixtures unchanged. Self-scan 0.
2. **Config rule table.** Red: `ConfigLanguageTests.Execute_skips_a_rule_with_no_selected_id` and
   `A_hit_from_another_rule_does_not_hide_a_private_key_block` (both against a stub rule passed to an internal
   `Execute` overload). Green: `ConfigFile`, `ConfigHit`, the rule list,
   `ConfigSecretRules.Find`; `ConfigLanguage.cs` header comment no longer says it only classifies secrets. Every
   existing config test passes unchanged. Self-scan 0.
3. **`config-cleartext-protocol`.** Red: `tests/Qlcheck.Tests/Languages/Config/ConfigCleartextRuleTests.cs`.
   Reported: `"Payments": { "BaseUrl": "http://payments.corp.io/api" }` in `appsettings.Production.json` (line and
   column of the value); `<add key="ApiUrl" value="http://api.corp.io"/>` and `<endpoint
   address="http://svc.corp.io/Orders.svc"/>` in `web.config`; a `http://` package source in `NuGet.config`;
   `- Api__BaseUrl=http://api.corp.io` in `docker-compose.yml`; `servers:` / `- url: ws://feed.corp.io` in
   `openapi.yaml`; `API_URL=http://api.corp.io` in a tracked `.env`. Not reported: `https://`, `http://localhost`,
   `http://api:8080`, `"$schema": "http://json.schemastore.org/appsettings"`, `xsi:schemaLocation="http://... ..."`,
   `"Urls": "http://app.corp.io:5000"`, `Kestrel:Endpoints:Http:Url`, `ASPNETCORE_URLS=http://+:80`,
   `"AllowedHosts": "*"`, the bad URL in `appsettings.Development.json` and under a `Tests/` folder. Green: `ConfigCleartextRule`, the row in
   `Languages/Config/checks.json`, `fixtures.json` (`bad`/`good`, path `appsettings.json`),
   `CatalogTests.ConfigEnabledCount` 4 → 5. `ConfigCliTests` gains two cases: a `//` comment and a `"_qlcheck"`
   property on the line above each suppress it. Self-scan 0.
4. **Self-scan and docs.** `./run .` (expected 0; record the count). ADR 0012 amended (below). README: 445 checks
   (`:54`, `:187`), the Config row 5 with "and clear-text URLs", "How it's built" (`:337-338`), and the strict-JSON
   suppression form (D11) under suppression comments. Plan 30's "Config fit" bullet and D17 point here. Plans index
   row (after 32, or after 37 if it lands first). Plan done. Self-scan 0.

### ADR 0012 amendment

- Lines 12-15: "Ids are globally unique, with a `config-` prefix" stays; the sentence after it becomes "Config
  Checks mirror a C# Check where one exists (`config-` plus its id without `no-`): the four secret Checks and
  `config-cleartext-protocol`."
- Lines 16-19: after the `Qlcheck.Secrets` sentence, add "`Qlcheck.Network` holds the shared clear-text URL test
  on the same terms (L10)."
- A new bullet: "**Non-secret Checks are rules beside the secret one.** `ConfigLanguage` reads a file once and runs
  each rule over its entries; a rule emits ids, not secret kinds."
- Trade-off paragraph: "four kinds of secret" becomes "the Checks both Languages share".

ADR 0005 and 0007 need no change: the new row is a `checks.json` row in its own Language.

## Risks

- **Internal HTTP is common and sometimes deliberate** (a service mesh with mTLS, a sidecar proxy). The message
  hands that judgment to the user and the suppression clause records it; D6 and D7 remove the two largest
  groups.
- **YAML is claimed wholesale.** CI workflows, Helm charts and OpenAPI specs can hold `http://` documentation links
  as values (`homepage: http://...`). They are reported; most are real downgrade risks, the rest are suppressed or
  fixed to `https://`. [Plan 42](42-config-security-rows.md) D11 skips OpenAPI's and Helm's documentation keys.
- **The shared list now changes two Languages at once.** A host added for one Language (plan 37) changes the other;
  step 1 makes that a feature, and the tests in both Languages catch a surprise.
- **`TestPaths` is substring-based** (`Latest`, `Attestation` count as tests), as for the secret rows.
- **Other JSON stays unread** (`ocelot.json`, `yarp.json`, a custom `AddJsonFile`): claiming more files is its own
  decision, not this plan's.

## Effort

About 1.5 days: step 1 half a day, step 2 half a day, step 3 half a day, docs an hour.
