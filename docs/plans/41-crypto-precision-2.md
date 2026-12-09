# Plan 41: crypto precision, round 2

Status: Done 2026-12-09 (agreed 2026-12-09, drafted 2026-12-09) · Depends on: 35 (`PredictableRandomPattern`, `SecretNames.IsUnguessable`,
`CryptoPatterns.FixedNonce`, `FixedBytes.IsSetOnce`, `JwtSignaturePattern`, done); 40 (chain order only, no shared
code)

## Progress

- **Step 1, `IsUnguessable`: time words and `Async` (D2, D4):** `SecretNames.TimeLastWords` (`delay`, `timeout`,
  `time`, `period`, `interval`, `jitter`, `backoff`, `duration`, `wait`, `sleep`, `milliseconds`, `seconds`,
  `minutes`, `ms`); `IsUnguessable` drops a trailing `async` word (when another word is left), then rejects a time last
  word as it rejects `size`, and classifies the remaining words through a new private `Classify(words)` (the public
  `Classify(name)` calls it, unchanged). `SecretNamesTests`: the six names false (`GetTokenExpiryJitter`,
  `TokenRefreshDelay`, `tokenTimeout`, `tokenRetryBackoff`, `GetTokenLengthAsync`, `tokenJitterMs`), `GenerateTokenAsync`
  and `CreateOtpAsync` true (`CreateOtpAsync` was false before: its last word was `async`); existing cases unchanged.
  Self-scan 0.
- **Step 2, `unpredictable-random`: time uses and comparisons (D1-D3):** private
  `PredictableRandomPattern.IsTimeOrComparison(model, landing)`: the landing (after `SecretSlots.Outer`) is an operand
  of `==`, `!=`, `<`, `<=`, `>` or `>=`, an argument of a method or constructor whose containing type is
  `System.TimeSpan`, `DateTime`, `DateTimeOffset` or `TimeOnly`, or lands in a slot (`SecretSlots.NameOf`) with a time
  name (new `SecretNames.IsTimeName`, over step 1's `TimeLastWords`). `Detail` asks it before the slot rule and the
  member rule for a value-returning call (a void call is judged by its buffer as before); `HopDetail` drops each
  reference whose landing passes it. `PredictableRandomPatternTests` (a `Mailer` with `SetToken(int token)`,
  `SetToken(string token)` and `Send(int value)`): the step's four reported shapes (D1's three pin plan 35's behaviour
  and were green already) and twelve skipped (the step's eleven and `var n = rng.Next(); return n == resetCode;`
  through the hop); `SecretNamesTests` gain `IsTimeName`. Message and fixtures unchanged. Self-scan 0.
- **Step 3, element increments as writes (D7):** `FixedBytes.IsWrittenOrPassedOn` counts an element reference under
  prefix or postfix `++`/`--` (new private `IsElementWrite`, which also holds the existing element-assignment case), so
  `unique-aead-nonce`, `unpredictable-iv` and `password-salt` no longer call a counter fixed. `FixedNoncePatternTests`:
  a `static readonly byte[] Counted = new byte[12]` with `Counted[11]++`, `++Counted[^1]`, `Counted[11]--` and
  `--Counted[^1]` before `gcm.Encrypt(Counted, ...)`, skipped; `FixedIvPatternTests`: `FixedIv[15]++` and
  `++FixedIv[^1]` before `EncryptCbc(data, FixedIv)`, skipped. Self-scan 0.
- **Step 4, `unique-aead-nonce`: a nonce reused across a loop (D5, D6):** `StmtFacts.EnclosingLoop(node)` (the
  innermost `for`, `foreach`/`await foreach`, `while` or `do` whose repeated part holds the node, null at a lambda,
  local function or member) and `StmtFacts.RepeatedParts(loop)` (body, a `for`'s condition and incrementors, a
  `while`/`do` condition); `FixedBytes.IsWrittenOrPassedOn` takes an optional scope node (the file root by default)
  and shares a `References` helper; new `FixedBytes.IsReusedInLoop(ctx, sink, sinks)`, the third test in
  `NonceDetail` after `IsFixedValue` and `IsSetOnce`, with the detail "This nonce is made once before the loop and
  reused for every message the loop encrypts." `FixedNoncePatternTests`: eight reported shapes (the step's six, an
  `await foreach`, a `for` initializer), a `new byte[12]` before a loop reported once as fixed, sixteen skipped (the
  step's list, an `Encrypt` before the loop, a refill by assignment in a `while`, a counter in a `for` incrementor, the
  `foreach` variable as nonce, `new AesGcm(key, 16).Encrypt(...)` and `gcm = new AesGcm(...)` in the loop, a lambda in
  the loop, a view stored before the loop); `StmtFactsTests` gain `EnclosingLoop` (seven loops found, five nulls). A
  mutation run (each of the four guards off) fails exactly the cases each covers. **Changes from the design:** (1) a
  nonce stored in another variable, or a view of it (`var tail = nonce.AsSpan(4)`), anywhere in the file is not judged:
  a counter written through the view inside the loop would not be seen by the scoped write test, a plausible shape;
  (2) a `foreach` iteration variable counts as declared in the repeated part (a new value each pass); (3) the receiver
  must be a local, parameter or field neither declared nor assigned in the repeated part: a property or a call as
  receiver may make a cipher per pass, so it is skipped like `new AesGcm(k).Encrypt(...)`; (4) a call in a `foreach`
  collection or a `for` initializer runs once, so it is judged by the loop around that loop, if any. Self-scan 0 (an
  `expression-complexity` Finding in `IsReusedInLoop` fixed by moving the variable tests to `MadeBefore`).
- **Step 5, `jwt-strong-signature`: `EdDSA` (D8):** `StrongAlgorithms` gains `EdDSA` (ordinal); the comment names RFC
  8037's `EdDSA` in place of "as `SecurityAlgorithms` 8.2.1 gives them"; the detail and the `checks.json` message say
  "HS256-512, RS256-512, PS256-512, ES256-512 and EdDSA". `JwtSignaturePatternTests`: `new SigningCredentials(key,
  "EdDSA")` and `ValidAlgorithms = ["EdDSA", "ES256"]` skipped; `"eddsa"` and `"Ed25519"` reported, each detail naming
  `EdDSA` among the strong families. Fixtures unchanged. Self-scan 0.
- **Step 6, self-scan and docs:** `./run .` 0 (`rg` finds no `System.Random`, AEAD or JWT API in qlcheck's own code
  outside fixture strings and the three handlers). README unchanged (448 checks). `01-placeholders/crypto.md`: the
  `no-insecure-random` note names the time and comparison skips and the `Async` drop; the `unpredictable-iv` follow-up
  note gains the loop rule and the element-increment write. Plans index row unchanged (it already names what was
  built). Plan done.

## Goal

Close the limits plan 35 recorded in its Risks and Progress sections, where the code shows they are real:

1. **`unpredictable-random` reports time and sampling values** inside members named for a token: the jitter, delay and
   back-off around a token refresh, a sampling test, and a value compared with a secret-named variable (D2-D4).
2. **`unique-aead-nonce` misses a nonce made once and reused across a loop** from one local or parameter (D5, D6). On
   the way, an element increment (`nonce[11]++`) counts as a write in the shared look-through (D7).
3. **`jwt-strong-signature` accepts `EdDSA`** (RFC 8037) (D8).

A value passed to a helper is already judged by the helper's parameter name (D1: pinned, not changed). Third-party
crypto stays out (D9).

```csharp
mailer.SetToken(rng.Next());                                            // reported today; pinned by a test
TimeSpan GetTokenExpiryJitter() => TimeSpan.FromSeconds(rng.Next(30));  // no longer reported
await Task.Delay(rng.Next(100, 500));      // inside RefreshTokenAsync:   no longer reported
bool Matches(int resetCode) => resetCode == rng.Next();                 // no longer reported
var nonce = RandomNumberGenerator.GetBytes(12);
foreach (var m in messages) gcm.Encrypt(nonce, m, cipher, tag);         // unique-aead-nonce
new SigningCredentials(key, "EdDSA");                                   // no longer reported
```

Acceptance:
- Red-first tests for each reported and skipped shape below.
- No count change (448 checks); no new row. `unpredictable-random`, `unique-aead-nonce`, `unpredictable-iv`,
  `password-salt` and `jwt-strong-signature` change what they report (D2-D8).
- Self-scan recorded (expected 0: outside fixture strings and the three handlers qlcheck uses no `System.Random`,
  AEAD or JWT API; checked with `rg`).

## Current state

Checked on scratch projects with `./run --human --check <id>` (2026-12-09).

- **A value passed to a helper is already judged by the parameter's name.** `PredictableRandomPattern.ValueDetail`
  (`Catalog/PredictableRandomPattern.cs:67`) climbs the call to its landing (`Carrier`, `:155`) and asks
  `SecretSlots.NameOf` (`Queries/SecretSlots.cs:213`); its `ArgumentSyntax` case (`:223`) goes to `ArgumentName`
  (`:327`), which takes a named argument's name or, with a model, resolves a positional one through
  `LiteralContext.ParameterOf` (`Queries/LiteralContext.cs:135`) on the call's symbol (`SecretSlots.cs:344-349`). So,
  with `Mailer.SetToken(int token)` and `Mailer.Send(int value)`:
  - `mailer.SetToken(rng.Next())`, `mailer.SetToken(rng.Next().ToString("x"))` and the one-hop
    `var n = rng.Next(); mailer.SetToken(n);` **are reported** ("stored as `token`");
  - `mailer.Send(rng.Next())` is not: the callee says only `value`. Knowing that `Send` stores it as a token needs the
    callee's body, which ADR 0013 rules out ("Data passed to a helper is therefore not followed", `:24`);
  - `mailer.SetResetCode(code: rng.Next())` is not: `code` alone is no security name (`SecretNames.cs:61-64` needs
    `reset` before it), and the callee's own name is never read.
  - No test pins the positional case: `PredictableRandomPatternTests.cs:8-20` has none.
  The brief's premise ("misses `SetToken(rng.Next())`") does not hold; only the `Send` shape is missed, by design.
- **The member rule fires on time and sampling values.** `Detail` (`PredictableRandomPattern.cs:61`) falls back to
  `MemberDetail` (`:112`) whenever the slot is not a security name, plain or not: every enclosing method, property
  or local function whose name `SecretNames.IsUnguessable` (`Secrets/SecretNames.cs:102`) accepts. `IsUnguessable`
  says yes for any name `Classify` (`:79`) calls a secret, and `Classify` finds `token` in any word pair (`:92`)
  unless the last word is in `NonSecretLastWords` (`:31-37`: `expiry`, `expiration`, `lifetime`, `ttl` are there;
  `jitter`, `delay`, `timeout`, `async` are not). Reported on the scratch file:
  - `TimeSpan GetTokenExpiryJitter() => TimeSpan.FromSeconds(rng.Next(0, 30));` ("inside `GetTokenExpiryJitter`":
    the landing is `FromSeconds`' `value` parameter, not a security name, so the member rule decides);
  - `TimeSpan TokenRefreshDelay() => TimeSpan.FromMilliseconds(rng.Next(100));`;
  - inside `async Task RefreshTokenAsync()`: `await Task.Delay(rng.Next(100, 500))`, `Thread.Sleep(rng.Next(10))`,
    `var delay = rng.Next(100);`, `var jitter = TimeSpan.FromSeconds(rng.Next(5));` and the sampling test
    `if (rng.NextDouble() < 0.1)`, five Findings;
  - `int GetTokenLengthAsync() => rng.Next(16, 32);` ("returned by `GetTokenLengthAsync`"): the last word is `async`,
    so `tokenLength`'s exclusion (`length`, `:33`) never applies.
  Not reported: `DateTime TokenExpiry(DateTime now) => now.AddSeconds(3600 + rng.Next(60))` (last word `expiry`).
  The plan 35 test `async Task M() { await Task.Delay(rng.Next(100)); }` (`PredictableRandomPatternTests.cs:39`) is
  skipped only because `M` is not a security name.
- **Comparisons count as slots.** `NameOf`'s equality case (`SecretSlots.cs:224`, `IsEquality` `:392`) names the other
  operand, for the secret rows (`password == "hunter2"`, `SecretPatterns.cs:101`). The random row inherits it:
  `bool Check(int resetCode) => resetCode == rng.Next();` and `token == rng.Next().ToString()` are reported as
  "stored as `resetCode`" / "`token`", which they are not. `IsUnguessable` has one caller, this row
  (`PredictableRandomPattern.cs:83`, `:102`, `:123`); `NameOf` has two others (`SecretPatterns.cs:101`,
  `LiteralContext.cs:96`), which this plan does not touch.
- **The generator shapes the member rule exists for still need it.** `sb.Append(rng.Next(10))` in a loop inside
  `string GenerateOtp()` is reported only by the member rule (the landing is `Append`'s `value`), as is the LINQ
  generator (`PredictableRandomPatternTests.cs:19`). So "a named slot that is not a security name beats the member"
  would lose them.
- **Time APIs, by parameter** (reflection on the runtime the scratch project rolled forward to, 2026-12-09):
  `Task.Delay(int millisecondsDelay | TimeSpan delay)`, `Thread.Sleep(int millisecondsTimeout | TimeSpan timeout)`,
  `CancellationTokenSource.CancelAfter(int millisecondsDelay | TimeSpan delay)`, `Timer(..., int dueTime, int period)`
  and `Timer.Change(dueTime, period)`, `WaitHandle.WaitOne(int millisecondsTimeout)`; but
  `TimeSpan.FromSeconds(double value)` / `FromMilliseconds(double value)` and `DateTime.AddSeconds(double value)`
  name their parameter `value` (a `long seconds` overload of `FromSeconds` exists on newer runtimes).
- **A nonce reused across a loop is not reported.** `CryptoPatterns.FixedNonce` (`Catalog/CryptoPatterns.cs:311`)
  judges each `nonce` argument (`NonceArguments`, `:333`) by `FixedBytes.IsFixedValue` (`Queries/FixedBytes.cs:42`),
  then `FixedBytes.IsSetOnce` (`:66`, readonly fields only) (`NonceDetail`, `CryptoPatterns.cs:324`). On the scratch
  file, `var nonce = RandomNumberGenerator.GetBytes(12); foreach (var m in msgs) gcm.Encrypt(nonce, m, c, tag);` and
  a `byte[] nonce` parameter used in a `for` loop give no Finding. A local `new byte[12]` before a loop is already
  reported, as fixed.
- **Loop and flow support.** No query names the loop around a node. `StmtFacts.InsideLoop`
  (`Queries/StmtFacts.cs:31`) answers yes/no for any ancestor loop and crosses lambdas; `Reach.InfiniteLoop`
  (`Dataflow/Reach.cs:37`) reads loop statements by kind; `StylePatterns.cs:512` uses Roslyn's `AnalyzeDataFlow`
  (`WrittenInside`) on a loop body, which sees assignments to the variable but not a fill of its array
  (`RandomNumberGenerator.Fill(nonce)`). `Dataflow/Liveness.cs` (plan 39) is a backward liveness pass over the
  `ControlFlowGraph` (`:23`) and `BodyGraphs.Create` (`Dataflow/BodyGraphs.cs:76`) builds a graph for any body; liveness
  answers "is this value read later", not "does this call see the same bytes twice", so it does not serve here.
- **The shared write test misses element increments.** `FixedBytes.IsWrittenOrPassedOn` (`FixedBytes.cs:74`) counts
  an argument, an assignment to the variable and an assignment to an element (`:84`); `nonce[11]++` is a
  `PostfixUnaryExpressionSyntax`, so `private static readonly byte[] Counted = new byte[12]; ... Counted[11]++;
  gcm.Encrypt(Counted, ...)` **is reported** as fixed ("holds the same bytes on every run"), though it is a counter
  (plan 35 D2). `unpredictable-iv` and `password-salt` share the test.
- **`EdDSA` is reported as weak.** `JwtSignaturePattern.StrongAlgorithms` (`Catalog/JwtSignaturePattern.cs:42-57`) is
  the twelve JWA SHA-2 names and their URIs; any other constant gets "The algorithm `EdDSA` here is outside HS256-512,
  RS256-512, PS256-512 and ES256-512" (`:123`). Confirmed on a stub scratch: `new SigningCredentials(key, "EdDSA")`
  and `ValidAlgorithms = ["EdDSA", "ES256"]` each give a Finding. `Microsoft.IdentityModel.Tokens` 6.24.0, 6.35.0,
  7.1.2, 8.0.1, 8.1.0 and 8.2.1 in the local NuGet cache contain no `EdDSA`, `Ed25519` or `OKP` string (the same
  search finds `ES256` and `EcdsaSha256`), so IdentityModel cannot sign with it alone; a custom
  `CryptoProviderFactory` (as third-party extension libraries supply) can, and passes `"EdDSA"` to
  `SigningCredentials`.
- **Third-party crypto.** BouncyCastle.Cryptography 2.6.2 and 2.7.0 are in the local cache: its GCM nonce is the
  `nonce` parameter of the `Org.BouncyCastle.Crypto.Parameters.AeadParameters` constructor (XML docs, 2.7.0), and
  whether that object encrypts or decrypts is decided later by `GcmBlockCipher.Init(bool forEncryption, ...)`. NSec and
  jose-jwt are not in the cache, so their parameter names cannot be checked locally. No test, fixture or doc in the
  repository uses any of them.
- **Messages.** `unpredictable-random` (`checks.json:1656`) and `unique-aead-nonce` (`:1644`) fit the new behaviour
  as they stand; `jwt-strong-signature` (`:500`) lists the four algorithm families and needs `EdDSA` added.

## Design

All three stay Symbol rows (`SymbolEngine.cs:66`, `:191`, `:194`).

### 1. `unpredictable-random`: what the value is used for (D2-D4)

Before either name rule, the call's landing (`Landing`, unchanged) is judged by its use. The call is **not reported**,
by the slot rule or the member rule, when the landing:

- is an argument of a method or constructor on `System.TimeSpan`, `System.DateTime`, `System.DateTimeOffset` or
  `System.TimeOnly` (by `Symbols.QualifiedName` of the containing type: `FromSeconds`, `AddSeconds`, `new TimeSpan`);
- lands in a slot (`SecretSlots.NameOf`) whose name is a time name: last word `delay`, `timeout`, `time`, `period`,
  `interval`, `jitter`, `backoff`, `duration`, `wait`, `sleep`, `milliseconds`, `seconds`, `minutes` or `ms`
  (`millisecondsDelay`, `dueTime`, a local `delay`); or
- is an operand of a comparison (`==`, `!=`, `<`, `<=`, `>`, `>=`): sampling, or a value checked and dropped (D3).

The one local hop (`HopDetail`) applies the same test to each reference it climbs, so `var n = rng.Next(); if (n <
5) ...` gives nothing through `n`'s comparison.

`SecretNames.IsUnguessable` drops a trailing `async` word before judging and rejects the time last words above, as it
rejects `size`; this covers the member rule (`TokenRefreshDelay`, `GetTokenLengthAsync`) and a slot named as a time.
`Classify` is unchanged (the secret rows use it). New private `PredictableRandomPattern.IsTimeOrComparison(model,
landing)`; the time words as one set in `SecretNames`, shared by `IsUnguessable` and the pattern.

Still reported: `sb.Append(rng.Next(10))` inside `GenerateOtp`, the LINQ generator, `SetToken(rng.Next())`.

### 2. `unique-aead-nonce`: a nonce reused across a loop (D5-D7)

`FixedNonce` tries a third test after `IsFixedValue` and `IsSetOnce`: new `FixedBytes.IsReusedInLoop(ctx, sink,
sinks)`. The sink's `Underlying` value is a local or a parameter, and:

1. the `Encrypt` call sits in a loop: the innermost `for`, `foreach` (and `await foreach`), `while` or `do` around it,
   stopping at a lambda, local function or member (new `StmtFacts.EnclosingLoop(node)`). The loop's repeated part is
   its body, plus a `for`'s condition and incrementors and a `while`/`do` condition;
2. the variable is declared outside the repeated part (a parameter always is; a `for` initializer is outside);
3. nothing in the repeated part writes or passes it on: `IsWrittenOrPassedOn` scoped to a node (the file root
   today), sink arguments excepted, so `RandomNumberGenerator.Fill(nonce)`, `WriteInt64BigEndian(nonce.AsSpan(4),
   n)`, `nonce[^1]++` (D7) or `nonce = ...` inside the loop clears it;
4. the AEAD receiver is not created in the repeated part (`using var gcm = new AesGcm(key)` inside the loop, or
   `new AesGcm(k).Encrypt(...)`): the key may change each pass, and a nonce need only be unique per key (D6).

Detail: "This nonce is made once before the loop and reused for every message the loop encrypts." Not reported: a
lambda body (`msgs.ForEach(m => gcm.Encrypt(nonce, ...))`, `Parallel.ForEach`), a nonce passed to a helper that
encrypts, a field (calls in the loop may refill it), `Decrypt`.

**Element increments (D7).** `IsWrittenOrPassedOn` also counts `++`/`--`, prefix or postfix, on the variable's element
(`nonce[11]++`, `++nonce[^1]`). Shared, so `unpredictable-iv` and `password-salt` lose the same false positive.

### 3. `jwt-strong-signature`: `EdDSA` (D8)

`StrongAlgorithms` gains `EdDSA` (ordinal, as RFC 8037 registers it). Message and detail say "HS256-512, RS256-512,
PS256-512, ES256-512 and EdDSA". The comment's "as `SecurityAlgorithms` 8.2.1 gives them" becomes "and RFC 8037's
`EdDSA`".

### Messages

| Row | Message |
|---|---|
| `jwt-strong-signature` (reworded) | This JWT can be forged: it is signed with `none` or an algorithm outside HS256-512, RS256-512, PS256-512, ES256-512 and EdDSA, it is created without signing credentials, or its validation accepts unsigned tokens. Sign with `SecurityAlgorithms.HmacSha256` (a key of at least 32 random bytes), `RsaSha256` or `EcdsaSha256`, pass `SigningCredentials` when creating the token, and leave `RequireSignedTokens` at `true`. |

`unpredictable-random` and `unique-aead-nonce` keep their messages.

## Decisions

Agreed 2026-12-09 (run-plans): every open decision below with its recommendation.

Resolved:

- **Taint across methods is out** (ADR 0013): `Send(rng.Next())` stays unreported when nothing at the call names the
  value.

Open, with a recommendation:

- **D1. A value passed to a helper.** Already judged by the callee's parameter name (`SecretSlots.cs:344-349`); the
  remaining miss is a plain parameter (`Send(int value)`, `SetResetCode(int code)`). **Recommended:** no change; add
  tests pinning `SetToken(rng.Next())` (positional, through `ToString`, and through one local) so the behaviour plan 35
  got for free stays. The parameter name is the callee's own statement of what the value is; the method's name
  describes the operation (`ValidateToken`, `RevokeToken`, `LogToken` take a token without making one).
  **Alternative:** when the parameter name is not a security name and the callee has one parameter and a `Set`
  prefix, judge the rest of its name (`SetResetCode` → `ResetCode`); one more heuristic for a rare shape.
- **D2. Jitter and delays in a token-named member.** **Recommended:** the value's use disqualifies (design 1): an
  argument of a `TimeSpan`/`DateTime`/`DateTimeOffset`/`TimeOnly` member, a slot or member with a time name. It
  removes all six scratch false positives and keeps the generator loops. **Alternatives:** (a) a named slot that is
  not a security name beats the member rule; simpler, but `sb.Append(rng.Next(10))` in `GenerateOtp` lands in
  `Append`'s `value` and would be lost; (b) the member rule only for members returning text, bytes or an integer;
  `async Task IssueTokenAsync(User u)` that sets `u.Token` from a LINQ generator would be lost. (changes what a Check
  reports)
- **D3. A random value in a comparison.** `resetCode == rng.Next()` is reported "stored as `resetCode`".
  **Recommended:** not reported, by either rule, and relational comparisons with it: the value is checked and
  dropped, so there is nothing to guess later, and `rng.NextDouble() < 0.1` is sampling. An equality with a fresh
  random value is broken code, but not a predictable secret, and the detail would be false. `NameOf`'s equality case
  stays for the secret rows. **Alternative:** keep equality, with a "compared with `resetCode`" detail. (changes what a
  Check reports)
- **D4. A trailing `Async`.** `GetTokenLengthAsync` is a security name because its last word is `async`.
  **Recommended:** `IsUnguessable` drops a trailing `async` word first; `GenerateTokenAsync` stays a security name.
  **Alternative:** leave it; rare in a member that returns a random value directly. (changes what a Check reports)
- **D5. A nonce reused across a loop.** Plan 35 D5's deferred alternative. **Recommended:** report it, by syntax as
  design 2: the innermost loop statement around the `Encrypt`, a local or parameter declared outside its repeated
  part, not written or passed on inside it. This matches the file-local look-through `FixedBytes` already uses and
  reads plainly in tests. **Alternatives:** (a) the control-flow graph: the sink's block reaches itself on a path with
  no write (`BodyGraphs.Create`); exact about `return`/`break` right after the `Encrypt` and conditional refills, at
  about twice the code; (b) also lambdas passed to `List<T>.ForEach`, `Parallel.ForEach`/`ForEachAsync` and
  `Select`; how often a lambda runs is not visible in general. (changes what a Check reports)
- **D6. A receiver created inside the loop.** `foreach (var key in keys) { using var gcm = new AesGcm(key); gcm.Encrypt(nonce, ...); }`
  reuses the nonce under different keys, which is allowed. **Recommended:** skip when the receiver is created or
  declared in the repeated part. **Alternative:** report unless the key argument of that creation is written in the
  loop (a loop variable or a fresh key); finds `new AesGcm(sameKey)` per pass, a rare shape.
- **D7. Element increments as writes.** `Counted[11]++` on a `static readonly` nonce is reported as fixed today.
  **Recommended:** count `++`/`--` on an element as a write in `IsWrittenOrPassedOn`, for all three rows that share it
  (a counter, plan 35 D2). **Alternative:** nonce sinks only. (changes what a Check reports: `unique-aead-nonce`,
  `unpredictable-iv` and `password-salt` lose a false positive)
- **D8. `EdDSA` in the strong list.** IdentityModel up to 8.2.1 cannot sign with it, but a custom
  `CryptoProviderFactory` can, and the value is a registered JWS algorithm no guidance calls weak. **Recommended:** add
  `EdDSA` (ordinal) and name it in the message. **Alternatives:** leave the list as IdentityModel gives it, so an
  EdDSA user suppresses the Finding; or add RFC 8812's `ES256K` too (registered, rarely used with IdentityModel).
  (changes what a Check reports)
- **D9. Third-party crypto** (BouncyCastle `GcmBlockCipher`, NSec, jose-jwt). **Recommended:** out of scope. Each
  library is a new set of sinks and stubs; NSec and jose-jwt cannot be checked against a local assembly, as plan 35
  checked IdentityModel; BouncyCastle's nonce sits in `AeadParameters`, built before `Init` says whether it encrypts;
  and no user has asked. **Alternative:** BouncyCastle only: the `nonce` of an `AeadParameters` constructor (by
  qualified name, 2.x) as a `unique-aead-nonce` sink for fixed values only, since a fixed decryption nonce means a
  fixed encryption one. (changes what a Check reports, if taken)

## Implementation steps (one commit each, test-first)

1. **`IsUnguessable`: time words and `Async` (D2, D4).** Red, `SecretNamesTests`: false for `GetTokenExpiryJitter`,
   `TokenRefreshDelay`, `tokenTimeout`, `tokenRetryBackoff`, `GetTokenLengthAsync`, `tokenJitterMs` (each true
   today); true for
   `GenerateTokenAsync`, `CreateOtpAsync`, `resetToken`. Existing `IsUnguessable` and `Classify` tests unchanged.
   Green: the time-word set and the `async` drop. Self-scan 0.
2. **`unpredictable-random`: time uses and comparisons (D1-D3).** Red, `PredictableRandomPatternTests` (a `Mailer`
   with `SetToken(int token)`, `SetToken(string token)` and `Send(int value)` in the source): reported
   `mailer.SetToken(rng.Next())`, `mailer.SetToken(rng.Next().ToString("x"))`, `var n = rng.Next(); mailer.SetToken(n);`
   (all "stored as `token`"), `sb.Append(rng.Next(10))` in a loop inside `string GenerateOtp()`; skipped
   `mailer.Send(rng.Next())`, `TimeSpan GetTokenExpiryJitter() => TimeSpan.FromSeconds(rng.Next(0, 30));`, inside
   `async Task RefreshTokenAsync()`: `await Task.Delay(rng.Next(100, 500));`, `Thread.Sleep(rng.Next(10));`,
   `var delay = rng.Next(100);`, `if (rng.NextDouble() < 0.1) { }`; `DateTime IssueToken(DateTime now) =>
   now.AddSeconds(rng.Next(60));`, `bool Check(int resetCode) => resetCode == rng.Next();`,
   `bool CheckToken(string token) => token == rng.Next().ToString();`. Green: `IsTimeOrComparison` before both
   rules and in the hop. Message and fixtures unchanged. Self-scan 0.
3. **Element increments as writes (D7).** Red, `FixedNoncePatternTests`: skipped `private static readonly byte[]
   Counted = new byte[12];` with `Counted[11]++;` (and `++Counted[^1];`) before `gcm.Encrypt(Counted, ...)`;
   `FixedIvPatternTests`: the same on a `static readonly` IV given to `EncryptCbc`. Green: `IsWrittenOrPassedOn`
   counts prefix and postfix `++`/`--` on an element. Self-scan 0.
4. **`unique-aead-nonce`: a nonce reused across a loop (D5, D6).** Red, `FixedNoncePatternTests`: reported, with the
   loop detail, `var nonce = RandomNumberGenerator.GetBytes(12); foreach (var m in msgs) gcm.Encrypt(nonce, m, c,
   tag);`, a `byte[] nonce` parameter in a `for` loop, a local filled by `RandomNumberGenerator.Fill` before a `while`
   loop, a `do` loop, the inner of two nested loops, `nonce.AsSpan()` as the sink; skipped `Fill(nonce)` inside the
   loop, a counter write inside it (`WriteInt64BigEndian(nonce.AsSpan(4), n++)`, `nonce[^1]++`), a nonce declared
   inside the loop, `using var gcm = new AesGcm(key, 16);` inside a loop over keys, `Decrypt` in a loop,
   `msgs.ForEach(m => gcm.Encrypt(nonce, ...))`, a field nonce in a loop; `var nonce = new byte[12];` before a loop
   reported once, with the fixed detail. Green: `StmtFacts.EnclosingLoop`, `IsWrittenOrPassedOn` scoped to a node,
   `FixedBytes.IsReusedInLoop`, the third test in `NonceDetail`. Self-scan 0.
5. **`jwt-strong-signature`: `EdDSA` (D8).** Red, `JwtSignaturePatternTests`: skipped `new SigningCredentials(key,
   "EdDSA")` and `ValidAlgorithms = ["EdDSA", "ES256"]`; reported `"eddsa"` (ordinal) and `"Ed25519"` (a curve, not
   a JWS algorithm), each with a detail naming `EdDSA` among the strong families. Green: the list entry, comment,
   detail and message. Fixtures unchanged. Self-scan 0.
6. **Self-scan and docs.** `./run .`; expected 0. README unchanged (448 checks); `01-placeholders/crypto.md`: the
   `unpredictable-iv` follow-up note gains the loop rule, `no-insecure-random` notes time uses and comparisons are
   skipped; plans index row; plan done. Self-scan 0.

## Risks

- **Time words are names too.** A token stored in a local named `time` or `wait`, or a `TimeSpan`-typed secret, is
  missed; both are odd names for a secret. The comparison skip also hides a broken check against a fresh random value.
- **Loop syntax, not flow.** A loop that encrypts once and leaves (`Encrypt` then `return`) is reported; a nonce
  refilled on one branch only (`if (rotate) Fill(nonce)`) is not. `goto` loops and lambdas are not seen.
- **Receivers made inside a loop are trusted** to bring a new key (D6).
- **`EdDSA` users on IdentityModel alone** get a runtime error instead of a Finding; the row judges strength, not
  support.
- **Third-party crypto** stays unseen (D9); plan 35's risk stands.

## Effort

About 2 days: steps 1-2 half a day to a day, step 3 an hour, step 4 half a day, step 5 an hour, docs an hour.
