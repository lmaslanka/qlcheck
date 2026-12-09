# Plan 40: advice every target framework has, round 2

Status: Done 2026-12-09 (agreed 2026-12-09, drafted 2026-12-09) · Depends on: 36 (its D1 reword-not-skip, D5 older-message consts, step 6's
`LookupGuards.CanCall` and `TargetFrameworks.NetCore20`, and the second inventory table this plan finishes); 39
(`prefer-async-overload` and its `NewerTwins` table, which this plan replaces); 24a (`TargetFrameworks.Allow`, its
D4). Lands after plan 41 if plan 41 rewords a crypto message this plan gates (`unpredictable-random` above all): the
older wordings here are written from the json text as it then stands.

## Progress

- **Step 1, the index and the query (D1, D2, D3, D9):** `tools/FrameworkApis.cs` (a file-based app) reads 18 packs
  (`NETStandard.Library` 2.0.3, `NETStandard.Library.Ref` 2.1.0, `Microsoft.NETCore.App` 2.0.0 and 2.1.0,
  `Microsoft.NETCore.App.Ref` 3.0.0, 3.1.0, 5.0.0, 6.0.0, 7.0.0, 8.0.22, 9.0.11, 10.0.0,
  `Microsoft.NETFramework.ReferenceAssemblies.net462` to `net481` 1.0.3; every one downloaded from nuget.org, none
  missing) and writes `Catalog/framework-apis.tsv`, embedded: 31,473 members newer than netstandard2.0, 9,278 lines
  after collapsing, 1.16 MB. `Queries/FrameworkApis.cs`: `Of(ISymbol)` (accessor to its property, `ReducedFrom`,
  `OriginalDefinition`; null for a source declaration, so a polyfill counts), `Of(string)`, both climbing member → type
  → outer type; `IdOf`; `NewestNet` from the header. `ApiAvailability.NetFramework`, read by `Has`;
  `TargetFrameworks.Allow(ctx, ISymbol)` and `Allow(ctx, string)`. `FrameworkApisTests` (the step's seven cases, a
  source `IsExternalInit` null, `Span<T>.Slice` reading `Span<T>`'s line, the id canonicalization) and
  `TargetFrameworksTests` (by symbol, by id, `Has` on .NET Framework). No row uses them yet. The index's facts match
  the plan's "docs" column for .NET Framework (`Tls13` 4.8, `SystemDefault` 4.7, `RSA.Create(int)` and `ToHashSet`
  4.7.2, `AesGcm` none). **Changes from the design:** (1) Roslyn 5.9 writes a generic type named in its own members'
  signatures as `` Span`1 `` (and `` Dictionary`2.Enumerator`0 ``) from metadata without nullable annotations and as
  `` Span{`0} `` (`` Dictionary{`0,`1}.Enumerator ``) from metadata with them, so `Span<T>.Slice` read as .NET Core
  3.0; `FrameworkApis.Canonical` maps both to the first form, and the generator references `Qlcheck.csproj`
  (`#:project`, `InternalsVisibleTo FrameworkApis`) to write ids with `FrameworkApis.IdOf`, so both sides share one
  function. Roslyn 5.9 also appends `~ReturnType` to every method id, which the plan's sample lacks; the index keeps
  it. (2) The packs are `<PackageDownload>` items in `tools/Directory.Build.targets`, which `dotnet run
  tools/FrameworkApis.cs` restores itself, not a scratch project the generator restores: `no-path-resolution` reports
  every `Process.Start`. (3) 9,278 lines and 1.16 MB, not about 5,700 and 0.5 MB: the `~ReturnType` suffixes and
  .NET 7's generic-math members. (4) The index corrects three of the plan's facts, and wins (Risks):
  `TcpClient.ConnectAsync(IPEndPoint)` and `TcpListener.AcceptTcpClientAsync(CancellationToken)` are .NET 6, not 5;
  `DbConnection.GetSchemaAsync(CancellationToken)` is .NET 5, not 7. Self-scan 0.
- **Step 2, symbol tests on the index:** `PreferAsyncOverloadPattern.IsAvailable(ctx, twin)` asks
  `TargetFrameworks.Allow(ctx, method)` for the twin and each method it overrides; `NewerTwins`, `TokenSuffix` and the
  `DisposeAsync` case are gone (each `DisposeAsync` override has its own line). `LookupGuards.CanCall` keeps a found
  method when `TargetFrameworks.Allow(ctx, method)`; `NetCore20Types` is gone. `PreferAsyncOverloadPatternTests`: on
  `netstandard2.0`, `tcp.Connect(endPoint)` and `connection.GetSchema()` not reported, `tcp.Connect(host, port)` and
  `listener.AcceptTcpClient()` with `ct` in scope reported without a token; `GetSchema()` not reported on
  `netcoreapp3.1`, reported on `net5.0`. `LookupGuardsTests`: `CanCall` per target (`Dictionary.TryAdd` denied on
  `net48`, allowed on `netstandard2.1`; `ConcurrentDictionary.TryAdd` allowed on `net48` and `netstandard2.0`;
  `TryGetValue` allowed on `net48`, which the old type table denied; a source `CollectionExtensions.GetValueOrDefault`
  allowed on `netstandard2.0` and `net48`). Every existing case stays green, `CancelAsync` on `net6.0` included.
  **Change from the design:** `GetSchema()` is reported from `net5.0`, not `net7.0` (step 1's fact). Self-scan 0.
- **Step 3, hashes and random bytes (D4, D5):** each row names its API by documentation id in a const ending in
  `Api` beside its older wording. `no-weak-hash`: `BeforeHashDataMessage` below `SHA256.HashData(byte[])` (.NET 5);
  `CryptoFactories.Report` takes the message (`robust-cipher` passes the json one until step 4). `password-salt`:
  `BeforeGetBytesMessage` below `RandomNumberGenerator.GetBytes(int)` (.NET 6). `unpredictable-iv`:
  `BeforeGetBytesIvMessage` ("(`aes.GenerateIV()`)" only) below the same. `no-plaintext-password`: `Compose(pbkdf2,
  constructor)` from `Premise`, the newest of `Rfc2898DeriveBytes.Pbkdf2` (.NET 6), `new Rfc2898DeriveBytes(password,
  salt, 600000, HashAlgorithmName.SHA256)` (.NET Core 2.0, .NET Standard 2.1, .NET Framework 4.7.2) or `KeyDerivation.Pbkdf2`
  from the package, and the unchanged requirements. `unpredictable-random`: `Compose(members)` names the
  `RandomNumberGenerator` members every target has (`GetInt32` .NET Core 3.0 and .NET Standard 2.1, `GetBytes(int)`
  .NET 6, `GetHexString` and `GetString` .NET 8), none: "Use `RandomNumberGenerator.Create()` and `GetBytes`.", rebased
  on plan 41's json text (its wording is unchanged by plan 41). Tests: each row's older text on `netstandard2.0`, `net48`
  and the version just below its API (`netcoreapp3.1`, `net5.0`, `net6.0`), today's text on the version that has it
  and with no TFM; `no-plaintext-password` names the constructor on `netstandard2.1`, `net472` and `net5.0` and
  `KeyDerivation` on `netstandard2.0` and `net471`; each older text equals the json message with only its advice
  replaced, and each `Compose` with every API equals the json message; `FrameworkApisTests` resolves every `...Api`
  const in qlcheck (by reflection) on its own platform, round-trips it through `IdOf`, and finds it in the index.
  Self-scan 0.
- **Step 4, ciphers, keys, TLS, XML, spans (D4, D5, D6):** `secure-cipher-mode`: below `AesGcm` (`T:...AesGcm`,
  .NET Core 3.0 and .NET Standard 2.1, no .NET Framework) `BeforeAesGcmModeMessage` and `BeforeAesGcmEcbDetail`, the
  latter for the `ECB` reference and the one-shot ECB calls; the PKCS#1 details are unchanged. `robust-cipher`:
  `BeforeAesGcmMessage` ("Use AES: `Aes.Create()`."). `strong-crypto-key`: `BeforeRsaCreateMessage` ("a 3072-bit RSA
  key") below `RSA.Create(int)`. `no-weak-tls`: `Compose(systemDefault, tls13)` names `SecurityProtocolType.SystemDefault`
  and `SslProtocols.Tls13` each only where every target has it. `no-xxe`: `BeforeThrowingResolverMessage` (`null`)
  below `XmlResolver.ThrowingResolver`. `no-unsafe`: `BeforeSpanUnsafeMessage` names the `System.Memory` package below
  `Span<T>` (D6). `prefer-linq`: the fresh-local detail names `new HashSet<T>(...)` below `ToHashSet` (C# 12's `[..]`
  form too). Tests: `AesGcm` older on `netstandard2.0` and `net48`, json on `netstandard2.1`, `netcoreapp3.0` and no
  TFM (both rows); `RSA.Create(3072)` older on `netstandard2.0` and `net471`, json on `netstandard2.1` and `net472`;
  TLS older forms on `netstandard2.0`, `net462` (neither API), `netstandard2.1`, `net47` (`SystemDefault` only), json
  on `net48` and `netcoreapp3.0`, and `Compose` with both equals the json; `ThrowingResolver` older on `net6.0`,
  `netstandard2.0`, `net48`, json on `net7.0`; `System.Memory` named on `netstandard2.0`, `net48`, `netcoreapp2.0`, not on
  `netstandard2.1` or `netcoreapp2.1`; `ToHashSet` absent on `netstandard2.0` and `net471`, present on `net472` and
  `netstandard2.1`; each older const equals the json message with only its advice replaced. **Changes from the
  design:** (1) `secure-cipher-mode`'s older sentence reads "Use CBC with a random IV and an HMAC, and
  `RSAEncryptionPadding.OaepSHA256`." (a comma keeps the two pieces of advice apart). (2) `CryptoPatterns.CipherMode`
  moved its ECB loop into `EcbChoices` to stay under the complexity limits. Self-scan 0.
- **Step 5, general messages (D7):** `checks.json`: `double-dictionary-lookup` ends at "(`if (map.TryGetValue(key,
  out var value))`).", `redundant-contains-guard` at "(`if (set.Add(item))`).". README's `double-dictionary-lookup` row
  says the Finding names `GetValueOrDefault` where every target has it (`redundant-contains-guard` has no row).
  `DoubleDictionaryLookupPatternTests` and `RedundantContainsGuardPatternTests`: each json message pinned; the details
  on `net48` and `net8.0` unchanged (`TryGetValue` and `GetValueOrDefault`; a `Remove` on both, `TryAdd` on `net8.0`).
  Self-scan 0.
- **Step 6, CS8618 without `required` (D8):** `NullablePattern.BelowRequired(texts)` cuts each CS8618 text before
  `RequiredMarker` (" Consider adding the 'required' modifier", via `WithoutRequired`); `BeforeRequiredMessage` is the
  json message without "mark them `required`,"; a text without the marker stays whole and the message gains plan 36's
  sentence (`RequiredWarning`). Applied where `CSharpFeatures.RequiredMembers` is denied, as before. `NullablePatternTests`
  (temp projects): on `net6.0` the Finding is "... initialize them or make them nullable. (CS8618: Non-nullable field
  'a' must contain a non-null value when exiting constructor.)" and names `required` nowhere; on `net8.0` the json
  message and the full compiler text; the four Roslyn 5.9 forms are read from `CSharpResources`
  (`WRN_UninitializedNonNullableField`, `WRN_UninitializedNonNullableBackingField` and their `_Title`s), pinned, and fed
  through the cut; a reworded text keeps plan 36's sentence. **Change from the design:** the cut also drops the
  backing-field forms' "or safely handling the case where 'field' is null in the 'get' accessor", which is part of
  the same closing sentence. Self-scan 0.
- **Step 7, 24a's and 36's constants onto the index (D10):** each gate names what it suggests.
  `UnixEpochPattern`: `F:System.DateTime.UnixEpoch` or `F:System.DateTimeOffset.UnixEpoch`, per creation.
  `TimeZoneConverterPattern`: `TimeZoneInfo.TryConvertIanaIdToWindowsId` (.NET 6). `StringCreatePattern`:
  `string.Create(IFormatProvider, ref DefaultInterpolatedStringHandler)` (.NET 6). `RequiredValueInputPattern`:
  `T:System.Text.Json.Serialization.JsonRequiredAttribute`. `CharOverloadPattern`: the name sets are gone; a
  `string` method is reported where an instance overload taking one `char` (or `params char[]`), the rest optional,
  passes `TargetFrameworks.Allow(ctx, overload)`. `PreferRangePattern`: the overload the speculative binding picks
  and the `AsSpan` overload it binds, both by symbol. `CSharpFeature(Version, SupportApi)` takes the support type's
  `T:` id (the source check strips `T:` for `GetTypeByMetadataName`). `TargetFrameworks` loses `NetCore20` to `Net10`
  and gains `Allow(targetFrameworks, documentationId)`. Tests: `net48` cases added to `CharOverloadPatternTests`
  (per-overload theory over `netcoreapp2.0`, `netcoreapp2.1`, `netstandard2.1`, `net48`), `PreferRangePatternTests`,
  `StringCreatePatternTests`, `TimeZoneConverterPatternTests`, `RequiredValueInputPatternTests`,
  `ReadonlyCollectionPropertyPatternTests` and `CSharpFeaturesTests`; `UnixEpochPatternTests` and
  `MutableHashCodePatternTests` had one. `TargetFrameworksTests.Allow_asks_every_target` keeps its cases with local
  `ApiAvailability` values in place of the removed constants. **Changes from the design (where a constant was
  wrong):** `prefer-range` now reports on `netcoreapp2.1` and `netstandard2.1`, where `int.Parse(ReadOnlySpan<char>,
  NumberStyles, IFormatProvider)`, `StringBuilder.Append(ReadOnlySpan<char>)` and `AsSpan(string, int)` exist (the
  constant said .NET Core 3.0); `Apply_skips_a_project_with_a_target_before_net_core_3` (`netcoreapp2.1` empty) became
  `Apply_reports_only_where_every_target_has_the_span_overload`. `prefer-char-overload` now reports `StartsWith` and
  `EndsWith` on `netcoreapp2.0` (the constant said 2.1 for all three; `Contains(char)` is 2.1). Self-scan 0.
- **Step 8, self-scan and docs:** `./run .` gives `"findings": []` (`net10.0`, C# 14, `tools/FrameworkApis.cs`
  included). README "Compilations mirror the build": the gate reads `framework-apis.tsv`, rebuilt with
  `dotnet run tools/FrameworkApis.cs`. ADR 0011: amended, the index is a fact table, not a binding change, and
  binding per target framework stays open. Plan 36's D8 and plan 39's step 5 point here. The plans index row names
  `TargetFrameworks`' named constants among the hand tables replaced. Self-scan 0. Plan done.

## Goal

Plans 24a and 36 gave API advice a gate: a row asks whether every target of the project has the API it suggests.
Two gaps remain.

1. **Rows that never ask.** Plan 36's second inventory left eleven rows whose advice names an API older targets
   lack, beside the two its step 6 gated (`GetValueOrDefault`, `TryAdd`) and two whose message states the version.
   Plan 35 has since reworded a twelfth, `unpredictable-random`. On a `netstandard2.0` library:

   ```csharp
   using var md5 = MD5.Create();        // no-weak-hash: "for example `SHA256.HashData`" (.NET 5)
   var salt = new byte[16];             // password-salt: "`RandomNumberGenerator.GetBytes(16)`" (.NET 6)
   ```

2. **Symbol tests that always pass.** qlcheck binds every project against the running .NET 10 runtime, so "does
   this method exist?" is always yes. Plan 36 step 6 and plan 39 each patched that with a hand table; plan 39's
   misses four twins (Current state), and the next row that needs the question will write a third table.

This plan replaces the hand tables with one generated, checked-in index of when each platform member appeared
(D1), gates the twelve rows with it, and settles two leftovers: `double-dictionary-lookup`'s json message (D7)
and CS8618's compiler text (D8).

Acceptance:
- Every row in the inventory below gives advice that compiles on every target of the project. Red-first tests for
  each, on targets on both sides of the API.
- `prefer-async-overload` and `LookupGuards.CanCall` ask the index; `NewerTwins` and `NetCore20Types` are gone. The
  four missed twins are not suggested on `netstandard2.0`.
- A file outside any csproj, or a project with no target framework read, gets today's advice (24a D4, 36 D4).
- Self-scan stays 0: qlcheck targets `net10.0`. Catalog count unchanged.

## Current state

Paths without a folder are under `src/Qlcheck/Languages/CSharp/Catalog/`. Availability marked "pack" was read from
the reference assemblies in this machine's NuGet cache and SDK (2026-12-09): `NETStandard.Library` 2.0.3,
`NETStandard.Library.Ref` 2.1.0, `Microsoft.NETCore.App.Ref` 3.0.0, 8.0.22 and 10.0.15. "Docs" marks a version not
checkable offline.

### What the compilations bind against

- The platform is the **running runtime's implementation assemblies**, taken from `TRUSTED_PLATFORM_ASSEMBLIES`
  (`Languages/CSharp/CSharpCompilations.cs:121-136`), not a reference pack. Project and package references
  follow, deduped by file name with the platform first (same file, `:44`, `:103-119`), so a package such as
  `System.Memory` never replaces the platform copy. ASP.NET Core comes from the ref pack of the running major
  (`Languages/CSharp/SharedFrameworks.cs:47-51`). Not "net10 reference assemblies", then, but the same effect: every
  project binds against .NET 10.
- ADR 0011 already makes results depend on restore state ("A repository should be restored or built for full
  results", `docs/adr/0011-compilations-mirror-the-project-build.md:32`).

### The gate today

- `Queries/TargetFrameworks.cs:37-40`: `Allow(ctx, api)` is true when every TFM parses and `api.Has` it; an empty
  list is true. Nine hand constants (`:9-35`), from `NetCore20` to `Net10`.
- `Queries/ApiAvailability.cs:4-13`: a first .NET (Core) and .NET Standard version; **.NET Framework never** (`:12`).
  `TargetFramework.Parse` does read `net48` as `FrameworkFamily.NetFramework` (`Languages/CSharp/TargetFramework.cs:58`), so `Tls13`
  (.NET Framework 4.8, docs) or `ToHashSet` (4.7.2, docs) cannot be expressed.
- Callers: five 24a/24b rows (`UnixEpochPattern.cs:43`, `TimeZoneConverterPattern.cs:26`, `CharOverloadPattern.cs:26`
  with its own name sets `:15-17`, `PreferRangePattern.cs:26`, `StringCreatePattern.cs:30`); `CSharpFeatures`
  support types (`Queries/CSharpFeatures.cs:29-33`, `:42-46`); `RequiredValueInputPattern.cs:52`.
- **Symbol tests patched by hand:**
  - `LookupGuards.CanCall` (`Queries/LookupGuards.cs:110-121`) looks the method up, then denies it on old targets
    only when its type is in `NetCore20Types` (`:78-82`: `Dictionary<,>`, `CollectionExtensions`).
  - `prefer-async-overload`'s `NewerTwins` (`PreferAsyncOverloadPattern.cs:49-79`): 26 keys by type, by type and
    name, or by type, name and `(token)`; `IsAvailable` (`:169-184`) walks the override chain and special-cases a
    platform `DisposeAsync` (`:183`). Plan 39: "a twin not listed counts everywhere" (`39-deferred-dataflow-checks.md:70-71`).

**Contradicted by the code:**
- **`NewerTwins` misses twins.** Plan 39 records the limit only as "a twin not listed counts everywhere"; here it
  bites. Each sync method
  below is in netstandard2.0, its twin is absent from the netstandard2.0, 2.1 and netcoreapp3.0 packs and present in
  net8, and neither type is in the table, so on `netstandard2.0` the row suggests code that does not compile:
  - `TcpClient.Connect(IPEndPoint)` → `ConnectAsync(IPEndPoint)` (.NET 5);
  - `TcpClient.Connect(string, int)` with a token in scope → `ConnectAsync(string, int, CancellationToken)` (.NET 5);
  - `TcpListener.AcceptTcpClient()` with a token → `AcceptTcpClientAsync(CancellationToken)` (.NET 5);
  - `DbConnection.GetSchema()` → `GetSchemaAsync(CancellationToken = default)` (.NET 7, docs).
- **`NewerTwins`' comment says "newer than .NET Framework 4.5"** (`PreferAsyncOverloadPattern.cs:16-18`), but
  `ApiAvailability` gives .NET Framework nothing, so every listed twin is denied on every `net4x`, whether or not
  that framework has it.
- **README already claims the gate is complete:** "Advice fits every target: a row that suggests an API ... first
  checks the project's target frameworks" (`README.md:361-363`). The rows below do not.
- **Plan 36's inventory, rechecked:** `strong-crypto-key`'s `RSA.Create(int)` "(to confirm)" is confirmed absent from
  netstandard2.0 (present in 2.1). `no-weak-tls` also names `SecurityProtocolType.SystemDefault`, absent from
  netstandard2.0 (pack). `secure-cipher-mode`'s ECB detail names `AesGcm` too (`CryptoPatterns.cs:36`).
  `unpredictable-random`, reworded by plan 35 after that inventory, names four members of which none is in
  netstandard2.0.

### Inventory: rows whose advice names a framework API, rechecked

`checks.json` was swept again for API names (443 rows; new since plan 36: `field-used-as-local`,
`prefer-async-overload`, `unique-aead-nonce`; reworded: `unpredictable-random`, `jwt-strong-signature`,
`restrict-cors`, `redundant-type-test`). Reporting is `ctx.Report(id, node[, detail])`, which prefixes the json
message (`WalkContext.cs:97-101`), unless noted.

| Id | API named | Advice at | Every target needs | Today |
|---|---|---|---|---|
| `no-weak-hash` | `SHA256.HashData` | `checks.json:1104`; `Queries/CryptoFactories.cs:22`, `:30` | .NET 5 (pack: not in netcoreapp3.0, in net8) | ungated |
| `password-salt` | `RandomNumberGenerator.GetBytes(16)` | `checks.json:1228`; `PasswordSaltPattern.cs:37` | .NET 6 (pack: not in netcoreapp3.0) | ungated |
| `unpredictable-iv` | `GetBytes(16)`, beside `aes.GenerateIV()` | `checks.json:1652`; `CryptoPatterns.cs:302` | .NET 6; `GenerateIV` netstandard2.0 (pack) | ungated |
| `no-plaintext-password` | `Rfc2898DeriveBytes.Pbkdf2`, beside `PasswordHasher<TUser>` (package) | `checks.json:952`; `PlaintextPasswordPattern.cs:39`, `:48` | .NET 6 (pack) | ungated |
| `unpredictable-random` | `GetInt32`, `GetBytes`, `GetHexString`, `GetString` | `checks.json:1656`; `PredictableRandomPattern.cs:56` | 2.1/3.0; .NET 6; .NET 8; .NET 8 (pack) | ungated |
| `secure-cipher-mode` | `AesGcm` | `checks.json:1472`; `EcbDetail` `CryptoPatterns.cs:36`, `:153` | .NET Standard 2.1, .NET Core 3.0 (pack); no .NET Framework (docs) | ungated |
| `robust-cipher` | `AesGcm`, after `Aes.Create()` | `checks.json:1452`; `Queries/CryptoFactories.cs:22`, `:30` | as above | ungated |
| `strong-crypto-key` | `RSA.Create(3072)` | `checks.json:1552`; `CryptoPatterns.cs:220`, `:252`, `:260` | .NET Standard 2.1 (pack); .NET Framework 4.7.2 (docs) | ungated |
| `no-weak-tls` | `SslProtocols.Tls13`; `SecurityProtocolType.SystemDefault` | `checks.json:1116`; `WeakTlsPattern.cs:34` | Tls13: .NET Core 3.0, not .NET Standard (pack), .NET Framework 4.8 (docs); SystemDefault: .NET Standard 2.1 (pack), .NET Framework 4.7 (docs) | ungated |
| `no-xxe` | `XmlResolver.ThrowingResolver` | `checks.json:1128`; `XxePattern.cs:47` | .NET 7 (pack: not in netcoreapp3.0) | ungated |
| `no-unsafe` | `Span<T>`, `Memory<T>`, `MemoryMarshal` | `checks.json:1084`; `StylePatterns.cs:199-200` | .NET Standard 2.1, .NET Core 2.1 (pack), or the `System.Memory` package | ungated |
| `prefer-linq` | `ToHashSet()` | detail `PreferLinqPattern.cs:48-50` | .NET Standard 2.1 (pack), .NET Framework 4.7.2 (docs) | ungated |

Not gated, by premise or wording (D4):

| Id | API | Why |
|---|---|---|
| `datetime-kind` | `DateOnly`, `TimeOnly` | the message says "both need .NET 6+" (`checks.json:212`) |
| `testable-clock` | `TimeProvider` | the message names .NET 8 and the package (`checks.json:1596`); opt-in |
| `unique-aead-nonce` | `RandomNumberGenerator.Fill` | reported only on a nonce of `AesGcm`, `AesCcm` or `ChaCha20Poly1305`; every target that compiles the call has `Fill` (both .NET Standard 2.1, pack) |
| `blazor-query-param-type` | `DateOnly`, `TimeOnly` | reported on `[SupplyParameterFromQuery]` (`BlazorQueryParamPattern.cs:15`), itself .NET 6 |
| `jwt-strong-signature`, `restrict-cors` | `SecurityAlgorithms`, `WithOrigins` | package APIs; the project has them if the Finding binds |
| `secure-cipher-mode` | `RSAEncryptionPadding.OaepSHA256` | in netstandard2.0 (pack) |
| `strong-crypto-key` | `ECDsa.Create(ECCurve)` | in netstandard2.0 (pack) |

### The two leftovers

- **`double-dictionary-lookup`'s json message** ends "or `GetValueOrDefault(key, fallback)`" (`checks.json:260`) on
  every target. The detail is right: it names `GetValueOrDefault` only where `CanCall` allows
  (`DoubleDictionaryLookupPattern.cs:128-141`). `redundant-contains-guard`'s message ends "or `TryAdd` for a
  dictionary" (`checks.json:1356`); its details name the exact call (`RedundantContainsGuardPattern.cs:43`, `:47`),
  and on old targets a `Dictionary` add is not reported at all (`:90-93`), but a `Remove` is, under that sentence.
- **CS8618's compiler text.** `NullablePattern` appends the compiler text (`NullablePattern.cs:45`, `:49-53`). Roslyn
  5.9's neutral resources hold four forms of the closing sentence, all starting "Consider adding the 'required'
  modifier" ("or declaring the {0} as nullable.", "or declaring as nullable.", and two naming `field`). Where
  `required` does not compile, plan 36 prefixes "The compiler text suggests `required`, which this project cannot
  use" (`NullablePattern.cs:19-20`, `:35-37`), so the Finding still names `required` twice.

### Offline reference packs

| Framework | On this machine |
|---|---|
| .NET Standard 2.0, 2.1 | `~/.nuget/packages/netstandard.library/2.0.3`, `netstandard.library.ref/2.1.0` |
| .NET Core 3.0, .NET 8, 9 | `~/.nuget/packages/microsoft.netcore.app.ref/3.0.0`, `8.0.22`, `8.0.34`, `9.0.x` |
| .NET 10, 11 | the SDK's `packs/Microsoft.NETCore.App.Ref/10.0.x`, `11.0.0` |
| .NET Core 2.x, 3.1, .NET 5, 6, 7; every .NET Framework | absent |

A restore downloads the pack each project needs into the NuGet cache (`Microsoft.NETCore.App.Ref` for older .NET,
`Microsoft.NETFramework.ReferenceAssemblies.net4x` for .NET Framework), so a restored repository usually has its own.
Measured (a throwaway counter over the packs above): net10 has about 61,000 public types and members,
netstandard2.0 about 29,500; 31,500 are in net10 and not in netstandard2.0 (3.1 MB as text). Collapsing the members
of types that are new as a whole leaves about 5,700 entries, about 0.5 MB with version columns.

## Design

### 1. `framework-apis.tsv`, generated and checked in (D1, D2, D3)

Next to `checks.json`, an embedded resource: one line per platform member that is in the newest pack and not in
netstandard2.0, sorted ordinally:

```
# built from: netstandard2.0 (NETStandard.Library 2.0.3), ..., net10.0 (Microsoft.NETCore.App.Ref 10.0.x)
M:System.IO.File.ReadAllTextAsync(System.String,System.Threading.CancellationToken)	2.0	2.1	-
F:System.Security.Authentication.SslProtocols.Tls13	3.0	-	4.8
T:System.Span`1	2.1	2.1	-
```

- Key: Roslyn's `DocumentationCommentId.CreateDeclarationId` of the original definition. Columns: the first .NET
  (Core), .NET Standard and .NET Framework version whose pack has it, `-` for none.
- A member gets a line only when its versions differ from its type's; a nested type only when they differ from its
  outer type's. A lookup climbs member → type → outer type.
- **Absent means baseline:** in netstandard2.0, so in .NET Core 2.0, .NET Framework 4.6.1 and later; or not a
  platform member at all (source, package). Either way it needs no gate.
- Packs read: .NET Standard 2.0 and 2.1; .NET Core 2.0, 2.1, 3.0, 3.1, .NET 5 to 10; .NET Framework 4.6.2, 4.7,
  4.7.1, 4.7.2, 4.8, 4.8.1. A missing intermediate pack only makes a first version later, which fails safe.

### 2. The generator (D9)

`tools/FrameworkApis.cs`, a file-based app (`dotnet run tools/FrameworkApis.cs`), run by hand when the SDK major
changes. It restores a scratch project of `<PackageDownload>` items for the packs above (network needed once), loads
each pack's assemblies as metadata references into a Roslyn compilation, walks the public and protected API, and
writes the TSV with the header listing every pack and version. qlcheck itself never touches the network or the packs.

### 3. The query: `Queries/FrameworkApis.cs`

```csharp
internal static class FrameworkApis
{
    // Null for a baseline member, a source or package member, or an id not in the index.
    public static ApiAvailability? Of(ISymbol symbol);   // ReducedFrom ?? OriginalDefinition
    public static ApiAvailability? Of(string documentationId);
}
```

- `ApiAvailability` gains `Version? NetFramework` (D3); `Has` reads it for `FrameworkFamily.NetFramework`.
- `TargetFrameworks.Allow(ctx, ISymbol)` and `Allow(ctx, string documentationId)`: true when `FrameworkApis.Of` is
  null, else `Allow(ctx, availability)` as today (every target; empty list true; unknown moniker false).
- A row names the API it suggests by documentation id, as a const beside the older message (plan 36 D5). A test
  resolves every such const against qlcheck's own platform compilation, so a typo cannot read as "baseline".

### 4. The symbol tests

- `LookupGuards.CanCall`: a found method counts when `TargetFrameworks.Allow(ctx, method)`; `NetCore20Types` goes.
  `ConcurrentDictionary.TryAdd` and source types are absent from the index, so plan 36 step 6's behaviour holds.
- `prefer-async-overload`: `IsAvailable` asks `TargetFrameworks.Allow(ctx, current)` for the twin and each method it
  overrides; `NewerTwins`, `TokenSuffix` and the `DisposeAsync` special case go (each overload, and
  `Stream.DisposeAsync`, has its own line). The four missed twins are then denied on `netstandard2.0`; with a token in
  scope, `TcpClient.Connect(host, port)` falls back to `ConnectAsync(host, port)`, which netstandard2.0 has.

### 5. What each message row says below its API (D4, D5)

The json keeps the newest wording. Below the API the pattern reports an older-message const (or composes one from
parts, as `RequiredValueInputPattern.cs:16-24` does), through `ReportCustom`. Older forms name only baseline APIs,
or none.

| Id | Below | Reports |
|---|---|---|
| `no-weak-hash` | `SHA256.HashData` | "for example `SHA256.Create()` and `ComputeHash`" |
| `password-salt` | `GetBytes(int)` | "Generate a new random salt for each password: fill a new 16-byte array with `RandomNumberGenerator.Create()` and `GetBytes`, and store it with the hash." |
| `unpredictable-iv` | `GetBytes(int)` | "(`aes.GenerateIV()`)" only |
| `no-plaintext-password` | `Pbkdf2` | "... or with `new Rfc2898DeriveBytes(password, salt, 600000, HashAlgorithmName.SHA256)`"; where that constructor is missing too (netstandard2.0, pack), "`KeyDerivation.Pbkdf2` from the `Microsoft.AspNetCore.Cryptography.KeyDerivation` package" (already a sink, `PasswordSaltPattern.cs:22`) |
| `unpredictable-random` | each member | the members every target has; none: "`RandomNumberGenerator.Create()` and `GetBytes`" |
| `secure-cipher-mode` | `AesGcm` | message and `EcbDetail` say "CBC with a random IV and an HMAC"; `OaepSHA256` stays |
| `robust-cipher` | `AesGcm` | "Use AES: `Aes.Create()`." |
| `strong-crypto-key` | `RSA.Create(int)` | "Use a 3072-bit RSA key or `ECDsa.Create(ECCurve.NamedCurves.nistP256)`." |
| `no-weak-tls` | each API | `SystemDefault` and `Tls13` named only where every target has them; `SslProtocols.None` and `Tls12` are baseline |
| `no-xxe` | `ThrowingResolver` | "leave `XmlResolver` unset or set it to `null`" |
| `no-unsafe` | `Span<T>` | "Use `Span<T>`, `Memory<T>` or `MemoryMarshal` (the `System.Memory` package on this target) instead of pointers." (D6) |
| `prefer-linq` | `ToHashSet` | detail "`ToList()` or `new HashSet<T>(...)`" |

`CryptoFactories.Report` (`Queries/CryptoFactories.cs:12-30`), shared by `no-weak-hash` and `robust-cipher`, gains a
message argument.

### 6. The json messages and CS8618 (D7, D8)

- `double-dictionary-lookup` drops ", or `GetValueOrDefault(key, fallback)`"; `redundant-contains-guard` drops ", or
  `TryAdd` for a dictionary". The details already name the exact call.
- `NullablePattern.CompilerText`, where `RequiredMembers` is denied, cuts each CS8618 text at " Consider adding the
  'required' modifier" (always its last sentence) and the older message becomes the json message without "mark them
  `required`,". If a text lacks the marker (a Roslyn update reworded it), the text stays and plan 36's warning
  sentence is added, as today.

## Decisions

Agreed 2026-12-09 (run-plans): every open decision below with its recommendation.

Resolved: reword rather than skip where the defect stands without the API (plan 36 D1); the gate asks every target,
`#if` regions not judged apart (24a D4); loose files and no TFM read get today's advice (24a D4, 36 D4); older
wording as consts in the pattern, json newest (36 D5).

- **D1. The general fix for symbol tests that always pass** (changes what a Check reports). **Recommended:** the
  generated, checked-in index of §1. Every machine, CI run and offline scan gets the same answer; it answers "every
  target" for `netstandard2.0;net8.0` without a second compilation; it covers .NET Framework, whose packs are rarely
  on a Linux machine; lookups are a dictionary hit; the cost is about 0.5 MB of text and a hand-run generator. It is
  a fact table about frameworks, like `TargetFramework.DefaultLanguageVersion`, not a change to what compilations
  bind against, so ADR 0011 stands. **Alternative A:** compile each project against its own target's reference pack
  where restored (`~/.nuget/packages`, the SDK's `packs/`), falling back to the runtime. Best binding fidelity (ADR
  0011's direction) and no table, but: a multi-target project is parsed with the newest target's symbols (plan 33),
  so the oldest pack makes `#if NET8_0_OR_GREATER` code into errors and those trees are skipped; answering "every
  target" needs one compilation or lookup per target; results then differ by what each machine has restored; and
  every semantic Check's binding changes at once. Worth an ADR of its own later, for binding, not for advice.
  **Alternative B:** keep hand tables, add the four missed twins and a .NET Framework column. Cheapest today, and the
  next row writes a fourth table.
- **D2. What the index holds.** **Recommended:** the net10 members absent from netstandard2.0, collapsed into new
  types, "absent means baseline" (§1); a test fails when the running runtime's major exceeds the newest pack in the
  header, so a runtime upgrade forces a rebuild. **Alternative:** every net10 member (about 61,000 lines), where
  absent means "not a platform member". It needs no staleness rule, at six times the size.
- **D3. .NET Framework in `ApiAvailability`** (changes what a Check reports). **Recommended:** yes, a third version
  read from the index. `Tls13` on `net48`, `ToHashSet` on `net472` and any twin .NET Framework has are allowed again.
  **Alternative:** keep "never": safe, but rewords advice that compiles on `net48`.
- **D4. Which message rows are gated, and how** (changes what a Check reports). **Recommended:** the twelve rows of
  the inventory, reworded per §5: drop the missing API and keep the requirement, or name an older API only when it
  is baseline. Not gated: rows whose message states the version (`datetime-kind`, `testable-clock`), whose Finding
  proves the API (`unique-aead-nonce`, `blazor-query-param-type`), or which name package APIs. **Alternative:**
  gate only rows whose message offers no working alternative (`no-weak-hash`, `password-salt`,
  `unpredictable-random`, `strong-crypto-key`, `no-xxe`, `no-unsafe`); fewer consts, but an agent often takes the
  first API named, which in `secure-cipher-mode` is `AesGcm`.
- **D5. Composite messages** (`no-weak-tls`, `unpredictable-random`, `no-plaintext-password`). **Recommended:** compose
  from consts per API, as `required-value-input` does (plan 36 step 5), with the json message where every API is
  allowed; a test asserts that composition equals the json text. **Alternative:** one older const per row, for the
  oldest case only; simpler, but a `netstandard2.1` project loses `SystemDefault` and `GetInt32`, which it has.
- **D6. `no-unsafe` below `Span<T>`** (changes what a Check reports). **Recommended:** name the `System.Memory`
  package: adding a package compiles, and it is how `netstandard2.0` code gets spans. **Alternative:** skip the
  Finding below .NET Standard 2.1 and .NET Core 2.1; that hides unsafe code from those projects.
- **D7. `double-dictionary-lookup`'s general message** (changes what a Check reports: message text on every target).
  **Recommended:** drop the `GetValueOrDefault` clause from the json, and `redundant-contains-guard`'s `TryAdd`
  clause too; each detail names the exact call where it compiles. This is plan 36 D5's `redundant-type-test`
  exception again. **Alternative:** older-message consts below .NET Core 2.0 (two more gates for text the detail
  already corrects); or leave it, as plan 36 did.
- **D8. CS8618's compiler text** (changes what a Check reports). **Recommended:** cut the "Consider adding the
  'required' modifier ..." sentence where `required` does not compile (§6), with a test pinning Roslyn 5.9's four
  forms so an upgrade that rewords them fails red; if the marker is missing at run time, keep plan 36's sentence.
  **Alternative:** leave plan 36's sentence alone (its Risks accepted it); or rebuild the text from the member's
  symbol, which is more code for the same result.
- **D9. Where the generator lives.** **Recommended:** a file-based app under `tools/`, run by hand, outside the
  solution; the build never needs the network. Self-scan reads it like any C# file. **Alternative:** a test in
  `Qlcheck.Tests` behind an environment variable; it reuses the test project's references, but a skipped test that
  writes into `src/` is surprising.
- **D10. Move 24a's and 36's hand constants onto the index** (changes what a Check reports only where a constant was
  wrong). **Recommended:** yes, in its own step: `UnixEpochPattern`, `TimeZoneConverterPattern`, `CharOverloadPattern`
  (per overload, replacing its name sets), `PreferRangePattern`, `StringCreatePattern`, `RequiredValueInputPattern`'s
  `[JsonRequired]`, and `CSharpFeatures`' support types (`T:...IsExternalInit`, `T:...RequiredMemberAttribute`). The
  named constants in `TargetFrameworks` go; one mechanism remains. Every existing test stays green or the step records
  why. **Alternative:** leave them; they are right for .NET Core and .NET Standard, and .NET Framework lacks every one.

## Implementation steps (one commit each, test-first)

1. **The index and the query (D1, D2, D3, D9).**
   - Red (`FrameworkApisTests`, new, beside `TargetFrameworksTests`): `File.ReadAllTextAsync(string,
     CancellationToken)` is .NET Core 2.0, .NET Standard 2.1, no .NET Framework; `SslProtocols.Tls13` is .NET Core
     3.0, no .NET Standard, .NET Framework 4.8; `Span<T>` .NET Core 2.1 and .NET Standard 2.1; a member of a new type
     reads its type's line; `Dictionary<,>.TryAdd` .NET Core 2.0; `ConcurrentDictionary<,>.TryAdd` and a source
     method are null; the header's newest .NET is at least `Environment.Version.Major`.
   - Red (`TargetFrameworksTests`): `Allow` by symbol on `net48` allows `Tls13` and denies `ReadAllTextAsync`;
     `netstandard2.0;net8.0` denies `ReadAllTextAsync`; a baseline member is allowed on every TFM; no TFM allows all.
   - Green: `tools/FrameworkApis.cs`, run once; `framework-apis.tsv` embedded; `Queries/FrameworkApis.cs`;
     `ApiAvailability.NetFramework`; the two `Allow` overloads. No row uses them yet. Self-scan 0.
2. **Symbol tests on the index: `prefer-async-overload` and `LookupGuards.CanCall`.**
   - Red (`PreferAsyncOverloadPatternTests`): on `netstandard2.0`, `tcp.Connect(endPoint)` not reported;
     `tcp.Connect(host, port)` with a `ct` in scope reported with `await tcp.ConnectAsync(host, port)`;
     `listener.AcceptTcpClient()` with `ct` gets no token; `connection.GetSchema()` not reported on `net6.0` and
     reported on `net7.0`. Every existing case, `CancelAsync` on `net6.0` included, stays green.
   - Red (`LookupGuardsTests`, `RedundantContainsGuardPatternTests`): `ConcurrentDictionary.TryAdd` still offered on
     `net48`; `Dictionary.TryAdd` still denied there.
   - Green: `IsAvailable` asks the index; `NewerTwins`, `TokenSuffix`, the `DisposeAsync` case and `NetCore20Types`
     removed. Self-scan 0.
3. **Hashes and random bytes: `no-weak-hash`, `password-salt`, `unpredictable-iv`, `no-plaintext-password`,
   `unpredictable-random` (D4, D5).**
   - Red (`WeakHashPatternTests`, `PasswordSaltPatternTests`, `FixedIvPatternTests`, `PlaintextPasswordPatternTests`,
     `PredictableRandomPatternTests`): each row's older text on `netstandard2.0` and on the version just below its
     API (`netcoreapp3.1` for .NET 5, `net5.0` for .NET 6, `net6.0` for .NET 8), today's text on the version that has
     it and with no TFM; `no-plaintext-password` names the constructor on `netstandard2.1` and `KeyDerivation` on
     `netstandard2.0`; each older const is the json message with only its advice changed
     (`MatchFixtures.CatalogMessage`).
   - Green: the consts, the gates, `CryptoFactories.Report`'s message argument. Self-scan 0.
4. **Ciphers, keys, TLS, XML, spans: `secure-cipher-mode`, `robust-cipher`, `strong-crypto-key`, `no-weak-tls`,
   `no-xxe`, `no-unsafe`, `prefer-linq` (D4, D5, D6).**
   - Red (`CipherModePatternTests`, `WeakCipherPatternTests`, `CryptoKeySizePatternTests`, `WeakTlsPatternTests`,
     `XxePatternTests`, `StylePatternsTests`, `PreferLinqPatternTests`): `AesGcm` absent on `netstandard2.0` and
     `net48`, present on `netstandard2.1`; `RSA.Create(3072)` absent on `netstandard2.0`, present on `netstandard2.1`
     and `net472`; `Tls13` on `net48` yes, `netstandard2.1` no; `SystemDefault` on `netstandard2.0` no; `ThrowingResolver`
     on `net6.0` no, `net7.0` yes; `System.Memory` named on `netstandard2.0`; `ToHashSet` on `netstandard2.0` no,
     `net472` yes.
   - Green: consts, gates, `EcbDetail`'s older form. Self-scan 0.
5. **General messages: `double-dictionary-lookup`, `redundant-contains-guard` (D7).**
   - Red (`DoubleDictionaryLookupPatternTests`, `RedundantContainsGuardPatternTests`): the json message has no
     `GetValueOrDefault` / `TryAdd` clause; the details are unchanged on `net48` and `net8.0`.
   - Green: two `checks.json` edits; the README table rows if they quote the messages. Self-scan 0.
6. **CS8618 without `required` (D8).**
   - Red (`NullablePatternTests`, temp projects as today): on `net6.0` the Finding names `required` nowhere and the
     compiler text ends at "when exiting constructor."; on `net8.0` it is unchanged. A test feeds the four Roslyn 5.9
     closing sentences through the cut, and a text without the marker keeps plan 36's sentence.
   - Green: the cut in `NullablePattern`; `BeforeRequiredMessage` becomes the json message without `required`.
     Self-scan 0.
7. **24a's and 36's constants onto the index (D10).**
   - Red: none new; `UnixEpochPatternTests`, `TimeZoneConverterPatternTests`, `CharOverloadPatternTests`,
     `PreferRangePatternTests`, `StringCreatePatternTests`, `RequiredValueInputPatternTests`, `CSharpFeaturesTests`,
     `MutableHashCodePatternTests` and `ReadonlyCollectionPropertyPatternTests` must stay green; add a `net48` case to
     each where .NET Framework's answer is now read rather than assumed.
   - Green: each call names the documentation id (or the bound symbol) of what it suggests; `CSharpFeature` takes the
     support type's id in place of an `ApiAvailability`; `TargetFrameworks`' named constants removed. Any test that
     changes is recorded in Progress. Self-scan 0.
8. **Self-scan and docs.**
   - `./run .`: expect 0 (`net10.0`, C# 14); `tools/FrameworkApis.cs` included.
   - README "Compilations mirror the build" (`README.md:358-363`): the gate reads a generated index of when each
     framework API appeared; how to rebuild it. ADR 0011: one line that the index is a fact table, not a binding
     change, and that per-target binding (D1 Alternative A) is open.
   - Plan 36 D8 and plan 39 step 5 point here. The plans index row is added by the orchestrator. Mark this plan done.

## Risks

- **Polyfill packages are invisible to the index.** `System.Memory`, `Microsoft.Bcl.AsyncInterfaces`,
  `Microsoft.Bcl.TimeProvider` or a `System.Text.Json` package on `netstandard2.0` bind to the platform copy
  (`Languages/CSharp/CSharpCompilations.cs:103-119`) and read as missing. The older advice still compiles and fewer twins are
  suggested: fails safe.
- **Below the baseline** (`netstandard1.x`, `net45`, `net46`): baseline members count as present there, which is
  wrong for some. Rare in maintained code; recorded.
- **Staleness.** A runtime upgrade without regenerating fails `FrameworkApisTests`; regenerating needs the network
  once and downloads about 16 packs.
- **.NET Framework facts marked "docs"** (`RSA.Create(int)` 4.7.2, `Tls13` 4.8, `SystemDefault` 4.7, `ToHashSet`
  4.7.2) are what step 1's generated index must show; if it disagrees, the index wins and step 4's tests follow it.
- **Wording overlap with plan 41.** If plan 41 rewords `unpredictable-random` or another crypto message, the older
  consts here are rewritten from its text; the step 3 and 4 tests that compare a const with the json catch a miss.
- **Size.** About 0.5 MB of text in `src/`, embedded; a regeneration diff is reviewable line by line.

## Effort

About 3.5 days: step 1 a day (generator, packs, tests), step 2 half a day, steps 3 and 4 half a day each, steps 5
and 6 two hours together, step 7 half a day, docs an hour.
