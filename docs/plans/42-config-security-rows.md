# Plan 42: more security rows in config files

Status: Done 2026-12-09 (agreed 2026-12-09, drafted 2026-12-09) · Depends on: 39 (chain order: the last plan landed; no code dependency); 38 (the config
rule table, `ConfigCleartextRule`, `Qlcheck.Network.CleartextUrls`; its D9, D10 and the YAML risk are this plan's
brief); 30 (`restrictive-csp`, `request-size-limit`, the cookie rows and its D17); 05 (the `config` Language and
`Qlcheck.Secrets.ConnectionStrings`). Coordinate with 43: if 43 edits `RestrictiveCspPattern` or
`CleartextProtocolPattern` (C#-side header shapes, single-label hosts), the later of the two plans rebases steps 1
and 5.

## Progress

- **Step 1, schemes (D10):** `CleartextUrls.CleartextSchemes` gains `amqp`, `mqtt`, `redis`; `amqps`, `mqtts`,
  `rediss` and `ldap` stay quiet. Both messages list the new schemes and their TLS forms (the config message gains
  `Encrypt=False` in step 4). Tests: `CleartextUrlsTests` (three hosts; the TLS twins, an `ldap://` URL and
  `amqp://localhost` null), `CleartextProtocolPatternTests` (a C# `"amqp://..."` literal), `ConfigCleartextRuleTests`
  (`"Bus": "amqp://rabbit.corp.io/vh"` reported, `redis://redis:6379` in compose quiet). The C# `fixtures.json` row is
  unchanged. Self-scan 0.
- **Step 2, documentation-link keys (D11):** `ConfigCleartextRule` skips a key path ending in `termsOfService`,
  `contact:url`, `license:url` or `externalDocs:url`, and in a file named `Chart.yaml` the top-level `home` and `icon`
  and `maintainers:url`; the list is in the rule's header comment. `ConfigCleartextRuleTests`: an `openapi.yaml` with
  every OpenAPI documentation link (`info` terms, contact and licence, top-level and per-tag `externalDocs`) and a
  `Chart.yaml` with `home`, `icon` and `maintainers: - url:` quiet; `dependencies: - repository:` in `Chart.yaml` and
  `home:` in `values.yaml` reported, `servers: - url:` still reported. Self-scan 0.
- **Step 3, shared pieces for connection strings (D9):** `ConnectionStrings.Pairs(value)` is the pair parser made
  public (the pairs, values unquoted, or null unless two or more pairs, every segment a key, a target key);
  `HasPairPassword` reads it. `CleartextUrls.IsLocal` is public as `IsLocalHost`. `ConfigFile.IsDevelopment` holds the
  `Development` name-segment test, and `ConfigCleartextRule` reads it. Tests: `ConnectionStringsTests` (`Pairs` of
  `Server=a;Encrypt=no`; null for prose with one `=`, a single pair, and pairs with no target key),
  `CleartextUrlsTests.IsLocalHost`. Every secret and cleartext test unchanged. Self-scan 0.
- **Step 4, `ConfigConnectionRule` (D6, D7, D8):** third in `ConfigLanguage.Rules`, ids `config-cleartext-protocol`
  and `config-verify-server-certificate`. In a value `ConnectionStrings.Pairs` reads (keys without spaces,
  case-insensitive), `Encrypt` = `false`/`no`/`optional` and `TrustServerCertificate` = `true`/`yes` give one Finding
  per id at the entry; the first `Server`/`Data Source`/`Host`, after `tcp:`/`np:`/`lpc:`, `,port` and `\instance`
  are removed, skips when it is `.`, `(local)`, `(localdb)`, `CleartextUrls.IsLocalHost` or single-label; test paths
  and `Development` files skipped. The `config-verify-server-certificate` row and the reworded
  `config-cleartext-protocol` message (design table); `fixtures.json` pair at `appsettings.json`;
  `ConfigEnabledCount` 6, "Checks run" 446. `ConfigConnectionRuleTests`: both keys give two Findings at the value;
  `Encrypt=Optional`, `encrypt=no` with `Data Source`, Npgsql `Trust Server Certificate=yes`, a `web.config`
  `<add name connectionString>` and `ConnectionStrings__Orders=Server=tcp:sql.corp.io,1433;...` in compose reported;
  `Encrypt=True;TrustServerCertificate=False`, `localhost,1433`, `(localdb)\MSSQLLocalDB`, `.\SQLEXPRESS`, `(local)`,
  `tcp:127.0.0.1,1433`, `Server=db`, `appsettings.Development.json`, a `Tests/` path, prose and pairs without a target
  key quiet. **Changes from the design:** (1) a connection string with no `Server`, `Data Source` or `Host` key (only
  `Database=...`) has no host to skip on, so it is reported. (2) The single-label test is
  `ConfigCleartextRule.IsSingleLabel`, now internal, not a copy. Self-scan 0.
- **Step 5, `Qlcheck.Network.ContentSecurityPolicy` (D4):** `IsPermissive` and its constants moved unchanged from
  `RestrictiveCspPattern`, which keeps the header lookup and the interpolation holes and calls it. L10's reason text
  reads "the string-only network and HTTP tests". `ContentSecurityPolicyTests`: `default-src *`, `'unsafe-eval'` in
  `script-src`, `'unsafe-inline'` alone, `default-src * 'unsafe-inline'` permissive; a nonce, a hash,
  `'strict-dynamic'`, `default-src *; script-src 'self'`, `default-src 'self'` and no script directive not.
  `RestrictiveCspPatternTests` and the C# fixtures unchanged. Self-scan 0.
- **Step 6, `<customHeaders>` entries (D5):** `XmlConfigReader` reads `<add name="N" value="V"/>` inside
  `<customHeaders>` as `customHeaders:N` at the `value` attribute, through one `NamedAdds` table with the
  `<connectionStrings>` case (a separate branch put `Entries` over the complexity limit). `XmlConfigReaderTests`: the
  header entry and its position, `<remove name>` stays `remove:name`, `<add name value>` under `<handlers>` stays
  `add:name`/`add:value`. `ConfigLanguageTests`: a random `X-Api-Key` header value reports `config-hardcoded-secret`
  at its `value` attribute. Self-scan 0.
- **Step 7, `config-restrictive-csp` (D3, D12):** `ConfigCspRule`, fourth in `ConfigLanguage.Rules`: an entry whose
  key path ends in `customHeaders:Content-Security-Policy` (case-insensitive) and whose value
  `ContentSecurityPolicy.IsPermissive` accepts, at the value attribute; test paths and `Development` files skipped.
  The row (design table), its `fixtures.json` pair at `web.config`, `ConfigEnabledCount` 7, "Checks run" 447.
  `ConfigCspRuleTests`: `default-src * 'unsafe-inline'`, a lower-case header name with `'unsafe-eval'`, and a
  `Web.Release.config` transform with `xdt:Transform="Insert"` reported; `default-src 'self'`,
  `Content-Security-Policy-Report-Only`, a nonce beside `'unsafe-inline'`, `X-Content-Security-Policy`,
  `Web.Development.config` and a `Tests/` path quiet. Self-scan 0.
- **Step 8, self-scan and docs:** `./run .` gives `"findings": []` (the repository still has no file the `config`
  Language claims, and no C# literal with the new schemes). README: 450 checks, the Config row 7 with the scheme
  list, "How it's built". ADR 0012 amended: the mirrored ids add `config-verify-server-certificate` and
  `config-restrictive-csp`; `Qlcheck.Network` holds the shared clear-text URL and Content-Security-Policy tests.
  Plan 30 D17 and plan 38 D9, D10 and its YAML risk point here. The plans index row names the shared CSP judgment and
  the `customHeaders:<name>` entries. Self-scan 0. Plan done.

## Goal

Plan 38 left four follow-ups for the config rule table. Checked one by one, two are worth a row, one widens the
shared scheme list, one trims noise, and two of plan 30 D17's three examples are dropped:

```xml
<add name="Content-Security-Policy" value="default-src * 'unsafe-inline'" />   <!-- config-restrictive-csp -->
```
```json
"Orders": "Server=sql.corp.io;Database=orders;Encrypt=False;TrustServerCertificate=True"
// config-cleartext-protocol (Encrypt=False) and config-verify-server-certificate (TrustServerCertificate=True)
```
```json
"Bus": "amqp://rabbit.corp.io/orders"      // config-cleartext-protocol, and no-cleartext-protocol in C#
```

- **New rows:** `config-restrictive-csp` (a permissive CSP in IIS `<customHeaders>`, D3-D5) and
  `config-verify-server-certificate` (`TrustServerCertificate=True` in a connection string, D6-D9).
- **Wider rows:** `config-cleartext-protocol` also reports `Encrypt=False` (D6); `CleartextUrls` gains `amqp`,
  `mqtt`, `redis`, so both `no-cleartext-protocol` and `config-cleartext-protocol` report them (D10).
- **Quieter row:** `config-cleartext-protocol` skips OpenAPI and Helm documentation links (D11).
- **Dropped:** `<httpCookies>` (D1) and `"MaxRequestBodySize": null` (D2).

Acceptance:
- Red-first tests for each reported and skipped shape below; a bad and a good fixture per new row in
  `tests/Qlcheck.Tests/Languages/Config/fixtures.json`.
- C# results unchanged except `no-cleartext-protocol` on the three new schemes and its message (step 1);
  `restrictive-csp` byte-for-byte unchanged (step 5 is a move).
- Counts +2: Config 5 → 7, enabled by default (D12); README 448 → 450.
- Self-scan 0: the repository still has no file the `config` Language claims, and no C# literal with the new schemes
  (check `rg -n "(amqp|mqtt|redis)://" src` before step 1).

## Current state

Bare file names are in `src/Qlcheck/Languages/Config/`.

- **None of the four is done.** `checks.json` holds five rows: four secret rows and `config-cleartext-protocol`
  (`checks.json:2-21`). `ConfigLanguage.Rules` is the secret rule and the cleartext rule
  (`ConfigLanguage.cs:30`). `CleartextUrls` has the C# four schemes only (`src/Qlcheck/Network/CleartextUrls.cs:14`).
  `ConfigCleartextRule` skips no documentation key (`ConfigCleartextRule.cs:26-29`, `:55-65`). Nothing in `src`
  mentions `TrustServerCertificate`, `Encrypt=`, `httpCookies`, `customHeaders` or `maxAllowedContentLength`
  (`rg`, 2026-12-09).
- **The rule table takes more rows as planned.** `ConfigLanguage.Execute` runs a rule when any of its ids is
  selected and reports a hit whose id is selected (`ConfigLanguage.cs:53-65`, `:56`, `:62`), so one rule can emit two
  ids. `ConfigRule(Ids, Find)` (`ConfigRule.cs:6`); `ConfigFile(Path, Name, Text, Entries, IsTest)`
  (`ConfigFile.cs:8`). The `Development` file test is private to the cleartext rule
  (`ConfigCleartextRule.cs:38-39`, `:67-68`).
- **Plan 30 D17's examples** (`docs/plans/30-revive-security-config.md:380-385`):
  - *`<httpCookies>`* is `<system.web>`, ASP.NET (System.Web) only; ASP.NET Core does not read it (platform
    documentation, not probed). The C# cookie rows are ASP.NET Core only and skip `System.Web.HttpCookie`
    (`30-revive-security-config.md:253-254`); the theme's other ASP.NET-classic-only row, `request-validation`, was
    "Not worth reviving" (`:124-125`). Both attributes default to `false`, so `httpOnlyCookies="false"
    requireSSL="false"` changes nothing, and the C# rows treat an explicit `false` as a recorded choice, not a
    Finding (C# `checks.json:188`; C# file names below are in `src/Qlcheck/Languages/CSharp/Catalog/`). The reader
    already yields it (`httpCookies:requireSSL`, `Readers/XmlConfigReader.cs:121-122`).
  - *`"MaxRequestBodySize": null`*: the C# analogue is `request-size-limit` (`SymbolEngine.cs:167`,
    `RequestSizeLimitPattern.cs:10-21`; message C# `checks.json:1428`). `JsonSettingsReader` yields `String` tokens
    only; `null`, numbers and booleans only advance the path (`Readers/JsonSettingsReader.cs:81-86`). Probe
    (2026-12-09, .NET 10, `WebApplication.CreateBuilder`, `appsettings.json` with
    `"Kestrel": { "Limits": { "MaxRequestBodySize": null, "MaxConcurrentConnections": 7 }, "DisableStringReuse": true }`):
    the resolved `KestrelServerOptions` kept `MaxRequestBodySize = 30000000`, `MaxConcurrentConnections = null`,
    `DisableStringReuse = false`. The host does not bind `Kestrel:Limits`; the setting is inert unless the app calls
    `Configure<KestrelServerOptions>(config.GetSection("Kestrel"))`. With an explicit `Bind`, the `null` does clear
    the limit (same probe).
  - *A CSP in `<customHeaders>`*: IIS adds these headers to every response (platform documentation, not probed),
    for ASP.NET and for ASP.NET Core behind the ASP.NET Core Module. The C# analogue is `restrictive-csp`
    (`SymbolEngine.cs:169`, message C# `checks.json:1440`). Its policy judgment, `IsPermissive`, is string-only but
    private to the C# Language (`RestrictiveCspPattern.cs:60-80`); L8 forbids the config Language from
    calling it (`tests/Qlcheck.ArchitectureTests/Rules/LayeringTests.cs:55-58`, `:113-117`). The XML reader cannot
    pair the header's name with its value: `<add name="Content-Security-Policy" value="..."/>` has no `key`, so it
    becomes two unrelated entries `add:name` and `add:value` (`Readers/XmlConfigReader.cs:114-122`); only
    `<connectionStrings>` maps `name` to the key (`:106-112`). Probe (2026-12-09): `<add key="X-Api-Key"
    value="<random 20 chars>"/>` in `<appSettings>` reports `config-hardcoded-secret`; the same pair as
    `<add name value>` in `<customHeaders>` reports nothing.
- **SQL connection-string TLS.** No C# row covers it: `verify-server-certificate` judges certificate callbacks
  (`SymbolEngine.cs:209`, message C# `checks.json:1756`), `no-cleartext-protocol` URLs and `SmtpClient.EnableSsl`
  (`CleartextProtocolPattern.cs:11-16`). In config, the secret rule classifies each entry with
  `IsConnectionStringSlot: false` (`ConfigSecretRules.cs:44-49`), so `SecretRules` falls back to
  `ConnectionStrings.HasPassword` (`src/Qlcheck/Secrets/SecretRules.cs:17`), whose `key=value;` pair parser is
  private (`src/Qlcheck/Secrets/ConnectionStrings.cs:32-55`; a connection string has two or more pairs, every
  segment a key, and a target key such as `server`, `data source` or `host`, `:18-21`, `:52-54`).
  `ConfigEntry.IsConnectionString` is computed by every reader (`Readers/ConfigEntry.cs:6`, `:12-17`) but read only
  by reader tests, no rule. Probe (2026-12-09, Microsoft.Data.SqlClient 5.2.2): the default is `Encrypt=True`,
  `TrustServerCertificate=False`; `Encrypt=no`, `Encrypt=Optional` and `Encrypt=false` all give `Encrypt=False`;
  `Trust Server Certificate=yes` (spaced synonym) gives `TrustServerCertificate=True`. Npgsql 9.0.4 defaults to
  `SslMode=Prefer` and accepts `Trust Server Certificate=true` without error.
- **Schemes.** `CleartextUrls.Host` needs the whole value to parse as an absolute URI with a host
  (`CleartextUrls.cs:28-31`); its local test is private (`:37-41`). Probe (2026-12-09, .NET 10): `amqp://`,
  `mqtt://`, `redis://`, `rediss://`, `ldap://dc1.corp.io/...` parse with their hosts; the ADSI path
  `LDAP://DC=corp,DC=io` does not parse; `LDAP://dc1.corp.io/OU=Users,DC=corp,DC=io` parses with host
  `dc1.corp.io`. The C# row reports every literal `Host` accepts and does not skip single-label hosts
  (`CleartextProtocolPattern.cs:44`); the config row does (`ConfigCleartextRule.cs:45-53`).
  `ConnectionStrings.DatabaseUri` already knows `redis`, `rediss`, `amqp`, `amqps` URIs with a password
  (`ConnectionStrings.cs:79-83`).
- **YAML documentation links.** Probe (2026-12-09, `./run` on a scratch repository): an `openapi.yaml` reports
  `info.termsOfService`, `info.contact.url`, `info.license.url` (`http://www.apache.org/licenses/LICENSE-2.0.html`),
  top-level and per-tag `externalDocs.url`, and `servers[].url`; a Helm `Chart.yaml` reports `home`, `icon`,
  `maintainers[].url` and `dependencies[].repository`, not `sources` (a bare list scalar is no entry,
  `Readers/YamlReader.cs:77-81`); a GitHub workflow reports `env:` values and `with:` inputs, never a URL inside a
  `run:` script, block or inline (the whole value must parse); `mkdocs.yml` reports `site_url` and `repo_url`. A
  YAML list item adds no index to the key path (`Readers/YamlReader.cs:194-195`), so `maintainers[].url` is
  `maintainers:url`. The brief's `homepage:` key is not a Helm key (`home:` is).
- **Docs and counts.** README 448 checks (`README.md:55`, `:188`), the Config row "5, Hard-coded secrets and
  clear-text URLs (`http://`, `ws://`, `ftp://`, `telnet://` ...)" (`:200`), "How it's built" (`:347-350`).
  `CatalogTests.ConfigEnabledCount = 5` (`tests/Qlcheck.Tests/Catalog/CatalogTests.cs:18`), "Checks run 445"
  (`tests/Qlcheck.Tests/QlcheckAppTests.cs:204`). ADR 0012 lists the mirrored config ids
  (`docs/adr/0012-config-files-are-a-language.md:12-16`) and the shared namespaces (`:17-21`).

## Design

### 1. Schemes (D10)

`CleartextUrls.CleartextSchemes` gains `amqp`, `mqtt`, `redis` (TLS twins `amqps`, `mqtts`, `rediss` stay quiet, as
`https` does). `ldap` is not added. Both Languages pick it up through `Host`; their skips are unchanged. Both
messages list the new schemes and their TLS forms.

### 2. Documentation-link keys (D11)

`ConfigCleartextRule` also skips a key path (split as today on `:` and `__`, case-insensitive) that ends in
`termsOfService`, `contact:url`, `license:url` or `externalDocs:url` (OpenAPI and AsyncAPI), and, in a file named
`Chart.yaml`, the top-level `home` and `icon` and `maintainers:url`. Still reported: `servers:url`,
`dependencies:repository`, workflow `env:` values.

### 3. Connection strings: `ConfigConnectionRule` (D6-D9)

- `Qlcheck.Secrets.ConnectionStrings.Pairs(value)`: the existing pair parser made public, returning the pairs when
  the value is a connection string by today's test (two or more pairs, every segment a key, a target key) and null
  otherwise. `HasPairPassword` calls it; secret results unchanged.
- `Qlcheck.Network.CleartextUrls.IsLocalHost(host)`: today's private `IsLocal`, public.
- `ConfigFile.IsDevelopment`: the `Development` name-segment test moved out of `ConfigCleartextRule`.
- `ConfigConnectionRule.Rule`, ids `config-cleartext-protocol` and `config-verify-server-certificate`, third in
  `ConfigLanguage.Rules`. For an entry whose value `Pairs` reads, keys compared case-insensitively with spaces
  removed:
  - `encrypt` = `false`, `no` or `optional` → `config-cleartext-protocol`;
  - `trustservercertificate` = `true` or `yes` → `config-verify-server-certificate`;
  - skipped when the host is local: the first `server`, `data source` or `host` value with a `tcp:`/`np:`/`lpc:`
    prefix, `,port` and `\instance` removed, is `.`, `(local)`, `(localdb)`, a host `CleartextUrls.IsLocalHost`
    accepts, or a single-label name (compose and cluster service names, plan 38 D6);
  - skipped on test paths and `Development` files, as the cleartext rule.
  Finding at the entry, no detail. Both keys in one string give one Finding per row.

### 4. CSP in `<customHeaders>`: `config-restrictive-csp` (D3-D5)

- `Qlcheck.Network.ContentSecurityPolicy.IsPermissive(policy)`: `RestrictiveCspPattern.IsPermissive` and its
  constants moved unchanged; the C# pattern keeps the header lookup and the interpolation holes and calls it. L10's
  reason text widens from "the string-only URL test" to "the string-only network and HTTP tests".
- `XmlConfigReader`: inside `<customHeaders>`, `<add name="N" value="V"/>` is the entry `customHeaders:N`, at the
  `value` attribute (the `<connectionStrings>` case's twin).
- `ConfigCspRule.Rule`, fourth in `ConfigLanguage.Rules`: an entry whose key path ends in
  `customHeaders:Content-Security-Policy` (case-insensitive; `-Report-Only` does not match) and whose value
  `IsPermissive` accepts. Test paths and `Development` files skipped, as the other non-secret rows. Finding at the
  value attribute.

### Messages

| Row | Message |
|---|---|
| `no-cleartext-protocol` (C#, reworded) | Do not connect over a clear-text protocol (`http://`, `ws://`, `ftp://`, `telnet://`, `amqp://`, `mqtt://`, `redis://`, SMTP with `EnableSsl = false`): anyone on the network path can read and change the traffic. Use the TLS form (`https://`, `wss://`, `ftps://`, SSH, `amqps://`, `mqtts://`, `rediss://`, `EnableSsl = true`). If this URL is only an identifier that is never fetched, such as an XML namespace, tell the user. |
| `config-cleartext-protocol` (reworded) | Do not point a setting at a clear-text URL (`http://`, `ws://`, `ftp://`, `telnet://`, `amqp://`, `mqtt://`, `redis://`) or turn off a database connection's encryption (`Encrypt=False`): anyone on the network path can read and change the traffic, credentials and tokens included. Use the TLS form (`https://`, `wss://`, `ftps://`, SSH, `amqps://`, `mqtts://`, `rediss://`), or remove `Encrypt=False` (Microsoft.Data.SqlClient 4 and later encrypts by default). If the server does not offer TLS, or this URL is only an identifier that is never fetched, do not change it yourself: tell the user. If the user confirms it must stay, add a `qlcheck-ignore: config-cleartext-protocol checked-on:<YYYY-MM-DD>` comment on this line or the line above (`//` in JSON, `#` in `.env` and YAML, `<!-- -->` in XML). |
| `config-verify-server-certificate` | Do not set `TrustServerCertificate=True` in a connection string: the client then accepts any certificate, so any machine between it and the database can pose as the server and read or change the traffic, the password included. Remove it and give the server a certificate the client trusts. If the server's certificate cannot be fixed, do not change it yourself: tell the user. If the user confirms it must stay, add a `qlcheck-ignore: config-verify-server-certificate checked-on:<YYYY-MM-DD>` comment on this line or the line above (`//` in JSON, `#` in `.env` and YAML, `<!-- -->` in XML). |
| `config-restrictive-csp` | This Content-Security-Policy lets scripts run from any source or inline (`*`, `'unsafe-inline'`, `'unsafe-eval'`), so it does not stop injected script (XSS). Allow only the sources the page needs (`'self'`, named hosts), and mark inline scripts with a nonce or hash instead of `'unsafe-inline'`. If the pages cannot work without it yet, do not change it yourself: tell the user. If the user confirms it must stay, add a `qlcheck-ignore: config-restrictive-csp checked-on:<YYYY-MM-DD>` comment on this line or the line above (`<!-- -->` in XML). |

## Decisions

Agreed 2026-12-09 (run-plans): every open decision below with its recommendation.

- **D1. `<httpCookies httpOnlyCookies="false" requireSSL="false">`?** **Recommended:** drop. It is System.Web only,
  which the C# cookie rows deliberately leave out; `false` is the default of both attributes, so the explicit form
  changes nothing; and the C# rows treat an explicit `false` as a recorded choice. A row would report the one shape
  the C# policy calls deliberate and miss the common one (no element). **Alternative:** `config-cookie-secure` and
  `config-cookie-httponly` on an explicit `false` in `<httpCookies>` (and `<forms requireSSL>`), a string entry
  today, reversing plan 30's "ASP.NET Core only". (changes what a Check reports)
- **D2. `"Kestrel": { "Limits": { "MaxRequestBodySize": null } }`?** **Recommended:** drop. The host does not bind
  `Kestrel:Limits` (probe), so the line is inert unless C# binds the section; the row would need non-string entries
  in `JsonSettingsReader` and `ConfigEntry` for one rare setting; IIS's `maxAllowedContentLength` has no unbounded
  value and `request-size-limit` has no threshold (review #128). **Alternative:** `config-request-size-limit`:
  `JsonSettingsReader` yields `null` as an entry with a kind, and the rule reports `null` at
  `Kestrel:Limits:MaxRequestBodySize`; the message says it applies only where the app binds the section.
  (changes what a Check reports)
- **D3. A CSP in IIS `<customHeaders>`?** **Recommended:** yes, `config-restrictive-csp` (the mirror rule: `config-`
  plus `restrictive-csp`). It is the usual place for a CSP in an IIS-hosted app, it applies to ASP.NET Core behind
  IIS too, and the judgment exists. **Alternative:** drop it, as D1 and D2, leaving web.config CSPs unjudged.
  (changes what a Check reports)
- **D4. Where the CSP judgment lives.** **Recommended:** `Qlcheck.Network.ContentSecurityPolicy`, moved from
  `RestrictiveCspPattern` unchanged, L10's reason text widened; one judgment, two Languages, as plan 38 D5 did for
  URLs. **Alternative:** a new `Qlcheck.Http` namespace with its own layering rule L11, a second leaf namespace for
  forty lines.
- **D5. How the rule sees the header.** **Recommended:** `XmlConfigReader` maps `<add name value>` inside
  `<customHeaders>` to `customHeaders:<name>`, as it maps `<connectionStrings>`. Side effect: a secret in a custom
  header is now named by its header (`X-Api-Key`), so the secret rule reports it where today it does not (probe).
  **Alternative:** the CSP rule re-reads `ConfigFile.Text` with its own `XmlReader`, a second XML pass with the
  reader's DTD and resolver settings copied, and no change to secret results. (changes what a Check reports)
- **D6. Ids for connection-string TLS.** **Recommended:** mirror the C# rows that already own each risk:
  `Encrypt=False` is clear text, reported as `config-cleartext-protocol` (as the C# row reports
  `EnableSsl = false`); `TrustServerCertificate=True` is "accept every certificate", a new
  `config-verify-server-certificate`. One `.qlcheck_disable` line per risk across URLs and connection strings.
  **Alternative:** one new id `config-database-encryption` for both, which mirrors nothing (ADR 0012 asks for a
  mirror where one exists) and gives one row two fixes. (changes what a Check reports)
- **D7. Which connection-string keys.** **Recommended:** Microsoft.Data.SqlClient's two, with their probed values
  (`Encrypt` false/no/optional, `TrustServerCertificate` with or without spaces, true/yes), by key in any
  connection string. Npgsql accepts the same `Trust Server Certificate` key and gets the same Finding.
  **Alternative:** also Npgsql `SSL Mode=Disable` and MySQL `SslMode=None|Disabled`; Npgsql's default `Prefer`
  already falls back to clear text silently, so reporting only the explicit form is half the risk with its own
  fix text. (changes what a Check reports)
- **D8. Which connection strings are skipped.** **Recommended:** a local host (`.`, `(local)`, `(localdb)`, the
  shared local list), a single-label host (`Server=db` in compose, plan 38 D6), test paths and `Development` files.
  A dev SQL Server in a container has a self-signed certificate, and `TrustServerCertificate=True` is the documented
  way to reach it. **Alternative:** skip local hosts only, which also reports on-premises NetBIOS names
  (`Server=SQLPROD01`) at the cost of every compose file. (changes what a Check reports)
- **D9. Where the connection-string test lives.** **Recommended:** `ConnectionStrings.Pairs` public in
  `Qlcheck.Secrets` (already the shared connection-string parser, already used by config), the TLS predicate inside
  the config rule. No C# row needs it yet; the C# side (`SqlConnectionStringBuilder.TrustServerCertificate = true`,
  literals) is a follow-up, and moves the predicate when it comes. **Alternative:** a shared
  `Qlcheck.Network.ConnectionStringTls` now, which needs its own pair parser (L10 forbids calling Secrets) or L7/L10
  amended.
- **D10. More clear-text schemes.** **Recommended:** add `amqp`, `mqtt`, `redis` for both Languages at once; drop
  `ldap`. The three have a TLS twin the client libraries take as a scheme (`amqps`, `mqtts`, `rediss`), and
  `rediss`/`amqps` are already in the secret URI regex. `ldap://` is mostly an ADSI path, which has no `LDAPS://`
  form (TLS there is port 636 with `AuthenticationTypes.SecureSocketsLayer`, or Kerberos sealing), and StartTLS
  upgrades an `ldap://` connection invisibly, so the advice would often be wrong. `redis://` inside a private
  network is covered by the config row's single-label and local skips; a named internal host is the real case
  (Redis `AUTH` in clear text). `sb://` (always TLS) and `rabbitmq://` (MassTransit's own scheme, not probed) stay
  out. **Alternative:** also `ldap`, with the message telling the agent to check for StartTLS first; or config only,
  which splits the shared list plan 38 D5 made one. (changes what a Check reports)
- **D11. YAML documentation links.** **Recommended:** skip the documentation keys of design 2. They are shown to
  people, rarely fetched by the service, and often canonical identifiers (the Apache licence URL is printed in the
  licence itself as `http://`), so the message's "tell the user" would fire on every OpenAPI spec and chart.
  Workflows need no skip: `run:` scripts are never one URL, and `env:` and `with:` values are fetched.
  **Alternative:** keep reporting them (plan 38's Risks stance: fix to `https://` or suppress); or skip whole files
  (`Chart.yaml`, `openapi*.yaml`, `.github/workflows/`), which also loses `servers:url` and
  `dependencies:repository`, both fetched. (changes what a Check reports)
- **D12. Enabled by default?** **Recommended:** yes, both new rows, like the five config rows; the skips keep them
  off development files and containers. **Alternative:** opt-in via `!id`. (changes what a Check reports)

## Implementation steps (one commit each, test-first)

1. **Schemes.** Red: `CleartextUrlsTests`: `Host` returns the host for `amqp://u:p@rabbit.corp.io/vh`,
   `mqtt://broker.corp.io:1883`, `redis://cache.corp.io:6379`; null for `amqps://`, `mqtts://`, `rediss://`,
   `ldap://dc1.corp.io/DC=corp,DC=io`, `amqp://localhost`. `CleartextProtocolPatternTests`: a C# `"amqp://..."`
   literal reported. `ConfigCleartextRuleTests`: `"Bus": "amqp://rabbit.corp.io/vh"` reported,
   `redis://redis:6379` in compose quiet. Green: the scheme set, both messages (C# `checks.json:692`, config
   `checks.json:4`), the C# `fixtures.json` row unchanged. Self-scan 0.
2. **Documentation-link keys.** Red: `ConfigCleartextRuleTests` quiet cases for `info: termsOfService:`,
   `info: contact: url:`, `info: license: url:`, top-level and per-tag `externalDocs: url:` in `openapi.yaml`, and
   `home:`, `icon:`, `maintainers: - url:` in `Chart.yaml`; reported: `servers: - url:` (existing),
   `dependencies: - repository:` in `Chart.yaml`, `home:` in `values.yaml`. Green: the key list in
   `ConfigCleartextRule`. Self-scan 0.
3. **Shared pieces for connection strings.** Red: `ConnectionStringsTests` for `Pairs` (pairs for
   `Server=a;Encrypt=no`, null for prose with one `=`, null for a single pair); `CleartextUrlsTests` for
   `IsLocalHost`. Green: `Pairs` public with `HasPairPassword` on it, `IsLocal` renamed public, `ConfigFile.IsDevelopment`
   with `ConfigCleartextRule` on it. Every secret and cleartext test unchanged. Self-scan 0.
4. **`ConfigConnectionRule`.** Red: `tests/Qlcheck.Tests/Languages/Config/ConfigConnectionRuleTests.cs`. Reported:
   `Encrypt=False` and `TrustServerCertificate=True` to `sql.corp.io` in `appsettings.json` (two Findings, one per
   id), `Encrypt=Optional`, `Trust Server Certificate=yes`, `<add name connectionString>` in `web.config`,
   `ConnectionStrings__Orders=...` in compose to `tcp:sql.corp.io,1433`. Quiet: `Encrypt=True`,
   `TrustServerCertificate=False`, `Server=localhost,1433`, `(localdb)\MSSQLLocalDB`, `.\SQLEXPRESS`, `Server=db`,
   `appsettings.Development.json`, a `Tests/` path, prose with `Encrypt=False` and no target key. Green: the rule,
   third in `ConfigLanguage.Rules`; the `config-verify-server-certificate` row; `fixtures.json` pair (path
   `appsettings.json`); `CatalogTests.ConfigEnabledCount` 5 → 6; `QlcheckAppTests` "Checks run" 445 → 446. The
   `config-cleartext-protocol` message gains `Encrypt=False` (design table). Self-scan 0.
5. **`Qlcheck.Network.ContentSecurityPolicy`.** Red: `tests/Qlcheck.Tests/Network/ContentSecurityPolicyTests.cs`
   (`default-src *`, `script-src 'unsafe-eval'`, `'unsafe-inline'` alone reported; with a nonce, a hash or
   `'strict-dynamic'`, and `default-src *; script-src 'self'`, quiet). Green: the move; `RestrictiveCspPattern`
   calls it; L10's reason text. `RestrictiveCspPatternTests` and the C# fixtures unchanged. Self-scan 0.
6. **`<customHeaders>` entries.** Red: `XmlConfigReaderTests`: `<customHeaders><add name="X-Frame-Options"
   value="DENY"/>` is `customHeaders:X-Frame-Options` at the `value` attribute; `<add name value>` elsewhere stays
   `add:name`/`add:value`; `<remove name>` is no header entry. `ConfigLanguageTests` (or `ConfigCliTests`): a
   random `X-Api-Key` header value reports `config-hardcoded-secret` (D5). Green: the reader case. Self-scan 0.
7. **`config-restrictive-csp`.** Red: `tests/Qlcheck.Tests/Languages/Config/ConfigCspRuleTests.cs`. Reported:
   `default-src * 'unsafe-inline'` in `web.config`, a `Web.Release.config` transform with `xdt:Transform`. Quiet:
   `default-src 'self'`, `Content-Security-Policy-Report-Only`, a nonce beside `'unsafe-inline'`, a `Tests/` path.
   Green: `ConfigCspRule`, fourth in `ConfigLanguage.Rules`; the row and its `fixtures.json` pair (path
   `web.config`); `ConfigEnabledCount` 6 → 7; "Checks run" 446 → 447. Self-scan 0.
8. **Self-scan and docs.** `./run .` (expected 0; record the count). README: 450 checks (`:55`, `:188`), the Config
   row 7 "Hard-coded secrets, clear-text URLs and database connections, certificate trust, and permissive CSPs" with
   the scheme list, "How it's built" (`:347-350`). ADR 0012 amended (below). Plan 30 D17 and plan 38 D9, D10 and the
   YAML risk point here. Plans index row. Plan done. Self-scan 0.

### ADR 0012 amendment

- Lines 12-16: the mirrored list adds `config-verify-server-certificate` and `config-restrictive-csp`.
- Lines 17-21: "`Qlcheck.Network` holds the shared clear-text URL test" becomes "the shared clear-text URL and
  Content-Security-Policy tests".

ADR 0005 and 0007 need no change.

## Risks

- **The C# row gets the new schemes without the config row's single-label skip.** `"redis://redis:6379"` in C# is
  reported (`CleartextProtocolPattern.cs:44`); such literals are rare in C#, and aligning the skip is plan 43's
  call, as plan 38 D6 left it.
- **Single-label SQL hosts are skipped** (D8), so an on-premises `Server=SQLPROD01;TrustServerCertificate=True` in
  `appsettings.Production.json` goes unreported.
- **`System.Data.SqlClient` defaults to no encryption**, so its missing `Encrypt` is clear text and not reported;
  only the explicit downgrade is.
- **D5 changes secret results** in `<customHeaders>`: a real secret now reports, and a header whose name looks like
  a secret slot with a non-secret value could too; `SecretValues`' placeholder tests still apply.
- **The documentation-key list is a guess at conventions** (OpenAPI, AsyncAPI, Helm); a project with a `license:
  url:` that is fetched loses it. The list is short and named in the rule's header comment.
- **The CSP move and plan 43** may touch `RestrictiveCspPattern` together (see Depends on).

## Effort

About 2.5 days: steps 1-2 half a day, steps 3-4 one day, steps 5-7 one day, docs an hour.
