# Plan 30: security configuration, the twelve revivals

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 29 (previous in the revival chain; no code dependency)

## Progress

- **Step 1, `SetValues`:** `Queries/SetValues.cs`, syntax only. Also counted as set: a collection or array element
  and a lambda's expression body; a member access on the value (`A.B.ToString()`) is a test. Self-scan 0.
- **Step 2, `no-weak-tls`:** `WeakTlsPattern` (Symbol) and `SecurityFiles.IsSkipped` (test file or generated, D1),
  shared by the plan's twelve rows. Self-scan 0.
- **Step 3, `csrf-enabled`:** `CsrfPattern` (Symbol). `AspNetCoreStubs` gained the antiforgery and request-size
  attributes, `MvcOptions`/`FilterCollection`, and `MapGet`/`MapPost` now return `RouteHandlerBuilder`
  (`IEndpointConventionBuilder`), as the real ones do. Self-scan 0.
- **Step 4, `request-size-limit`:** `RequestSizeLimitPattern` (Symbol). The four owners' namespaces were confirmed
  by compiling a probe against the 10.0 framework (`IISServerOptions` is in `Microsoft.AspNetCore.Builder`,
  `HttpSysOptions` in `Microsoft.AspNetCore.Server.HttpSys`). Self-scan 0.
- **Step 5, `hardcoded-ip`:** `HardcodedIpPattern` (Syntax): shape check first (dotted quad, or two or more colons),
  then `IPAddress.TryParse`; `address:port` by regex (IPv4 or bracketed IPv6) rather than `IPEndPoint.TryParse`, which
  also takes a bare address; URI hosts through `Uri.HostNameType`. Self-scan 0.
- **Step 6, `no-cleartext-protocol`:** `CleartextProtocolPattern` (Symbol). Namespace parameters: `ns`,
  `namespaceURI`, `namespaceUri` and `namespaceName` on any `System.Xml*` method, and `uri` only on
  `XmlNamespaceManager` (`AddNamespace` and friends): the 10.0 docs show `uri` also on `XDocument.Load`, which fetches,
  so it stays reported. Example domains include their subdomains. Self-scan 0.
- **Step 7, `no-world-accessible-file`:** `WorldAccessibleFilePattern` (Symbol). Rule arguments read by parameter
  name through `IObjectCreationOperation` (`identity`, `fileSystemRights`, `type`, the same in all four constructors);
  a write right is any bit of `FileSystemRights.Write` (278), which `Modify` and `FullControl` include and
  `ReadAndExecute` does not; a local identity is followed with `LocalFacts.WrittenBetween`. Self-scan 0.
- **Step 8, `no-xxe`:** `XxePattern` (Symbol): property symbol and declaring type by qualified name, `Parse` by
  constant value of a `DtdProcessing`-typed value, resolvers by `Symbols.Is(XmlUrlResolver)` on a creation or the
  `FileSystemResolver` property. Self-scan 0.
- **Step 9, `verify-server-certificate`:** `ServerCertificatePattern` (Symbol): the four properties by
  `Type.Property` qualified name, `SslStream`'s argument by parameter through `IArgumentOperation`. A method group's
  returns are constant-folded in the same file and read as `true` literals in another. Self-scan 0.
- **Step 10, `ObjectSetup`:** `Queries/ObjectSetup.cs`: initializer members, `local.Member = v` for the local a
  creation initializes or is assigned to (anywhere in the function), and `receiver.Member = v` for a stable receiver
  matched by `SyntaxFactory.AreEquivalent` and the same root symbol. Self-scan 0.
- **Step 11, `cookie-httponly`:** `CookieFlagPattern` (Symbol) with `HttpOnly`/`Secure` entry points over one
  parameterised `Apply`; `AspNetCoreStubs` gained `HttpResponse`, `IResponseCookies`, `CookieOptions`,
  `CookieBuilder` and a writable `IHeaderDictionary`. Self-scan 0.
- **Step 12, `cookie-secure`:** the second row on `CookieFlagPattern` (`Secure`); a cookie missing both flags gets
  one Finding per row (tested). Self-scan 0.
- **Step 13, `json-type-name-handling`:** `JsonTypeNameHandlingPattern` (Symbol, new id, D12). The binder is
  looked for in the creation's members (initializer, or the local's initializer creation) and the receiver's;
  `ObjectSetup.Function` became public for it. A `null` binder counts as none. Self-scan 0.
- **Step 14, `restrictive-csp`:** `RestrictiveCspPattern` (Symbol). `HeaderNames.ContentSecurityPolicy` is a
  `static readonly` field in the 10.0 pack, not a constant, so the key is matched by constant value or by that field's
  symbol. `AspNetCoreStubs` gained `HeaderNames`. Self-scan 0.
- **Step 15, self-scan and docs:** self-scan 0 (no real Findings to fix). README 434 checks (Syntax 173, Symbol 189)
  and two security rows in the sample table (`verify-server-certificate`, `csrf-enabled`); the twelve headings in
  `01-placeholders/security-config.md` marked revived (`restrict-deserialized-types` names `json-type-name-handling`);
  plans index row. Plan done.

## Goal

Revive the twelve Revive rows of `01-placeholders/security-config.md` (revival review #120-#131). Each reports a
setting, attribute or literal that switches off a protection the platform gives by default: cookie flags,
antiforgery, TLS versions and certificate checks, XML entity handling, request size limits, Json.NET type names,
world-writable files, Content-Security-Policy sources, hardcoded addresses and clear-text URLs. An agent adding a
feature writes these lines to make something work, and nothing fails until the code is attacked.

```csharp
handler.ServerCertificateCustomValidationCallback = (m, c, ch, e) => true;   // verify-server-certificate
Response.Cookies.Append("sid", id, new CookieOptions { Secure = true });     // cookie-httponly
var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse }; // no-xxe
```

Checks, S-sized first (plan 01, D9): `no-weak-tls`, `csrf-enabled`, `request-size-limit`, `hardcoded-ip`,
`no-cleartext-protocol`, `no-world-accessible-file`, `no-xxe`, `verify-server-certificate`, `cookie-httponly`,
`cookie-secure`, `json-type-name-handling` (the repurposed `restrict-deserialized-types`, D12), `restrictive-csp`.

Acceptance:
- Red-first tests for each reported and skipped shape below; compiling bad and good fixtures for all twelve rows
  (ASP.NET Core and Json.NET types as stubs inside the fixture, as the theme file's conventions say).
- Counts +12: Syntax +1 (`hardcoded-ip`), Symbol +11.
- Self-scan recorded, expected 0: qlcheck's own `src` has no IP literal, no `http://` literal and none of the APIs
  above (checked 2026-12-08 with `rg`), and its test files are skipped (D1).

## Current state

- **Ids.** None of the twelve ids, nor `json-type-name-handling`, is in `checks.json` or any engine. Bare file names
  below are in `src/Qlcheck/Languages/CSharp/Catalog/` (`Queries/` under it); `GeneratedFiles.cs` is one level up.
- **Engines.** Rows live in `SyntaxEngine.Rows`, `SymbolEngine.Rows` and `TaintEngine.cs` (`Row.Flow` taint specs,
  plus `ssrf` at `TaintEngine.cs:219`); all twelve here are `Row.Handle` rows. `Row.Invoke`/`Row.Attribute` match by
  name only and are what plan 01 removed, so none is used.
- **Taint fit (plan 03).** None of the twelve fits the Taint engine: each judges a configuration value written in
  the code, not data that flows from a Source to a Sink. The neighbouring taint rows stay separate:
  `deserialization-injection` (`TaintEngine.cs:69`, sink `IFormatter.Deserialize` only), `xml-injection`
  (`TaintEngine.cs:232`, `LoadXml`/`Parse` of untrusted text), `untrusted-session-cookie` (`TaintEngine.cs:228`,
  the key and value of `IResponseCookies.Append`, not its options), `regex-dos` (`TaintEngine.cs:192`). A Finding of
  theirs and one of this plan can sit in the same method, on different nodes.
- **Config fit (plan 05, phase 2).** The `config` Language only classifies secrets: `ConfigLanguage.Execute` maps
  every hit through `ConfigSecretRules.CheckFor` (`Languages/Config/ConfigLanguage.cs:54`), and
  `JsonSettingsReader` keeps string values only (`Readers/JsonSettingsReader.cs:9-10`), so a JSON `null` such as
  `"MaxRequestBodySize": null` is not even an entry. Config is also where addresses and URLs belong, so
  `hardcoded-ip` and `no-cleartext-protocol` stay C#-only. Config-file analogues are a follow-up (D17).
  [Plan 38](38-config-security-checks.md) adds `config-cleartext-protocol` (the URL test shared as
  `Qlcheck.Network`, `ConfigLanguage` a rule table) and keeps `hardcoded-ip` C#-only (its D2).
- **Live security Checks.** No live row reports any shape here. Neighbours: `jwt-strong-signature`
  (`SymbolEngine.cs:37`) is the judgment-call message precedent for `csrf-enabled`; the secret rows
  (`SymbolEngine.cs:22,33,34,59`) look at credentials, not addresses; `restrict-cors` (`CorsPattern`, plan 34
  step 6) resolves `CorsPolicyBuilder` by symbol, of the same family but outside this theme.
  `hardcoded-ip` and `no-cleartext-protocol` are free: the review dropped `no-hardcoded-uri` (#143) because these two
  cover its risky literals. Literal overlaps: `magic-literal` (`SyntaxEngine.cs:52`) also fires on an address or URL
  repeated in one file; `no-constant-return` (`SyntaxEngine.cs:67`) also fires on a named method that always returns
  `true` and is passed as a certificate callback (D7).
- **Reusable code.** `Symbols.Is` (`Queries/Symbols.cs:65`) matches a type by qualified metadata name;
  `Symbols.IsCallNamed` (`Queries/Symbols.cs:141`); `PasswordSaltPattern` (`PasswordSaltPattern.cs:68-90`) looks
  through one local that nothing else writes, the shape the cookie and Json.NET rows need; `LocalFacts.WrittenBetween`
  (`Queries/LocalFacts.cs:51`); `Patterns.ReturnsSameLiteral` (`Patterns.cs:709`, private, syntax-only, methods only)
  is the nearest to "every return is constant `true`"; `GeneratedFiles.IsGenerated(path, text)`
  (`GeneratedFiles.cs:14`); `ctx.IsTestFile` (`WalkContext.cs:31`, a path containing `Test`). No query yet answers
  "is this enum member part of a value being set, or only tested" or "which members does this created object get".
- **Platform types** (checked in the .NET 10 and ASP.NET Core 10 reference packs): every BCL member named below
  resolves in fixtures without stubs (`System.IO.FileSystem.AccessControl`, `System.Net.Mail` and
  `System.Net.Requests` are in the shared runtime). ASP.NET Core types (`CookieOptions`, the antiforgery and
  request-size attributes, `DisableAntiforgery`, the four `MaxRequestBodySize` owners, `IHeaderDictionary`,
  `HeaderNames`) and Json.NET are stubbed in fixtures.
- **Theme-file claims now wrong or superseded.** It names the Syntax engine for four rows that become Symbol:
  `csrf-enabled` and `verify-server-certificate` (review: "by symbol"), `no-cleartext-protocol` (`SmtpClient` and
  namespace contexts, D4), `restrictive-csp` (`IHeaderDictionary` and `HeaderNames` by symbol). `request-size-limit`
  loses its 8 MB threshold and `Thresholds.cs` constant (review #128); `restrict-deserialized-types` loses the
  `BinaryFormatter` part (review #129). `verify-server-certificate` lists three properties plus the validator, while
  the review says "four callback properties" (D9).
- **Out of the plan:** the review has no Drop or Defer row for this theme; `request-validation` was already the
  theme's one "Not worth reviving" row (ASP.NET classic only).

## Design

Shared policy: test files and generated code are skipped by all twelve rows (D1). Members, types and attributes are
resolved by symbol through `Symbols.Is` on the qualified name, so a user type with the same simple name never
matches. Values are read with `SemanticModel.GetConstantValue`; a non-constant value counts as a deliberate choice
and is skipped unless a section says otherwise.

### Shared: `Queries/SetValues.cs`

`SetValues.IsSet(expression)`: the expression is part of a value being set, not tested. It climbs through
parentheses, casts, the operands of `|`, the right side of `|=` and the branches of `?:`, and is true when it
reaches the right side of an assignment, a variable or property initializer, an argument, a `return` or an arrow
body. It is false when it meets `~`, `&`, `^`, `==`, `!=`, a pattern, a `case` label, or an argument of
`Enum.HasFlag`. So `SslProtocols.Tls12 | SslProtocols.Tls11` is set, while `p == SslProtocols.Tls`,
`p.HasFlag(SslProtocols.Tls11)` and `mode & ~UnixFileMode.OtherWrite` are not. Plan 32 (`secure-cipher-mode`,
`CipherMode.ECB`) can reuse it.

### Shared: `Queries/ObjectSetup.cs`

`ObjectSetup.Members(model, creation)`: the members a created object gets, as (name, value) pairs, from its object
initializer and, when the creation initializes a local, from `local.Member = value` assignments anywhere in the
same function. `ObjectSetup.Members(model, receiver, function)` does the same for a stable receiver expression
(plan 16's sense: identifiers, `this` and member accesses), for options objects reached through a lambda parameter
(`o.SerializerSettings.TypeNameHandling = ...`). Order is ignored: a later assignment counts as set.

### 1. `no-weak-tls` (Symbol, S)

A member access whose field symbol is `System.Security.Authentication.SslProtocols.Ssl2`, `Ssl3`, `Tls`, `Tls11`
or `Default` (which is `Ssl3 | Tls`, D8), or `System.Net.SecurityProtocolType.Ssl3`, `Tls`, `Tls11`, where
`SetValues.IsSet` is true. Finding on the member access, so `Tls12 | Tls11` points at `Tls11`. Skipped: tests of a
protocol value (see the query), numeric casts such as `(SslProtocols)192`. The compiler's obsolete warnings on some
of these members (SYSLIB0039 on `Tls`, `Tls11`) are not surfaced: qlcheck reports only nullable warnings (plan 02).

### 2. `csrf-enabled` (Symbol, S)

Reported: an attribute resolving to `Microsoft.AspNetCore.Mvc.IgnoreAntiforgeryTokenAttribute` on a controller,
action or Razor Page model; an object creation of that type (a global filter, `options.Filters.Add(new ...())`) and the
type as a generic argument (`Filters.Add<IgnoreAntiforgeryTokenAttribute>()`); a call resolving to
`Microsoft.AspNetCore.Builder.RoutingEndpointConventionBuilderExtensions.DisableAntiforgery`; and
`Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute` with constant `false`, which is what
`DisableAntiforgery()` adds. Finding on the attribute, creation, type argument or the `DisableAntiforgery` name.
The message is a judgment call like `jwt-strong-signature`: the agent asks the user, and a confirmed case gets a
suppression comment.

### 3. `request-size-limit` (Symbol, S)

Reported: an attribute resolving to `Microsoft.AspNetCore.Mvc.DisableRequestSizeLimitAttribute`, and an assignment
of constant `null` to `MaxRequestBodySize` on `KestrelServerLimits`, `IHttpMaxRequestBodySizeFeature`,
`IISServerOptions` or `HttpSysOptions` (property symbol). Not reported: `[RequestSizeLimit(n)]` and numeric
`MaxRequestBodySize` values of any size, `long.MaxValue` included (review #128: no threshold).

### 4. `hardcoded-ip` (Syntax, S)

A string literal (regular, verbatim or raw; interpolated strings are not read, D6) whose value is:
- an IPv4 dotted quad (four decimal parts, each 0-255) or an IPv6 address with at least two colons, confirmed by
  `IPAddress.TryParse`. The shape check comes first because `TryParse` accepts `"1.2"` and `"1"`;
- an address with a port (`"10.12.0.7:8080"`, which `TryParse` rejects; `IPEndPoint.TryParse`);
- or an absolute URI whose host is an address (`Uri.HostNameType` is `IPv4` or `IPv6`) (D2).

Skipped addresses: loopback (`127.0.0.0/8`, `::1`), unspecified (`0.0.0.0`, `::`), broadcast `255.255.255.255`,
the documentation ranges `192.0.2.0/24`, `198.51.100.0/24`, `203.0.113.0/24` and `2001:db8::/32`, the cloud
metadata address `169.254.169.254`, and netmasks (`255.255.255.0`: ones then zeros) (D2). Skipped contexts: version
contexts (`new Version(...)`, `Version.Parse`/`TryParse`, `[AssemblyVersion]`, `[AssemblyFileVersion]`,
`[AssemblyInformationalVersion]`), matched by name since the engine is Syntax. Finding on the literal.

### 5. `no-cleartext-protocol` (Symbol, S-M)

A string literal that `Uri.TryCreate(..., UriKind.Absolute)` accepts with a non-empty host and scheme `http`,
`ftp`, `telnet` or `ws` (D5); plus an assignment of constant `false` to `System.Net.Mail.SmtpClient.EnableSsl`,
in an initializer or a statement. Literals that do not parse are skipped for free: `"http://"` alone (prefix
tests), `"http://{0}/x"` (format strings), `"http://*:5000"` and `"http://+:80"` (checked with a probe,
2026-12-08). Skipped hosts: `localhost`, loopback addresses, `*.localhost`, `*.local`, `example.com`, `example.org`,
`example.net` and `*.example`, and the wildcard listen addresses `0.0.0.0` and `[::]` (D3). Skipped contexts:
attribute arguments (review #124); XML namespace and schema identifiers (D4): a host in a short list
(`www.w3.org`, `schemas.*`, `json-schema.org`, `purl.org`, `docs.oasis-open.org`, `xmlns.com`, `ns.adobe.com`), a
literal converted to `System.Xml.Linq.XNamespace` or passed to `XNamespace.Get`, an argument whose parameter is
named `ns`, `namespaceURI` or `namespaceName` on a method of a `System.Xml*` type, and a `const` whose name ends
in `Namespace`, `Ns` or `Xmlns`. Finding on the literal or the `EnableSsl` assignment.

### 6. `no-world-accessible-file` (Symbol, M)

Narrowed to world-writable (review #126):
- `System.IO.UnixFileMode.OtherWrite` where `SetValues.IsSet` is true (it covers `File.SetUnixFileMode`,
  `Directory.CreateDirectory(path, mode)` and `FileStreamOptions.UnixCreateMode` without listing them);
- an object creation of `System.Security.AccessControl.FileSystemAccessRule` whose identity is Everyone (the string
  `"Everyone"`, `new NTAccount("Everyone")`, or `new SecurityIdentifier(WellKnownSidType.WorldSid, ...)`, directly or
  through one local as in `PasswordSaltPattern`), whose rights are a constant containing `Write`, `Modify` or
  `FullControl`, and whose `AccessControlType` is `Allow`.

Not reported: `OtherRead`/`OtherExecute` (0644, 0755), `GroupWrite`, a `Deny` rule, other accounts (`Users`,
`AuthenticatedUserSid`), non-constant rights. Finding on the `OtherWrite` access or the rule creation.

### 7. `no-xxe` (Symbol, M)

.NET Core semantics (review #127). Reported: `DtdProcessing.Parse` set (`SetValues.IsSet`) on the `DtdProcessing`
property of `System.Xml.XmlReaderSettings` or `System.Xml.XmlTextReader`, in an initializer or an assignment; and
an `XmlResolver` property of `XmlReaderSettings`, `XmlDocument` or `XmlTextReader` set to an object creation of
`System.Xml.XmlUrlResolver` (or a subclass) or to `XmlResolver.FileSystemResolver`. Not reported: `null`,
`XmlResolver.ThrowingResolver`, `XmlSecureResolver` (obsolete, resolves nothing since .NET 7), other custom
resolvers (a deliberate choice), a parameter or field of unknown value, `DtdProcessing.Ignore`/`Prohibit`, a plain
`XmlDocument.LoadXml` (safe on .NET Core; untrusted text there is `xml-injection`'s), and an `XmlTextReader` that
never sets `DtdProcessing` (D14). Finding on the assignment or initializer member.

### 8. `verify-server-certificate` (Symbol, M)

An accept-all callback set (`=` or `+=`) on `ServicePointManager.ServerCertificateValidationCallback`,
`HttpWebRequest.ServerCertificateValidationCallback`, `HttpClientHandler.ServerCertificateCustomValidationCallback`
or `SslClientAuthenticationOptions.RemoteCertificateValidationCallback` (property symbols), or passed as the
`userCertificateValidationCallback` argument of an `SslStream` constructor (D9); plus any reference to
`HttpClientHandler.DangerousAcceptAnyServerCertificateValidator`. Accept-all: a lambda or anonymous method whose
expression body, or every `return`, is constant `true`; or a method group naming a method in the compilation with
source whose every return is constant `true`. Not reported: a callback that reads any parameter
(`e == SslPolicyErrors.None`, thumbprint pinning), a body with a `throw` or any other return value. Finding on the
assignment or argument.

### 9-10. `cookie-httponly` and `cookie-secure` (Symbol, M; one handler)

`CookieFlagPattern.Apply(property)` (`"HttpOnly"`, `"Secure"`), two rows over one handler (review #120, #121).
Candidates (D10):
- an object creation (explicit or target-typed `new()`) of `Microsoft.AspNetCore.Http.CookieOptions` whose
  `ObjectSetup.Members` does not include the property; any value counts as set, so an explicit `false` or
  `!env.IsDevelopment()` is a visible choice and is not reported (review #120);
- a two-argument `IResponseCookies.Append(key, value)`, which has neither flag.

Skipped: the copy constructor `new CookieOptions(other)`, a creation passed to `IResponseCookies.Delete` (a delete
needs path and domain, not flags), `CookieBuilder` (`options.Cookie.HttpOnly` on authentication, session and
antiforgery cookies, true by default there), `System.Net.Cookie` and `System.Web.HttpCookie` (review: ASP.NET Core
only). No global-policy reading in v1 (review #121): the messages name `CookiePolicyOptions` instead (D11).
Finding on the creation or the `Append` call.

### 11. `json-type-name-handling` (Symbol, M; was `restrict-deserialized-types`, D12)

An assignment of a constant `Newtonsoft.Json.TypeNameHandling` other than `None` to `TypeNameHandling` on
`Newtonsoft.Json.JsonSerializerSettings` or `Newtonsoft.Json.JsonSerializer` (initializer or statement), where
`ObjectSetup.Members` for that object or receiver sets neither `SerializationBinder` nor the obsolete `Binder`, or
sets them only to `new DefaultSerializationBinder()`, which allows every type. Covers
`JsonConvert.DefaultSettings = () => new JsonSerializerSettings { ... }` and
`AddNewtonsoftJson(o => o.SerializerSettings.TypeNameHandling = ...)`. Not reported: `TypeNameHandling.None`,
non-constant values, attribute-level `[JsonProperty(TypeNameHandling = ...)]` (D13), `BinaryFormatter` (SYSLIB0011,
removed in .NET 9; untrusted flows into `IFormatter.Deserialize` stay `deserialization-injection`'s), and
`System.Text.Json`, which only reads type discriminators declared with `[JsonDerivedType]`. Finding on the
`TypeNameHandling` assignment.

### 12. `restrictive-csp` (Symbol, M)

A Content-Security-Policy value set on a `Microsoft.AspNetCore.Http.IHeaderDictionary`: the indexer, `Append`,
`Add` or `TryAdd` with key `"Content-Security-Policy"` (constant, case-insensitive) or
`HeaderNames.ContentSecurityPolicy`, or the `ContentSecurityPolicy` property. The value is a constant string, or an
interpolated string read as its text parts with each hole as an opaque source token (nonces are always
interpolated). The effective script directive is `script-src` if present, else `default-src` (D15); it is reported
when it contains `'unsafe-eval'`, a bare `*`, or `'unsafe-inline'` without a `'nonce-...'`, `'sha256-...'`-style
hash or `'strict-dynamic'` next to it, since browsers ignore `'unsafe-inline'` then (D16). Not reported: the
`Content-Security-Policy-Report-Only` header (enforces nothing), other directives, non-constant values, fluent CSP
builders (NWebsec, NetEscapades; review #130: later). Finding on the value.

### Messages

| Row | Message |
|---|---|
| `no-weak-tls` | Do not enable SSL 2.0, SSL 3.0, TLS 1.0 or TLS 1.1: they have known attacks, and current servers refuse them. Let the operating system choose (`SslProtocols.None`, `SecurityProtocolType.SystemDefault`), or allow only `SslProtocols.Tls12 \| SslProtocols.Tls13`. |
| `csrf-enabled` | Antiforgery validation is turned off here. Do not decide yourself whether that is safe: ask the user how this endpoint is called. It is fine when clients authenticate with a bearer token in a header and never with a cookie. If the browser sends a cookie or Windows credentials automatically, another site can submit requests in the user's name: remove `[IgnoreAntiforgeryToken]` or `.DisableAntiforgery()` and send the token. If the user confirms it is fine, add `// qlcheck-ignore: csrf-enabled checked-on:<YYYY-MM-DD>` on this line or the line above to suppress this finding for one year, after which it resurfaces for re-evaluation. |
| `request-size-limit` | Do not remove the request body size limit: any client can then send a body large enough to exhaust memory or disk. Set a limit sized to the largest body this endpoint must accept (`[RequestSizeLimit(bytes)]`, or a number for `MaxRequestBodySize`) instead of `[DisableRequestSizeLimit]` or `null`. |
| `hardcoded-ip` | Do not hardcode an IP address: it differs between environments and changes when the host moves, and then needs a new build. Read it from configuration (`appsettings.json`, an environment variable), or use a host name. |
| `no-cleartext-protocol` | Do not connect over a clear-text protocol (`http://`, `ws://`, `ftp://`, `telnet://`, SMTP with `EnableSsl = false`): anyone on the network path can read and change the traffic. Use the TLS form (`https://`, `wss://`, `ftps://`, SSH, `EnableSsl = true`). If this URL is only an identifier that is never fetched, such as an XML namespace, tell the user. |
| `no-world-accessible-file` | Do not let every user on the machine write this file or directory: any local account or compromised service can then replace its contents. Remove `UnixFileMode.OtherWrite`, or grant write access to a specific account instead of Everyone. |
| `no-xxe` | Do not let this XML parser process DTDs or resolve external resources: a crafted document can then read local files, call internal URLs, or expand entities until memory runs out (XXE). Keep `DtdProcessing.Prohibit` (the default), and leave `XmlResolver` unset or set it to `XmlResolver.ThrowingResolver`. |
| `verify-server-certificate` | Do not accept every server certificate: any machine between the client and the server can then pose as the server and read or change the traffic. Remove the callback, or accept only `sslPolicyErrors == SslPolicyErrors.None`. For a self-signed development certificate, trust it on the machine (`dotnet dev-certs https --trust`) or pin its thumbprint. |
| `cookie-httponly` | Set `HttpOnly = true` on this cookie: without it any script on the page, injected script included, can read it, and a stolen session cookie gives the attacker the session. If client-side script must read this cookie (an XSRF token a SPA sends back), set `HttpOnly = false` explicitly to record that choice. If the app enforces it for every cookie with `CookiePolicyOptions.HttpOnly = HttpOnlyPolicy.Always`, tell the user. |
| `cookie-secure` | Set `Secure = true` on this cookie: without it the browser also sends it over plain HTTP, where anyone on the network can read it. If the app enforces it for every cookie with `CookiePolicyOptions.Secure = CookieSecurePolicy.Always`, tell the user. |
| `json-type-name-handling` | Do not let Json.NET read type names from the JSON (`TypeNameHandling` other than `None`) without a `SerializationBinder` that allows only known types: a crafted document can then create any loadable type and run code while it is built. Use `TypeNameHandling.None`, or set `SerializationBinder` to a binder that allows only the types this data may contain. |
| `restrictive-csp` | This Content-Security-Policy lets scripts run from any source or inline (`*`, `'unsafe-inline'`, `'unsafe-eval'`), so it does not stop injected script (XSS). Allow only the sources the page needs (`'self'`, named hosts), and mark inline scripts with a nonce or hash instead of `'unsafe-inline'`. |

## Decisions

Resolved:

Each "(user, revival review 2026-12-05)", rows #120-#131:

- **`cookie-httponly`:** `CookieOptions` only; a missing `HttpOnly` is reported, an explicit `false` is not; one
  parameterised handler shared with `cookie-secure`.
- **`cookie-secure`:** same shape for `Secure`; no global-policy reading in v1; message names `CookiePolicyOptions`.
- **`csrf-enabled`:** `[IgnoreAntiforgeryToken]`, `.DisableAntiforgery()` by symbol; judgment-call message.
- **`hardcoded-ip`:** as planned (loopback, unspecified, broadcast, documentation, version contexts out); tests skipped.
- **`no-cleartext-protocol`:** `http`/`ftp`/`telnet` literals and `EnableSsl = false`; loopback, `*.local`, XML
  namespaces, `example.*`, attribute arguments and test files excluded.
- **`no-weak-tls`:** `Ssl2`, `Ssl3`, `Tls`, `Tls11` by symbol; suggest `Tls12 | Tls13` or `SslProtocols.None`.
- **`no-world-accessible-file`:** world-writable only (`OtherWrite`, Everyone write/modify/full control).
- **`no-xxe`:** .NET Core semantics, `DtdProcessing.Parse` or a non-null `XmlResolver`; no overlap with `xml-injection`.
- **`request-size-limit`:** unbounded bodies only, no size threshold.
- **`restrict-deserialized-types`:** repurposed to Json.NET `TypeNameHandling` without a binder; `BinaryFormatter`
  dropped; id and message reworded.
- **`restrictive-csp`:** `script-src`/`default-src` with `'unsafe-eval'`, `'unsafe-inline'`, bare `*`; builders later.
- **`verify-server-certificate`:** accept-all callbacks by symbol, plus `DangerousAcceptAnyServerCertificateValidator`.

Also: one theme file per plan, S-sized first (plan 01, D9); fixtures compile, framework types stubbed (plan 01, G1).

Agreed with the recommendation (user, 2026-12-08):

- **D1. Test files and generated code.** Recommended: all twelve rows skip both. Test code does not ship, and it
  legitimately uses accept-all certificates against a test server, `http://localhost`, and weak settings to test
  that they are rejected; generated clients (`dotnet-svcutil`'s `Reference.cs`) carry `http://` endpoints nobody
  edits. Alternative: skip test files only for `hardcoded-ip` and `no-cleartext-protocol`, as the review names.
- **D2. `hardcoded-ip` shapes.** Recommended: the whole literal is an address, an `address:port`, or a URI whose host
  is an address; also skip `169.254.169.254` (the fixed cloud metadata address, which no configuration would change)
  and netmasks. Alternative: any dotted quad inside a literal, which also matches OIDs (`1.3.6.1.4.1`), version
  numbers in text, and connection strings (`Server=10.0.0.5`, which this recommendation misses).
- **D3. Wildcard listen addresses** (`http://0.0.0.0:5000`, `http://[::]:80`) in `no-cleartext-protocol`.
  Recommended: skip; they are where a server listens, usually behind a proxy that terminates TLS, not a destination
  (`*` and `+` forms do not parse as URIs and are skipped anyway). Alternative: report them like any `http://` URL.
- **D4. XML namespace identifiers.** Recommended: the host list plus the symbol contexts in design 5 (so the row is
  Symbol, as it already is for `SmtpClient.EnableSsl`). Alternative: the host list only, in the Syntax engine, which
  reports every custom namespace (`http://mycompany.com/schemas/order`) used with `XNamespace` or SOAP code.
- **D5. `ws://`.** Recommended: include it with the review's three schemes; a WebSocket over `ws://` is clear text
  like `http://`, and `wss://` is the fix. Alternative: the review's list only.
- **D6. Interpolated strings** in `hardcoded-ip` and `no-cleartext-protocol`. Recommended: not read in v1; a hole is
  usually the host (`$"http://{host}/"`), which is configuration. Alternative: read their text parts, which finds
  `$"http://10.0.0.5:{port}"` but also `$"http://{host}"` with an unknown host.
- **D7. Double Findings.** `"http://10.0.0.5/api"` gets both `hardcoded-ip` and `no-cleartext-protocol`; a repeated
  literal also gets `magic-literal`; a named accept-all certificate method also gets `no-constant-return`.
  Recommended: accept all; each names a different fix. Alternative: `hardcoded-ip` skips URI hosts with a clear-text
  scheme.
- **D8. `SslProtocols.Default`.** Recommended: report it; it means `Ssl3 | Tls`. Alternative: the review's four names.
- **D9. Certificate callback sinks.** The review says "four callback properties"; the theme lists three plus the
  validator. Recommended: the fourth is `HttpWebRequest.ServerCertificateValidationCallback` (it exists in .NET 10),
  plus the `SslStream` constructor's `userCertificateValidationCallback` argument, the common raw-socket form; method
  groups are followed into methods with source. Alternative: the theme's three properties and lambdas only.
- **D10. Cookie candidates.** Recommended: a `CookieOptions` creation without the flag wherever it goes (returned
  from a helper or stored, not only passed to `Append`), plus the two-argument `Append(key, value)`; skip the copy
  constructor and options passed to `Delete`. Alternative: only creations passed directly to `Append`, which misses
  helper-built options and the commonest shape, `Append` with no options at all.
- **D11. `cookie-httponly` names `CookiePolicyOptions.HttpOnly = HttpOnlyPolicy.Always`**, as `cookie-secure` names
  `Secure = Always`. Recommended: yes, symmetric. Reading the global policy (a Compilation-engine row that finds
  `UseCookiePolicy` and the options anywhere in the project) is a follow-up if the rows prove noisy. Alternative: only
  `cookie-secure` names a policy. Done by [plan 37](37-security-follow-ups.md) (D8) without a Compilation-engine row:
  a per-compilation `CookiePolicy` query silences a row whose flag `UseCookiePolicy` and an unconditional `Always`
  enforce.
- **D12. New id.** Recommended: `json-type-name-handling`, naming the setting; the old id promised a general
  restriction it no longer checks. Alternative: keep `restrict-deserialized-types` with the new message.
- **D13. Attribute-level `TypeNameHandling`** (`[JsonProperty(TypeNameHandling = ...)]`, `ItemTypeNameHandling` on
  `[JsonObject]`/`[JsonContainer]`). Recommended: not in v1; the binder lives on whatever serializer reads the type,
  which the attribute's file does not show. Alternative: report them with a message asking to confirm a binder.
  Adding a Json.NET sink to `deserialization-injection` is also left out (a Taint follow-up). Done by
  [plan 37](37-security-follow-ups.md) (D1): the sink fires at the call, where the deserialized type's attributes and
  the settings' binder are both visible.
- **D14. `XmlTextReader` defaults.** `new XmlTextReader(...)` parses DTDs unless told otherwise. Recommended: not
  reported; the review scoped the row to explicit settings, and `XmlTextReader` is legacy, rare in .NET Core code.
  Alternative: report each `XmlTextReader` creation that does not set `DtdProcessing` to `Prohibit` or `Ignore`.
- **D15. Which CSP directive.** Recommended: judge the effective script directive, `script-src` when present, else
  `default-src`; `default-src *; script-src 'self'` lets no foreign script run. Alternative: judge both directives
  separately, which reports that policy for `default-src *`.
- **D16. `'unsafe-inline'` with a nonce or hash.** Recommended: not reported; CSP2 browsers ignore `'unsafe-inline'`
  when a nonce, hash or `'strict-dynamic'` is in the same directive, and the pair is the documented fallback for old
  browsers. Alternative: report every `'unsafe-inline'`.
- **D17. Config-file analogues** (`web.config` `<httpCookies httpOnlyCookies="false" requireSSL="false">`,
  `"Kestrel": { "Limits": { "MaxRequestBodySize": null } }` in `appsettings.json`, a CSP in `<customHeaders>`).
  Recommended: out of this plan; they need non-string entries in `JsonSettingsReader` and a non-secret classifier in
  the `config` Language, a plan of their own. Alternative: add `config-*` rows here.
  [Plan 38](38-config-security-checks.md) built the non-secret rule table and its first row,
  `config-cleartext-protocol`; these three examples stay open there (its D9), one table row each.
  [Plan 42](42-config-security-rows.md) settled them: the `<customHeaders>` CSP is `config-restrictive-csp` (its
  D3-D5); `<httpCookies>` and `MaxRequestBodySize: null` are dropped (its D1, D2).

## Implementation steps (one commit each, test-first)

1. **`SetValues` query.** Red: `x = A.B`, `new S { P = A.B }`, `F(A.B)`, `return A.B`, `A.C | A.B`, `p |= A.B`,
   `c ? A.B : A.C` are set; `p == A.B`, `p.HasFlag(A.B)`, `p & ~A.B`, `p is A.B`, `case A.B:` are not. Green: the
   query and its tests in `Queries/`.
2. **`no-weak-tls`.** Red: `handler.SslProtocols = SslProtocols.Tls11`, `Tls12 | Tls11` (Finding on `Tls11`),
   `SslProtocols.Default`, `ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls` are reported; `Tls12 |
   Tls13`, `SslProtocols.None`, `SystemDefault`, `p == SslProtocols.Tls`, `p.HasFlag(SslProtocols.Tls11)`, a user enum
   named `SslProtocols`, a test file are not. Green: pattern, row (Symbol), message, bad and good fixtures, counts +1.
3. **`csrf-enabled`.** Red, with stubs: `[IgnoreAntiforgeryToken]` on an action and on a controller,
   `new IgnoreAntiforgeryTokenAttribute()` in `Filters.Add`, `Filters.Add<IgnoreAntiforgeryTokenAttribute>()`,
   `app.MapPost(...).DisableAntiforgery()`, `[RequireAntiforgeryToken(false)]` are reported;
   `[ValidateAntiForgeryToken]`, `[RequireAntiforgeryToken]`, a user `DisableAntiforgery` method and a user attribute
   of the same name are not.
   Green: pattern, row (Symbol), judgment-call message, fixtures, counts +1.
4. **`request-size-limit`.** Red: `[DisableRequestSizeLimit]`, `options.Limits.MaxRequestBodySize = null`,
   `feature.MaxRequestBodySize = null`, `IISServerOptions` in an initializer are reported;
   `[RequestSizeLimit(100_000_000)]`, `MaxRequestBodySize = long.MaxValue`, `= 10_000_000` and a user property named
   `MaxRequestBodySize` are not. Green: pattern, row (Symbol), message, fixtures, counts +1.
5. **`hardcoded-ip`.** Red: `IPAddress.Parse("10.12.0.7")`, `"10.12.0.7:8080"`, `"2001:4860::8888"`,
   `"http://10.1.2.3/api"` are reported; `"127.0.0.1"`, `"::1"`, `"0.0.0.0"`, `"255.255.255.255"`, `"192.0.2.10"`,
   `"2001:db8::1"`, `"169.254.169.254"`, `"255.255.255.0"`, `"1.2"`, `"1.3.6.1.4.1"`, `new Version("1.2.3.4")`,
   `[assembly: AssemblyVersion("1.2.3.4")]`, an interpolated string, a test file and a generated file are not. Green:
   pattern, row (Syntax), message, fixtures, counts +1.
6. **`no-cleartext-protocol`.** Red: `new Uri("http://payments.example.io/charge")`, `"ftp://files.corp.io/"`,
   `"ws://feed.corp.io"`, `new SmtpClient { EnableSsl = false }`, `client.EnableSsl = false` are reported;
   `https://`, `http://localhost:5000`, `http://127.0.0.1`, `http://printer.local`, `http://example.com`,
   `http://0.0.0.0:5000`, `"http://"`, `"http://{0}"`, `http://www.w3.org/2001/XMLSchema`, an `XNamespace`
   initializer, `AddNamespace("p", "http://corp.io/ns")`, `const string OrderNamespace = "http://..."`, an attribute
   argument, a test file are not. Green: pattern, row (Symbol), message, fixtures, counts +1.
7. **`no-world-accessible-file`.** Red: `File.SetUnixFileMode(p, UserRead | OtherWrite)`,
   `Directory.CreateDirectory(p, ... | OtherWrite)`, `new FileStreamOptions { UnixCreateMode = ... | OtherWrite }`,
   a `FileSystemAccessRule` for `WorldSid` with `Modify` and `Allow`, one for `"Everyone"` with `FullControl` are
   reported; `OtherRead | OtherExecute`, `GroupWrite`, `(mode & UnixFileMode.OtherWrite) != 0`, a `Deny` rule, a
   `ReadAndExecute` rule, a rule for `"Administrators"` are not. Green: pattern, row (Symbol), message, fixtures,
   counts +1.
8. **`no-xxe`.** Red: `new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse }`, `settings.XmlResolver = new
   XmlUrlResolver()`, `doc.XmlResolver = new XmlUrlResolver()`, `reader.DtdProcessing = DtdProcessing.Parse` on an
   `XmlTextReader`, `XmlResolver.FileSystemResolver` are reported; `Prohibit`, `Ignore`, `XmlResolver = null`,
   `XmlResolver.ThrowingResolver`, `new XmlSecureResolver(...)`, a resolver parameter, `doc.LoadXml(text)`,
   `new XmlTextReader(stream)` alone are not. Green: pattern, row (Symbol), message, fixtures, counts +1.
9. **`verify-server-certificate`.** Red: `ServerCertificateCustomValidationCallback = (m, c, ch, e) => true`, a block
   lambda returning `true` on every path, `ServicePointManager.ServerCertificateValidationCallback += delegate { return
   true; }`, a method group whose method returns `true`, `new SslStream(s, false, (a, b, c, d) => true)`,
   `HttpClientHandler.DangerousAcceptAnyServerCertificateValidator` are reported; `e == SslPolicyErrors.None`, a
   thumbprint check, a lambda that throws on one path, a test file are not. Green: pattern, row (Symbol), message,
   fixtures, counts +1.
10. **`ObjectSetup` query.** Red: members from an initializer, from `local.P = v` after the creation and before it in
    source order, from `o.Settings.P = v` on a stable receiver; a second local assigned from the first, and a member
    set on another instance, are not counted. Green: the query and its tests.
11. **`cookie-httponly`.** Red, with stubs: `new CookieOptions { Secure = true }` passed to `Append`, target-typed
    `new() { Secure = true }`, options returned from a helper, `Append("k", v)` with two arguments are reported;
    `HttpOnly = true`, `HttpOnly = false`, `HttpOnly = flag`, `opts.HttpOnly = true` on the local later,
    `new CookieOptions(other)`, options passed to `Delete`, `options.Cookie.HttpOnly` on a `CookieBuilder`, a user
    `CookieOptions` type are not. Green: `CookieFlagPattern`, row (Symbol), message, fixtures, counts +1.
12. **`cookie-secure`.** Red: the same shapes for `Secure`, and one `CookieOptions` missing both flags gives one
    Finding per row. Green: second row on `CookieFlagPattern`, message, fixtures, counts +1.
13. **`json-type-name-handling`.** Red, with Json.NET stubs: `new JsonSerializerSettings { TypeNameHandling =
    TypeNameHandling.Auto }`, `settings.TypeNameHandling = All` on a local, `o.SerializerSettings.TypeNameHandling =
    Objects` in an `AddNewtonsoftJson` lambda, a binder set to `new DefaultSerializationBinder()` are reported;
    `TypeNameHandling.None`, an allow-list `SerializationBinder` in the initializer or set later on the same local or
    receiver, a non-constant value, `[JsonProperty(TypeNameHandling = ...)]`, `BinaryFormatter` are not. Green:
    pattern, row (Symbol) under the new id, message, fixtures, counts +1.
14. **`restrictive-csp`.** Red, with stubs: the indexer with `"script-src 'unsafe-inline'"`, `Append` with
    `"default-src *"`, `HeaderNames.ContentSecurityPolicy` with `'unsafe-eval'`, the `ContentSecurityPolicy` property,
    an interpolated `$"script-src 'self' 'unsafe-eval' 'nonce-{n}'"` are reported; `"default-src 'self'"`,
    `"default-src *; script-src 'self'"`, `$"script-src 'nonce-{n}' 'unsafe-inline'"`, `style-src 'unsafe-inline'`, the
    report-only header, a non-constant value are not. Green: pattern, row (Symbol), message, fixtures, counts +1.
15. **Self-scan and docs.** `./run .` (expected 0; record the count and fix real Findings in this step); README
    counts +12 (Syntax +1, Symbol +11) and the security sample rows; `01-placeholders/security-config.md`: each of the
    twelve section headings gets "- revived by plan 30" (`restrict-deserialized-types` also names its new id);
    plans index row; plan done.
