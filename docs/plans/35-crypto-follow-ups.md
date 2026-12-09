# Plan 35: crypto follow-ups

Status: Done 2026-12-09 (agreed 2026-12-09, drafted 2026-12-08) · Depends on: 32 (chain order; `CryptoPatterns.FixedIv` and `FixedBytes.IsFixedValue`,
done); 05 (`SecretNames` and `SecretSlots.NameOf`, done); 30 (`Queries/ObjectSetup.cs`, done)

## Progress

- **Step 1, look-through gaps (D3, D4):** `FixedBytes.Outermost` climbs a reference through `.AsSpan(...)`,
  `.AsMemory(...)`, `.Slice(...)` and a range element access (by syntax, repeatedly: `iv.AsSpan().Slice(4)`);
  `IsFixedValue` unwraps the same views on the sink before both its `Is` test and its symbol lookup, so
  `new byte[16].AsSpan()` is fixed too; `Is` accepts `stackalloc byte[n]` and `stackalloc` with constant elements.
  Self-scan 0.
- **Step 2, `unique-aead-nonce`, fixed nonces (D1, D2):** `CryptoPatterns.FixedNonce` (Symbol): the `nonce`
  argument of `Encrypt` (by parameter name, both overloads) on the three AEAD types by qualified name, judged by
  `FixedBytes.IsFixedValue` with the nonce arguments as each other's allowed uses; detail "This nonce is fixed".
  A counter written through `nonce.AsSpan(4)` or `nonce[4..]`, or an element assignment, makes it not fixed.
  Counts +1 (catalog 441). Self-scan 0.
- **Step 3, nonces generated once (D5):** `FixedBytes.IsSetOnce(ctx, value, sinks)`: one `readonly` field, static or
  not, with any initializer, not written or passed on in the file (sharing `IsWrittenOrPassedOn`); `FixedNonce` tries
  it after `IsFixedValue`, with the detail "a readonly field generated once and reused for every message". So an
  instance `readonly` field holding `new byte[12]`, which `IsFixedValue` leaves to static fields, gets this detail.
  IV sinks unchanged (`static readonly` random IV still skipped). Self-scan 0.
- **Step 4, `SecretNames.IsUnguessable` (D6):** a last word `size` rejects first (so `tokenSize` is out although
  `Classify` calls it a secret), then `Classify != None`, the eight last words, or a `key`/`id`/`code` last word
  after one of its listed words. `IsLookupKey` and the new method share a `PreviousWord` helper (the self-scan's
  `magic-literal` counted two `^2`). `Classify` unchanged. Self-scan 0.
- **Step 5, `unpredictable-random`, narrowed (D6-D8):** `PredictableRandomPattern.Apply`: any method on a type that
  `Symbols.Is` `System.Random`, skipped in test files; the climb, the one local hop and the enclosing-member rule as
  designed. The buffer of a void member is the argument for a parameter named `buffer`, `destination` or `values`,
  looked through views (`FixedBytes.Underlying`, now public). The detail says "stored as", "returned by" (an arrow
  body or `return`, where `NameOf` gives the member), "fills" (a buffer) or "inside". Every enclosing named member is
  tried, not only the nearest, so a local function inside `GenerateToken` counts. `SymbolPatterns.UnpredictableRandom`
  and its two tests removed; message reworded; fixtures bad `NewToken`, good a die roll. Self-scan 0.
- **Step 6, `jwt-strong-signature`, precise (D9-D11):** `JwtSignaturePattern.Apply` over explicit and target-typed
  creations and simple assignments (initializers included): the `algorithm` argument (by parameter name through
  `CryptoPatterns.Argument`, now public) of a `SigningCredentials` constructor, the elements of `ValidAlgorithms`, a
  constant `false` `RequireSignedTokens`, and a `JwtSecurityToken` creation whose `signingCredentials` argument is
  a default value or a constant `null`. The 24 strong names were checked against the 8.2.1 assembly in the local
  NuGet cache; `hs256` (wrong case) is reported, as the ordinal comparison says. `SymbolPatterns.JwtSigning`, its
  constants and its three tests removed; message reworded; fixtures with stubs in `Microsoft.IdentityModel.Tokens`
  (bad `SecurityAlgorithms.None`, good `HmacSha256`). `SuppressionsTests` unchanged. Self-scan 0.
- **Step 7, self-scan and docs:** `./run .` 0. README 445 checks (Symbol 198); the README bullet and suppression
  example, `CONTEXT.md`, `ideas.md` and ADR 0008 name `csrf-enabled` as the judgment-call example, and the ADR
  records the amendment (D12); `docs/fixes/no-fix-yet.md` §1, `jwt-strong-signature.md` Part B and the fixes index
  marked done by plan 35; `01-placeholders/crypto.md` notes for `no-insecure-random` and the AEAD follow-up; plans
  index row. Plan done.

## Goal

Finish three things earlier plans recorded and left open:

1. **AEAD nonces** (plan 32 D8): a fixed nonce given to `AesGcm`, `AesCcm` or `ChaCha20Poly1305` is reported, by a
   new `unique-aead-nonce` (D1). On the way, two gaps in the shared fixed-value look-through are closed (D3, D4).
2. **`unpredictable-random`** reports `System.Random` only where its value must not be guessed: a token, password,
   key, salt, nonce, session id or one-time code (D6-D8). Today it reports every `Random.Next` call.
3. **`jwt-strong-signature`** reports what is known to be weak (`none`, an algorithm outside the JWA SHA-2 set,
   an unsigned token, validation that accepts one) instead of asking the user about every JWT call (D9).

```csharp
gcm.Encrypt(new byte[12], data, cipher, tag);                     // unique-aead-nonce
string NewResetToken() => rng.Next().ToString("x");               // unpredictable-random
var dice = rng.Next(1, 7);                                        // no longer reported
new SigningCredentials(key, SecurityAlgorithms.None);             // jwt-strong-signature
new TokenValidationParameters { RequireSignedTokens = false };    // jwt-strong-signature
new JwtSecurityTokenHandler().WriteToken(token);                  // no longer reported
```

Acceptance:
- Red-first tests for each reported and skipped shape below; compiling bad and good fixtures (`Microsoft.IdentityModel`
  types stubbed in their real namespaces).
- Counts +1 (Symbol class, `unique-aead-nonce`). `password-salt` and `unpredictable-iv` lose the span-fill false
  positive and gain `stackalloc` (D3, D4); their other tests stay green.
- Self-scan recorded (expected 0: outside fixture strings qlcheck uses no `System.Random`, AEAD or JWT API; checked
  with `rg`).

## Current state

- **AEAD nonces are not sinks.** `CryptoPatterns.FixedIv` (`CryptoPatterns.cs:280`) judges three IV sinks:
  `SymmetricAlgorithm.IV` setters (`:292`), and `rgbIV`/`iv` arguments of `CreateEncryptor`, `EncryptCbc`,
  `EncryptCfb` and their `Try` forms (`:298`, `:314`, the list at `:94`). Each value goes to
  `FixedBytes.IsFixedValue(ctx, value, sinks)` (`Queries/FixedBytes.cs:36`): `FixedBytes.Is` (`:21`: a constant,
  UTF-8 literal, `new byte[n]`, constant array or collection, `Encoding.*.GetBytes`/`FromBase64String`/
  `FromHexString` of a constant), or one local or one `static readonly` field whose initializer is that, which
  nothing else in the file writes or passes on (`IsWrittenOrPassedOn`, `:58`); sink arguments are not "passed on".
  `FixedIvPatternTests.cs:31` pins `gcm.Encrypt(new byte[12], ...)` as not reported. The follow-up note is in
  `01-placeholders/crypto.md` under `unpredictable-iv`.
- **AEAD API facts** (reflection on the installed .NET 11 runtime, 2026-12-08): `AesGcm`,
  `AesCcm` and `ChaCha20Poly1305` each have `Encrypt(byte[] nonce, byte[] plaintext, byte[] ciphertext, byte[] tag,
  byte[]? associatedData)` and a `ReadOnlySpan<byte> nonce` overload, and the same two `Decrypt` shapes. No `AesSiv`
  or `AesGcmSiv` type exists. The parameter is `nonce` throughout.
- **Two look-through gaps**, found with `./run --check unpredictable-iv` on a scratch file (2026-12-08):
  - `var iv = new byte[16]; RandomNumberGenerator.Fill(iv.AsSpan()); aes.IV = iv;` **is reported** (twice, with a
    following `EncryptCbc(data, iv)`). `Outermost` (`FixedBytes.cs:73`) climbs only from `C.Field` to the member
    access; for `iv.AsSpan()` the reference's parent is a member access, which `IsWrittenOrPassedOn` treats as
    neither a write nor a pass (`_ => false`, `:69`). `password-salt` (`PasswordSaltPattern.cs:35`) shares the
    false positive. Span-based nonce code (`nonce.AsSpan(4)`, `nonce[..4]`) hits it every time.
  - `Span<byte> iv = stackalloc byte[16]; aes.EncryptCbc(data, iv);` **is not reported**: `FixedBytes.Is` has no
    `stackalloc` case. Span AEAD code commonly stackallocs its nonce.
- **`unpredictable-random` reports every `Random.Next`, and only `Next`.** Row `SymbolEngine.cs:192` →
  `SymbolPatterns.UnpredictableRandom` (`SymbolPatterns.cs:168`, not `:183` as plan 32 cites; the file has moved
  since) → `ReportCallsNamed` (`:98`) → `Symbols.IsCallNamed` (`Queries/Symbols.cs:145`): a call named `Next` whose
  method's containing type `DerivesFrom` (`:48`) a type with the **simple name** `Random`. So:
  - every `Next` call is reported whatever the value is for: the scratch file's dice roll `new Random().Next(6)` and
    `Random.Shared.Next()` gave two Findings. Jitter, sampling, shuffles and test data are all reported;
  - `NextBytes`, `NextInt64`, `NextDouble`, `NextSingle`, `GetItems`, `GetString`, `GetHexString` and `Shuffle` are
    not (reflection: all are instance members of `System.Random`; the installed .NET 11 runtime also has
    `NextInteger<T>`, `NextBinaryFloat<T>`, `GetString` and `GetHexString`), so `rng.NextBytes(salt)` is missed;
  - a user type named `Random` with a `Next` method matches.
  - The message (`checks.json:1644`), "Secure random number generators should not output predictable values.", is
    about seeding a secure generator predictably, which is not what the row reports, and names no fix.
  - Tests: `SymbolPatternsTests.cs:174` (reports `r.Next()`) and `:182` (ignores a user `Next`); fixture
    `fixtures.json:2037` (bad `new System.Random().Next()`, good a linked-list `Next()`).
  - The premise holds: the row is too broad. The theme file's dropped `no-insecure-random`
    (`01-placeholders/crypto.md`, review #133 "covered by the live `unpredictable-random`") had the narrower
    predicate this plan gives it.
- **Name classifiers already exist** (plan 05): `SecretNames.Classify` (`src/Qlcheck/Secrets/SecretNames.cs:60`)
  splits a name into words (`Words`, `:100`) and returns `Password`/`Secret`/`None`, with secret words (`:19`:
  `secret`, `token`, `apikey`, `accesskey`, `privatekey`, ...), `Key` prefixes (`:25`), and last words that say the
  name is *about* a secret (`:31`: `length`, `count`, `hash`, `salt`, `id`, `reset`, ...). `SecretSlots.NameOf`
  (`Queries/SecretSlots.cs:32`) gives the name a value is stored under from ten places (declarator, arrow body,
  `return`, assignment, named or resolved argument, anonymous member, ...). Neither counts `salt`, `nonce`, `otp`,
  `sessionId` or `encryptionKey` as a secret.
- **`jwt-strong-signature` asks about every JWT call.** Row `SymbolEngine.cs:66` → `SymbolPatterns.JwtSigning`
  (`SymbolPatterns.cs:73`): every invocation of a method whose containing type's **simple name** is
  `JwtSecurityTokenHandler`, `JwtSecurityToken` or `SigningCredentials` (`:62-71`), and every `new` whose written
  type name (`Names.Creation`, syntax) is one of them. It never reads the algorithm. One token issued with
  `new SigningCredentials`, `new JwtSecurityToken`, `new JwtSecurityTokenHandler()` and `WriteToken` gives four
  Findings with the same question; `ReadJwtToken` and `ValidateToken` are reported with no algorithm in sight; the
  newer `JsonWebTokenHandler` and `TokenValidationParameters` are not seen; a target-typed `new(...)` is missed.
  Message `checks.json:496` (ask the user, then a dated suppression). Tests `SymbolPatternsTests.cs:52`, `:64`,
  `:76`; the fixture (`fixtures.json:602`) declares a user `Sample.SigningCredentials`, which only matches because the
  type is matched by simple name. `SuppressionsTests.cs:7` uses the id as text only and never runs the row.
- **The algorithm facts** (reflection on `Microsoft.IdentityModel.Tokens` 8.2.1 from the local NuGet cache,
  2026-12-08): `SecurityAlgorithms` has **no SHA-1 signature member** (no `HmacSha1`, no `RsaSha1`): its signature
  constants are `HS256/384/512`, `RS256/384/512`, `PS256/384/512`, `ES256/384/512`, their twelve XML-DSig URI forms
  (`HmacSha256Signature`, ...), and `None = "none"`. So among the library's own constants only `none` is weak; a
  weak algorithm otherwise needs a hand-written string. `SigningCredentials(SecurityKey key, string algorithm[,
  string digest])`. `TokenValidationParameters` has `RequireSignedTokens` (bool, documented default `true`),
  `ValidAlgorithms` (`IEnumerable<string>`), `SignatureValidator` and `AlgorithmValidator`.
  `SymmetricSignatureProvider.DefaultMinimumSymmetricKeySizeInBits` is 128, below RFC 7518's 256 for HS256.
- **Key material neighbours:** `no-hardcoded-jwt-secret` (`SecretPatterns.cs:133`, `SigningKeyValues`) reports a
  constant `SymmetricSecurityKey`, the only case where a key's length is known statically.
- **The judgment-call example.** `jwt-strong-signature` is the documented example of a judgment call: `README.md:51`
  and the suppression example at `:251`, `CONTEXT.md:89` (Suppression comment), ADR 0008 (`:3` "the first example",
  `:24`), `ideas.md:128`, plan 30 (`csrf-enabled`'s message "a judgment call like `jwt-strong-signature`").
  `csrf-enabled` (`checks.json:203`) is a live judgment call that could take its place.
- **Engine fit.** All three are Symbol rows today. Taint (ADR 0013) resolves sinks by symbol and follows untrusted
  input; "a value stored under a secret name" and "the same bytes every run" have no source or symbol sink there,
  as plan 32 D6 found for IVs.

## Design

Shared: Symbol rows; types and members by qualified name (`Symbols.Is`, `Symbols.QualifiedName`), arguments by
parameter name through the operation (`CryptoPatterns.Argument`, `:329`). Test files are included for the two crypto
rows, as plan 32 D9, and skipped for `unpredictable-random` (D8).

### 1. The look-through, two gaps (D3, D4)

- `Outermost` climbs from a reference through `.AsSpan(...)`, `.AsMemory(...)`, `.Slice(...)` and a range element
  access (`x[a..b]`) before the parent test, so `Fill(iv.AsSpan())`, `WriteInt64BigEndian(nonce.AsSpan(4), n)` and
  `Fill(nonce[..4])` count as passing the variable on, and a sink written `iv.AsSpan()` is still a sink.
  `IsFixedValue` unwraps those same calls on the sink value before its own symbol lookup, so
  `aes.EncryptCbc(data, FixedIv.AsSpan())` is judged as `FixedIv`.
- `FixedBytes.Is` accepts `stackalloc byte[n]` with no initializer (zeros) and `stackalloc byte[] { ... }` /
  `stackalloc[] { ... }` with constant elements; through the look-through, `Span<byte> iv = stackalloc byte[16];`
  is one fixed local.

Both change `unpredictable-iv` and `password-salt` (one fewer false positive, one more true positive).

### 2. `unique-aead-nonce` (D1, D2, D5, D6)

Sinks (encryption only): the `nonce` argument of `Encrypt`, both overloads, on `System.Security.Cryptography.AesGcm`,
`AesCcm` and `ChaCha20Poly1305`.

Reported:
- a fixed nonce: `FixedBytes.IsFixedValue`, so `new byte[12]`, a constant array, `stackalloc byte[12]`, through
  one local or one `static readonly` field;
- a nonce generated once (D5): a `readonly` field, static or not, with any initializer (typically
  `RandomNumberGenerator.GetBytes(12)`), that nothing else in the file writes or passes on. The same bytes then
  serve every message the object encrypts. New `FixedBytes.IsSetOnce(ctx, value, sinks)`, sharing
  `IsWrittenOrPassedOn`. Nonce sinks only; IV sinks keep plan 32's rule.

Not reported: `RandomNumberGenerator.GetBytes(12)` or a filled buffer at the call, a counter-derived nonce (any
write to the buffer, D2), a parameter, `Decrypt`, third-party AEAD (BouncyCastle, NSec). Finding on the value; the
detail says "fixed" or "generated once and reused for every message". New handler `CryptoPatterns.FixedNonce`
beside `FixedIv`; `FixedIv` is unchanged apart from §1.

### 3. `unpredictable-random` (D6, D7, D8)

A call to any method declared on `System.Random` (by `Symbols.Is` on the method's containing type, so
`Random.Shared` and subclasses count and a user `Random` does not), reported when its value must not be guessed:

1. **Stored under a security name.** The call is climbed through parentheses, casts, arithmetic (`+ - * %`),
   `ToString(...)`, interpolation holes, `string.Concat`/`Join`, `new string(...)` and
   `Convert.ToBase64String`/`ToHexString`/`ToHexStringLower` to where it lands, and `SecretSlots.NameOf` names the
   slot. If it lands in a local whose name is not a security name, that local's references are climbed once more
   (one hop, as the fixed-value look-through). For a `void` member (`NextBytes`, the span `GetItems` and
   `GetHexString`, `Shuffle`) the value is the buffer argument: its variable's name, then (one hop) its references.
2. **Inside a member with a security name.** The call sits in a method, property or local function (climbing out
   of lambdas) named as one: `GenerateToken`, `NewSalt`, `CreateOtp`. This catches the usual generators,
   `new string(Enumerable.Range(0, n).Select(_ => chars[rng.Next(chars.Length)]).ToArray())` and the
   `StringBuilder` loop, which the climb in 1 cannot follow.

Security name: new `SecretNames.IsUnguessable(name)`: `Classify(name) != None`, or the last word is `salt`, `nonce`,
`iv`, `otp`, `pin`, `passcode`, `csrf` or `xsrf`, or the name ends in `key` after `encryption`, `aes`, `hmac`,
`crypto`, `cipher`, `master` or `session`, in `id` after `session`, or in `code` after `verification`,
`confirmation`, `reset`, `recovery`, `activation`, `invite`, `auth`, `mfa`, `otp` or `security`. The existing
non-secret last words still exclude (`tokenLength`), and `IsUnguessable` also rejects a last word `size`
(`saltSize`) without adding it to `Classify`'s list, which the secret rows use.

Not reported: a die roll, jitter, sampling, a seeded `new Random(42)` outside such a slot, anything in a test file
(D8). Finding on the call; the detail names the name ("stored as `resetToken`", "inside `GenerateSalt`"). New
`PredictableRandomPattern.cs`; `SymbolPatterns.UnpredictableRandom` and its two constants go.

### 4. `jwt-strong-signature` (D9, D10, D11)

Types by qualified name: `Microsoft.IdentityModel.Tokens.SigningCredentials` (and derived, e.g.
`X509SigningCredentials`), `Microsoft.IdentityModel.Tokens.TokenValidationParameters`,
`System.IdentityModel.Tokens.Jwt.JwtSecurityToken`.

Reported:
- **A weak algorithm:** the `algorithm` argument of a `SigningCredentials` constructor, or an element of the value
  set as `TokenValidationParameters.ValidAlgorithms` (array, collection expression, collection initializer), whose
  constant (`GetConstantValue`, so `SecurityAlgorithms.None` and a `const` count) is not on the strong list: the
  twelve JWA names `HS256` ... `ES512` and their twelve URI forms, as `SecurityAlgorithms` 8.2.1 gives them, compared
  ordinally. `none` (any case) gets its own detail.
- **Unsigned tokens accepted:** `RequireSignedTokens` set to a constant `false` on a `TokenValidationParameters`
  (assignment or object initializer).
- **An unsigned token issued (D10):** `new JwtSecurityToken(...)` on an overload with a `signingCredentials`
  parameter, whose argument is omitted or a constant `null`.

Not reported: a non-constant algorithm (read from configuration), handler calls (`CreateToken`, `WriteToken`,
`ReadJwtToken`, `ValidateToken`), key sizes (D11), `SignatureValidator`/`AlgorithmValidator` delegates, user types
that share a name. Finding on the algorithm expression, the `false`, or the creation. New `JwtSignaturePattern.cs`;
`SymbolPatterns.JwtSigning` and its constants go.

### Messages

| Row | Message |
|---|---|
| `unique-aead-nonce` (new) | Do not reuse an AEAD nonce. `AesGcm`, `AesCcm` and `ChaCha20Poly1305` need a nonce that never repeats under one key: a repeat reveals how the two messages differ and can let an attacker forge messages. Make a new nonce for each message (`RandomNumberGenerator.Fill(nonce)`, 12 bytes) or take it from a counter that is never reset for this key, and store it with the ciphertext; it need not be secret. Data already encrypted with a repeated nonce stays exposed: tell the user. |
| `unpredictable-random` (reworded) | Do not use `System.Random` for a value that must not be guessed (a token, password, key, salt, nonce, session id or one-time code): its output follows from its seed and a few earlier values. Use `RandomNumberGenerator`: `GetInt32`, `GetBytes`, `GetHexString` or `GetString`. |
| `jwt-strong-signature` (reworded) | This JWT can be forged: it is signed with `none` or an algorithm outside HS256-512, RS256-512, PS256-512 and ES256-512, it is created without signing credentials, or its validation accepts unsigned tokens. Sign with `SecurityAlgorithms.HmacSha256` (a key of at least 32 random bytes), `RsaSha256` or `EcdsaSha256`, pass `SigningCredentials` when creating the token, and leave `RequireSignedTokens` at `true`. |

## Decisions

Agreed 2026-12-09 (user): every open decision below with its recommendation.

Resolved:

- **AEAD nonces are a follow-up of `unpredictable-iv`** (plan 32 D8, user 2026-12-08); the theme file named
  "the `nonce` parameters as sinks of `CryptoPatterns.FixedIv`" as the next step. D1 revisits the id.
- **`unpredictable-random` may be too broad: a follow-up** (revival review #133, user 2026-12-05).
- **`jwt-strong-signature`'s strength judgment is a policy call, not to be inferred** (`docs/fixes/no-fix-yet.md`
  §1). D9 puts it to the user.

Open, with a recommendation:

- **D1. Extend `unpredictable-iv` or a new id?** **Recommended:** a new id, `unique-aead-nonce`. The requirement
  differs: a CBC IV must be unpredictable, a nonce only unique, so a counter is right for a nonce and wrong for an
  IV, and the IV message ("Generate a new IV ... `GenerateIV()`") would mislead. Reuse is also worse (GCM loses its
  authentication key), and D5 applies to nonces only. The handler sits beside `FixedIv` and shares the look-through,
  so the cost is one row. **Alternative:** add the `nonce` sinks to `FixedIv`, as the theme file's note says, with a
  nonce detail and a message reworded to "IV or nonce"; one fewer id, one muddier message. (changes what a Check
  reports)
- **D2. Does a counter-derived nonce count?** **Recommended:** no. A counter is the deterministic construction
  NIST SP 800-38D describes; whether it is ever reset for the key is not visible in the code. After D3 any write to
  the buffer (`BinaryPrimitives.Write*`, an element assignment, `Fill`) makes it not fixed. **Alternative:** report a
  nonce written only from a non-`static` counter field (reset with each object); a guess about object lifetime.
- **D3. Writes through `AsSpan`/`AsMemory`/`Slice`/ranges.** **Recommended:** count them as passing the variable on,
  and judge a sink written `x.AsSpan()` as `x`; today `Fill(iv.AsSpan())` leaves `iv` "fixed" in `unpredictable-iv`
  and `password-salt`, and every span nonce would be misreported. **Alternative:** treat any invocation with the
  variable as receiver as a write; simpler, but `FixedIv.CopyTo(buffer)` would hide a fixed IV. (changes what a
  Check reports: `unpredictable-iv` and `password-salt` lose a false positive)
- **D4. `stackalloc` as fixed bytes.** **Recommended:** yes, with no initializer or constant elements, in
  `FixedBytes.Is`, so all three rows that use it see it. **Alternative:** nonce sinks only, leaving the IV and salt
  rows as they are. (changes what a Check reports: `unpredictable-iv` and `password-salt` gain a true positive)
- **D5. A nonce generated once and reused.** `private readonly byte[] nonce = RandomNumberGenerator.GetBytes(12);`
  is random, so not fixed, but repeats for every message the object encrypts: the commonest real nonce bug.
  **Recommended:** report it for nonce sinks: a `readonly` field (static or not) with an initializer, not written or
  passed on in the file. **Alternatives:** fixed bytes only, as `unpredictable-iv`; or also a local generated before
  a loop and used inside it (needs loop structure, later); or apply the field rule to IVs too (changes
  `unpredictable-iv`). (changes what a Check reports)
- **D6. What is a security context for `unpredictable-random`?** **Recommended:** names, as design 3: the slot the
  value lands in (`SecretSlots.NameOf`, one local hop) or the enclosing member's name, judged by
  `SecretNames.IsUnguessable`, which extends plan 05's classifier with salt, nonce, IV, OTP, PIN, session id,
  encryption-key and verification-code words. The theme file proposed the same heuristic for `no-insecure-random`.
  **Alternatives:** keep every call but reword to ask the user (one Finding per dice roll, which an agent cannot act
  on); API sinks only (`Random` bytes reaching an IV, key or salt sink: precise but misses tokens and passwords, the
  common case); a Taint label with name sinks, which ADR 0013 does not have. (changes what a Check reports)
- **D7. Which `Random` members, matched how?** **Recommended:** every method declared on `System.Random` by
  qualified name, so `NextBytes(salt)` and `GetHexString` count and a user `Random` does not. **Alternative:** `Next`
  only, as today. (changes what a Check reports)
- **D8. Test files for `unpredictable-random`.** **Recommended:** skipped (`ctx.IsTestFile`): tests build fake tokens
  and seeded data with `Random` on purpose, and the names say "token". **Alternative:** included, as the crypto rows
  (plan 32 D9), with suppressions for fixtures. (changes what a Check reports)
- **D9. `jwt-strong-signature`: keep the judgment call or report known-weak precisely?** The policy question. Among
  `SecurityAlgorithms`' own constants only `none` is weak (no SHA-1 member exists in 8.2.1); every other one is a
  JWA SHA-2 algorithm that no current guidance calls weak. **Recommended:** precise, as design 4: `none`, a constant
  outside the 24 strong names, an unsigned token, `RequireSignedTokens = false`; a fix message, no suppression
  route. An agent can act on each Finding, and the four-Findings-per-token noise goes. qlcheck, not the user's
  yearly review, owns the list; a future deprecation is a list edit. The judgment-call example moves to
  `csrf-enabled` (D12). **Alternatives:** (a) keep the judgment message but report only the algorithm choice (the
  `algorithm` argument and `ValidAlgorithms`), one Finding per choice, keeping ADR 0008's yearly re-review;
  (b) precise for the shapes above plus the judgment Finding where the algorithm is not a constant; (c) leave the row
  as it is. (changes what a Check reports)
- **D10. Unsigned tokens issued.** **Recommended:** report `new JwtSecurityToken(...)` with the `signingCredentials`
  argument omitted or `null`: the parameter is explicit and the result is an `alg: none` token. A
  `SecurityTokenDescriptor` without `SigningCredentials` is not reported: descriptors are often completed in another
  method, which `ObjectSetup` does not follow. **Alternative:** descriptors too, when `ObjectSetup.Members` has no
  `SigningCredentials` in the creating function. (changes what a Check reports)
- **D11. Undersized symmetric keys.** **Recommended:** out. A key's length is known only when its bytes are
  constant, which `no-hardcoded-jwt-secret` already reports as a worse problem; a key from configuration has no
  length to judge. **Alternative:** report `new SymmetricSecurityKey(x)` under 32 bytes where the length is constant
  (`RandomNumberGenerator.GetBytes(16)`, `new byte[16]`), a rare shape.
- **D12. The judgment-call example in the docs.** If D9 is taken, `README.md:51` and `:251`, `CONTEXT.md:89`,
  ADR 0008 (`:3`, `:24`) and `ideas.md:128` name `jwt-strong-signature` as the example of a Check that asks the
  user. **Recommended:** move them to `csrf-enabled`, whose message is a pure judgment call, and amend ADR 0008's
  example sentence (its decision is unchanged). **Alternative:** `no-hardcoded-jwt-secret`, which asks only whether
  the key is real.

## Implementation steps (one commit each, test-first)

1. **Look-through gaps (D3, D4).** Red, `FixedIvPatternTests`: skipped
   `var iv = new byte[16]; RandomNumberGenerator.Fill(iv.AsSpan()); aes.IV = iv;`, the same with `iv.AsSpan(0, 8)`
   and `iv[..8]`; reported `Span<byte> iv = stackalloc byte[16]; var c = aes.EncryptCbc(data, iv);` and
   `aes.EncryptCbc(data, FixedIv.AsSpan())`. `PasswordSaltPatternTests`: a salt filled through `AsSpan()` skipped, a
   `stackalloc` salt reported. Green: `Outermost` climbs the span calls and ranges, `IsFixedValue` unwraps them on
   the sink, `Is` accepts `stackalloc`. No count change. Self-scan 0.
2. **`unique-aead-nonce`, fixed nonces (D1, D2).** Red, new `FixedNoncePatternTests`: reported
   `gcm.Encrypt(new byte[12], ...)`, the same on `AesCcm` and `ChaCha20Poly1305`, the span overload with
   `stackalloc byte[12]`, `nonce: FixedNonce` named and reordered, through a local and a `static readonly` field;
   skipped `RandomNumberGenerator.GetBytes(12)`, a local passed to `RandomNumberGenerator.Fill`, a counter nonce
   (`BinaryPrimitives.WriteInt64BigEndian(nonce.AsSpan(4), counter)`), a parameter, `Decrypt` with a fixed nonce.
   `FixedIvPatternTests.cs:31` stays (the IV row still skips nonces). Green: `CryptoPatterns.FixedNonce`, row
   (Symbol), message, fixtures, counts +1. Self-scan 0.
3. **Nonces generated once (D5).** Red, `FixedNoncePatternTests`: reported `private readonly byte[] nonce =
   RandomNumberGenerator.GetBytes(12);` and its static form, with the "generated once" detail; skipped the same field
   refilled by `RandomNumberGenerator.Fill(nonce)` in another method, a non-`readonly` field, a field assigned in
   the constructor. `FixedIvPatternTests`: `static readonly byte[] Iv = RandomNumberGenerator.GetBytes(16)` still
   skipped. Green: `FixedBytes.IsSetOnce`. No count change. Self-scan 0.
4. **`SecretNames.IsUnguessable` (D6).** Red, `SecretNamesTests`: true for `resetToken`, `GenerateSalt`, `nonce`,
   `otp`, `sessionId`, `encryptionKey`, `verificationCode`, `apiKey`, `password`; false for `tokenLength`,
   `saltSize`, `cacheKey`, `statusCode`, `colorCode`, `delay`, `dice`, `id`. `Classify` tests unchanged. Green: the
   method and its word lists. No count change. Self-scan 0.
5. **`unpredictable-random`, narrowed (D6-D8).** Red, new `PredictableRandomPatternTests`: reported
   `string NewToken() => new Random().Next().ToString("x");`, `var resetToken = rng.Next(100000, 999999);`,
   `var n = rng.Next(); var otp = n.ToString("D6");` (one hop), `rng.NextBytes(salt)`,
   `new string(Random.Shared.GetItems(alphabet, 32))` assigned to `apiKey`, `user.SessionId = rng.NextInt64()`, the LINQ
   generator inside `GenerateToken()`, a call through a `Random` subclass; skipped `var dice = rng.Next(1, 7);`,
   `Task.Delay(rng.Next(100))`, `rng.Shuffle(playlist)`, `tokenLength = rng.Next(16, 32)`, a user `Random.Next()`,
   the reported shapes in a test file. Remove `SymbolPatternsTests.cs:174` and `:182`. Green:
   `PredictableRandomPattern.Apply`, row repointed, message, fixtures (bad `NewToken`, good a die roll). No count
   change. Self-scan 0.
6. **`jwt-strong-signature`, precise (D9-D11).** Red, new `JwtSignaturePatternTests` with stubs in
   `Microsoft.IdentityModel.Tokens` and `System.IdentityModel.Tokens.Jwt`: reported
   `new SigningCredentials(key, SecurityAlgorithms.None)`, `new SigningCredentials(key, "HS1")`, a `const` holding
   `"none"`, `ValidAlgorithms = ["none"]`, `RequireSignedTokens = false` (assignment and initializer),
   `new JwtSecurityToken(issuer, audience, claims, expires: when)` and the same with `signingCredentials: null`;
   skipped `HmacSha256`, `RsaSha256Signature`, `EcdsaSha512`, an algorithm from a parameter, `WriteToken`,
   `ReadJwtToken`, `ValidateToken`, `new JwtSecurityTokenHandler()`, a user `Sample.SigningCredentials` with
   `"none"`. Remove `SymbolPatternsTests.cs:52`, `:64`, `:76`. Green: `JwtSignaturePattern.Apply`, row repointed,
   message, fixtures (stubs in the real namespaces; bad `SecurityAlgorithms.None`, good `HmacSha256`).
   `SuppressionsTests` unchanged. No count change. Self-scan 0.
7. **Self-scan and docs.** `./run .`; expected 0. README counts +1 (Symbol +1); README's "Knows what it doesn't
   know" bullet and suppression example, `CONTEXT.md` (Suppression comment) and ADR 0008's example sentence move to
   `csrf-enabled` (D12), `ideas.md:128` likewise; `docs/fixes/no-fix-yet.md` §1 and `docs/fixes/jwt-strong-signature.md`
   Part B marked done by plan 35; `01-placeholders/crypto.md`: the `unpredictable-iv` follow-up note points at
   `unique-aead-nonce`, and `no-insecure-random` notes that its predicate now lives in `unpredictable-random`; plans
   index row (ADR column "0008 (amended)"); plan done. Self-scan 0.

## Risks

- **Names are a heuristic.** `unpredictable-random` misses a value passed to a helper (`Send(rng.Next())`) or stored
  under a plain name more than one hop away, and reports a jitter computed inside a member named for a token
  (`GetTokenExpiryJitter`). The detail names the name, so a wrong one is easy to judge.
- **The look-through stays file-local.** A nonce field filled in another part of a partial class is reported by D5;
  a nonce reused across a loop from one local is not.
- **Existing `jwt-strong-signature` suppressions** in user repositories stop matching any Finding once D9 lands; they
  are harmless and expire within a year.
- **The strong-algorithm list is fixed.** A valid algorithm outside IdentityModel's set (`EdDSA`, RFC 8037) would be
  reported until added; IdentityModel 8.2.1 cannot sign with it anyway.
- **Third-party crypto** (BouncyCastle `GcmBlockCipher`, NSec, `jose-jwt`) is not seen by any of the three rows.

## Effort

About 3 days: step 1 half a day, steps 2-3 half a day together, steps 4-5 a day, step 6 half a day to a day, docs an
hour.
