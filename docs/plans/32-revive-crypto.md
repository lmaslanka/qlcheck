# Plan 32: cryptography, the revivals

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 31 (chain order); 30 (its draft adds `Queries/SetValues.cs`, used for
`CipherMode.ECB`); 15 (`password-salt`'s fixed-value look-through and `Queries/FixedBytes.cs`, done)

## Progress

- **Step 1, `validate-xml-signature`:** `CryptoPatterns.XmlSignature` (Symbol). A dropped result (D1, any overload)
  gets the "result is ignored" detail; `CheckSignature();` as a statement gets one Finding, with that detail.
  Self-scan 0.
- **Step 2, `secure-cipher-mode`:** `CryptoPatterns.CipherMode` (Symbol), with a private `Argument` helper (by
  parameter name through the invocation or creation operation) for the later rows. `ECB` through `using static`
  is judged too. Self-scan 0.
- **Step 2, `secure-cipher-mode`:** `CryptoPatterns.CipherMode` (Symbol), with a private `Argument` helper (by
  parameter name through the invocation or creation operation) for the later rows. `ECB` through `using static`
  is judged too. Self-scan 0.
- **Step 4, shared look-through:** `IsFixed`/`IsWrittenOrPassedOn`/`Outermost` moved from `PasswordSaltPattern` to
  `FixedBytes.IsFixedValue(ctx, value, sinks)`; sinks are value expressions (not arguments), so an assignment's right
  side can be one. `password-salt` tests unchanged and green. Self-scan 0.
- **Step 5, `unpredictable-iv`:** `CryptoPatterns.FixedIv` (Symbol) over `FixedBytes.IsFixedValue`; the sinks (IV
  setter values and the `rgbIV`/`iv` arguments) are each other's allowed uses. Self-scan 0.
- **Step 6, self-scan and docs:** `./run .` 0. README 444 checks (Symbol 197); the four headings in
  `01-placeholders/crypto.md` marked revived, with the AEAD nonce follow-up (D8) under `unpredictable-iv`; plans index
  row. Plan done.

## Goal

Revive the four `crypto` rows the revival review kept (#134-137). Each reports a use of a sound algorithm that is
made unsafe by how it is called, which the live crypto Checks (weak hashes, weak ciphers, fixed salts) do not cover:

1. **`secure-cipher-mode`**: ECB mode, and RSA encryption with PKCS#1 v1.5 padding.
2. **`strong-crypto-key`**: an RSA or DSA key under 2048 bits, an elliptic curve under 224 bits.
3. **`unpredictable-iv`**: a symmetric cipher given a fixed IV.
4. **`validate-xml-signature`**: `SignedXml.CheckSignature()` with no key, which trusts the key the document carries.

```csharp
aes.Mode = CipherMode.ECB;                         // secure-cipher-mode
using var rsa = RSA.Create(1024);                  // strong-crypto-key
aes.IV = new byte[16];                             // unpredictable-iv
if (signed.CheckSignature()) { Accept(doc); }      // validate-xml-signature
```

Acceptance:
- Red-first tests for each reported and skipped shape below; compiling bad and good fixtures for all four rows
  (`SignedXml` stubbed in the fixture).
- Counts +4 (Symbol class). `password-salt` unchanged after the shared look-through moves (its tests stay green).
- Self-scan recorded (expected 0: qlcheck calls no `System.Security.Cryptography` API; checked with `rg`).

## Current state

- **Ids:** none of the four is in `checks.json`, the engines or the tests. Write-ups in `01-placeholders/crypto.md`.
  Out: `no-custom-crypto` (#132, rare; most `HashAlgorithm` subclasses are checksums) and `no-insecure-random` (#133,
  covered by the live `unpredictable-random`, `SymbolPatterns.cs:183`, itself perhaps too broad: a follow-up) were
  dropped by the review.
- **Live crypto Checks and overlap:**
  - `no-weak-hash` (`WeakHashPattern.cs`, plan 15): MD5 and SHA-1 only. No overlap.
  - `robust-cipher` (`WeakCipherPattern`, plan 34 step 5): DES, TripleDES and RC2 by symbol, their provider types
    and constant CryptoConfig names. A DES or 3DES object in ECB mode gives both Findings, with different fixes;
    accepted. `Queries/CryptoFactories.cs` (plan 34) has the factory-and-creation walk this plan's rows may reuse.
  - `password-salt` (`PasswordSaltPattern.cs`, plan 15): a constant salt in a key derivation. Its look-through
    (`IsFixed` `:68`, `IsWrittenOrPassedOn` `:90`: one local or one static readonly field with a fixed initializer,
    not written or passed on elsewhere in the file) is exactly the classifier `unpredictable-iv` needs, and
    `FixedBytes.Is` (`Queries/FixedBytes.cs:21`) already accepts `new byte[16]`, constant arrays and collection
    expressions, UTF-8 literals, and `Encoding.*.GetBytes`/`Convert.FromBase64String`/`FromHexString` of a constant.
    The theme file's own IV classifier predates both.
  - **PBKDF2 iteration counts** are reported by nothing today (`no-plaintext-password`'s message only names
    600,000). The review moved them out of `strong-crypto-key`, to sit later next to `password-salt`.
  - **Secrets (plan 05):** `hardcoded-secret` and its siblings read string constants by the name they are stored
    under (`SecretPatterns.cs:38`); plan 05 already noted that `strong-crypto-key` is about size, not secrecy
    (`05-secrets.md:42`). An IV is not a secret, so `unpredictable-iv` does not overlap them.
  - `jwt-strong-signature` (judgment on a JWT algorithm): no overlap.
- **The discarded `CheckSignature` result has no live owner.** The review (#137) left it "with live `unused-return`",
  but `unused-return` (`DiscardedValuePatterns.cs:59`) reports a **private method** whose every caller drops its
  result, and `use-return-value` (`:39`) only calls on its pure types (`:15`). `signed.CheckSignature();` gets no
  Finding today (D1).
- **Taint engine fit:** Taint rows (`TaintEngine.cs`) follow labelled sources to sinks; the labels
  (`Dataflow/TaintLabel.cs`) are untrusted input and a few narrower ones (`ExceptionDetail` for stack traces). None of
  the four Checks is about untrusted data: three are a constant or an API choice at one call, and the fourth
  (`unpredictable-iv`) asks whether a value is fixed, which the Taint engine has no source for (D6).
- **`Thresholds.cs`** has no crypto entries; three are added.
- **Plan 30 (draft)** adds `SetValues.IsSet(expression)`: true when an enum value is being set (assigned, passed,
  returned, initialised, through `|` and `?:`), false in `==`/`!=`, patterns, `case` labels and `HasFlag`. Its
  draft names `secure-cipher-mode` as a reuser.
- **`SignedXml` is not only a NuGet package**, as the theme file says: `System.Security.Cryptography.Xml.dll` ships
  in `Microsoft.AspNetCore.App` (shared framework and reference pack, checked in the installed 10.0 packs), so web
  projects resolve it through plan 00's references (`SharedFrameworks.cs:36`). Fixtures compile against the platform
  set only (`CSharpCompilations.Create`, `:22`), so the fixture still stubs it in `System.Security.Cryptography.Xml`.
- **API facts** (reflection on .NET 10, Linux, 2026-12-08): the size parameter is `keySizeInBits` (`RSA.Create`,
  `DSA.Create`), `dwKeySize` (`RSACryptoServiceProvider`, `DSACryptoServiceProvider`) or `keySize` (the `*Cng` and
  `*OpenSsl` RSA, DSA, ECDsa and ECDiffieHellman constructors). `ECDsa` and `ECDiffieHellman` derive from
  `ECAlgorithm`. `ECCurve.NamedCurves` has `brainpoolP160r1/t1` and `brainpoolP192r1/t1` under 224 bits and no
  P-192; `ECCurve.CreateFromFriendlyName("nistP192")` and `("prime192v1")` give 192-bit keys. Defaults:
  `new RSACryptoServiceProvider()` 1024 bits, `RSA.Create()` and `DSA.Create()` 2048. `SymmetricAlgorithm` has
  `EncryptEcb`/`DecryptEcb` and `Try` forms, `EncryptCbc`/`EncryptCfb` (and `Try` forms) taking `iv`, and
  `CreateEncryptor(rgbKey, rgbIV)`. `RSACryptoServiceProvider.Encrypt(rgb, fOAEP)`; `RSA.Encrypt(data, padding)`.

## Design

Shared: all four are Symbol rows in `SymbolEngine.cs`, in one new `CryptoPatterns.cs`. Types and members are matched
by qualified name (`Symbols.Is`, `Symbols.QualifiedName`), so derived types count and user types that share a name do
not. Arguments are found by parameter name through the operation, as `password-salt` does, so named and reordered
arguments work. Test files are included, generated files get no special handling, as `password-salt` and
`no-weak-hash` (D9).

### 1. `secure-cipher-mode`

Reported:
- a reference to `System.Security.Cryptography.CipherMode.ECB` where plan 30's `SetValues.IsSet` is true, so not
  in `==`/`!=`, a pattern or a `case` label, which read the mode rather than choose it (D7);
- a call to `EncryptEcb`, `TryEncryptEcb`, `DecryptEcb` or `TryDecryptEcb` declared on `SymmetricAlgorithm`;
- `Encrypt` or `TryEncrypt` on a type that is `RSA`, whose `padding` argument is the `RSAEncryptionPadding.Pkcs1`
  property (`Decrypt` with `Pkcs1` is not reported: old data must still be read);
- `RSACryptoServiceProvider.Encrypt(rgb, fOAEP)` with `fOAEP` a constant `false`.

Not reported: `PaddingMode.None` (review #134), other modes, OAEP paddings. Finding on the `ECB` reference, the call,
or the padding argument; the detail names the shape and its fix (`AesGcm`, or `CipherMode.CBC` with a random IV;
`RSAEncryptionPadding.OaepSHA256`; `fOAEP: true`).

### 2. `strong-crypto-key`

The family comes from the containing or receiver type: `RSA`, `DSA`, or `ECAlgorithm`. Reported when a constant
(`GetConstantValue`, so a named `const` counts) is below the family's threshold (`Thresholds.RsaMinKeyBits` and
`DsaMinKeyBits` 2048, `EcMinKeyBits` 224):
- the `keySizeInBits`, `dwKeySize` or `keySize` argument of a constructor or method of such a type;
- an assignment to `KeySize` (an object initializer too) on a receiver of such a type;
- for curves: a reference to `ECCurve.NamedCurves.brainpoolP160r1`, `brainpoolP160t1`, `brainpoolP192r1` or
  `brainpoolP192t1`, and `ECCurve.CreateFromFriendlyName` with a constant name from a short list of curves under 224
  bits (`nistP192`, `prime192v1`, `secp192r1`, `secp192k1`, `secp160r1`, `secp160r2`, `secp160k1`, and the four
  brainpool names), ignoring case (D2).

Not reported: a size that is not constant; a receiver typed only `AsymmetricAlgorithm` (family unknown); a
parameterless constructor whatever its default (D3); PBKDF2 iteration counts (later, next to `password-salt`).
Finding on the size expression or the curve reference; the detail gives the family, the size and the minimum.

### 3. `unpredictable-iv`

Sinks (encryption only):
- an assignment to `SymmetricAlgorithm.IV` (a derived type's too; an object initializer too);
- the `rgbIV` argument of `SymmetricAlgorithm.CreateEncryptor(rgbKey, rgbIV)` (review #136);
- the `iv` argument of `EncryptCbc`, `EncryptCfb`, `TryEncryptCbc` and `TryEncryptCfb` (D4).

Reported when the value is fixed: `FixedBytes.Is`, or through the shared look-through (one local, or one static
readonly field with a fixed initializer, that nothing else in the file writes or passes on). So
`var iv = new byte[16]; RandomNumberGenerator.Fill(iv); aes.IV = iv;` is not reported. The cipher's `Mode` is not
tracked: CBC is the default, a fixed IV weakens every mode that uses one, and ECB is `secure-cipher-mode`'s (D5).

Not reported: `GenerateIV()`, `RandomNumberGenerator.GetBytes(16)`, a parameter, a slice of the ciphertext,
`CreateDecryptor`/`DecryptCbc` (the encrypting side is the one to fix), AEAD nonces (`AesGcm`, D8). Finding on the
value expression, as `password-salt`.

### 4. `validate-xml-signature`

A call to `CheckSignature()` with no arguments whose method is declared on
`System.Security.Cryptography.Xml.SignedXml` (subclasses such as SAML libraries' `SignedXmlWithId` included). Also,
per D1, a call to any `CheckSignature` overload used as an expression statement, with the detail "the result is
ignored". Not reported: `CheckSignature(certificate, verifySignatureOnly)`, `CheckSignature(key)`,
`CheckSignatureReturningKey(out key)` (the caller gets the key to compare), a user method named `CheckSignature`.
Finding on the invocation.

### Messages

| Row | Message |
|---|---|
| `secure-cipher-mode` | Do not encrypt with ECB mode or with RSA PKCS#1 v1.5 padding. ECB turns equal blocks into equal ciphertext, so patterns in the data show through; PKCS#1 v1.5 encryption is open to padding-oracle attacks. Use `AesGcm` (or CBC with a random IV and an HMAC) and `RSAEncryptionPadding.OaepSHA256`. Data already encrypted this way stays exposed until re-encrypted: tell the user. |
| `strong-crypto-key` | This key is too short to resist attack: RSA and DSA keys need at least 2048 bits, elliptic curves at least 224. Use `RSA.Create(3072)` or `ECDsa.Create(ECCurve.NamedCurves.nistP256)`. Keys already issued at this size must be replaced: tell the user. |
| `unpredictable-iv` | Do not encrypt with a fixed IV. Under the same key, equal messages then give equal ciphertext, and messages that start alike can be told apart. Generate a new IV for each message (`aes.GenerateIV()` or `RandomNumberGenerator.GetBytes(16)`) and store it with the ciphertext; it need not be secret. |
| `validate-xml-signature` | `CheckSignature()` without arguments checks the signature against the key inside the document, so a document forged and signed with the attacker's own key passes. Check it against a key you trust: `CheckSignature(trustedCertificate, verifySignatureOnly: true)` or `CheckSignature(trustedKey)`, and act on the result. |

## Decisions

Resolved:

- **`secure-cipher-mode`:** `CipherMode.ECB`, `EncryptEcb`/`DecryptEcb`, `RSAEncryptionPadding.Pkcs1` for
  encryption, `rsa.Encrypt(data, false)`; `PaddingMode.None` not reported (user, revival review 2026-12-05).
- **`strong-crypto-key`:** key sizes only (RSA/DSA < 2048, EC < 224), constant-evaluated, thresholds in
  `Thresholds.cs`; PBKDF2 iterations later, next to `password-salt` (user, revival review 2026-12-05).
- **`unpredictable-iv`:** as planned, plus `CreateEncryptor(key, constantIv)` (user, revival review 2026-12-05).
- **`validate-xml-signature`:** `CheckSignature()` with no arguments; a discarded result "stays with live
  `unused-return`" (user, revival review 2026-12-05). That premise does not hold; see D1.
- **`no-custom-crypto` and `no-insecure-random` dropped** (user, revival review 2026-12-05).
- Plan 01 D9: one theme file per plan, smallest first.

Agreed with the recommendation (user, 2026-12-08):

- **D1. The discarded `CheckSignature` result.** No live row reports `signed.CheckSignature(cert, true);`.
  Recommended: report it here, any overload, with its own detail; ignoring the result accepts every document.
  Alternatives: add `SignedXml.CheckSignature` to `use-return-value`'s list (its message fits, but says nothing about
  the security cost); leave it unreported.
- **D2. Elliptic curves.** Recommended: the four small `NamedCurves` properties, constant sizes on EC types, and
  `CreateFromFriendlyName` with a name from the short list; the friendly name is the only way to get P-192, which
  `NamedCurves` lacks. Alternatives: also `CreateFromValue` with the matching OIDs; or no friendly names.
- **D3. Parameterless constructors that default to 1024 bits** (`new RSACryptoServiceProvider()`, checked).
  Recommended: not reported; the review asked for constant-evaluated sizes, and such an object is usually filled by
  `ImportParameters` or `FromXmlString`, so its default key is never used. Alternative: report them unless an import
  call on the same local follows.
- **D4. `EncryptCbc`/`EncryptCfb` IVs.** Recommended: include them; they are the one-shot form of
  `CreateEncryptor(key, iv)` and take the same bytes. Alternative: only the review's two sinks.
- **D5. Mode and direction are not tracked.** An `IV` set on an object that only decrypts is reported too.
  Recommended: accept; telling them apart needs the object's later calls, and a fixed decryption IV means the other
  side encrypts with one. Alternative: report an `IV` assignment only when the same local also calls
  `CreateEncryptor` or an `Encrypt*` method in the method.
- **D6. Engine.** Recommended: Symbol for all four, `unpredictable-iv` reusing `password-salt`'s look-through
  (moved to `Queries/FixedBytes.cs`). Alternative: a new Taint label for fixed bytes with the IV sinks; it would
  follow values across reassignments in a method, but it cannot see `RandomNumberGenerator.Fill(iv)` change an array
  in place (a false positive the look-through avoids), and the static readonly field case crosses methods.
- **D7. `CipherMode.ECB` read rather than chosen.** Recommended: report it only where plan 30's `SetValues.IsSet`
  is true; a guard that rejects ECB is the fix, not the problem. If plan 30 lands without that query, the same test
  goes in `CryptoPatterns.cs`. Alternative: report every reference.
- **D8. AEAD nonces.** A fixed nonce in `AesGcm.Encrypt(nonce, ...)`, `AesCcm` or `ChaCha20Poly1305` is worse than a
  fixed IV. Recommended: out of this plan (the review scoped the Check to IVs); note it as a follow-up in the theme
  file. Alternative: add the `nonce` parameters as sinks here.
- **D9. Test and generated code.** Recommended: included, like `password-salt` and `no-weak-hash`. Alternative: skip
  test files for `unpredictable-iv` and `secure-cipher-mode`, where known-answer tests use fixed IVs and ECB vectors
  on purpose.

## Implementation steps (one commit each, test-first)

1. **`validate-xml-signature`.** Red: `if (signed.CheckSignature())`, the same on a stub subclass, and (D1)
   `signed.CheckSignature(cert, true);` as a statement are reported; `CheckSignature(cert, true)` and
   `CheckSignature(key)` used in a condition, `CheckSignatureReturningKey(out key)`, and a user type's
   `CheckSignature()` are not. Green: `CryptoPatterns.cs`, row (Symbol), message, fixtures with a `SignedXml` stub,
   counts +1.
2. **`secure-cipher-mode`.** Red: `aes.Mode = CipherMode.ECB`, `CipherMode.ECB` passed as an argument and held in a
   local, `aes.EncryptEcb(data, PaddingMode.PKCS7)`, `aes.DecryptEcb(...)`,
   `rsa.Encrypt(data, RSAEncryptionPadding.Pkcs1)`, `csp.Encrypt(data, false)` (and through a `const bool`) are
   reported; `CipherMode.CBC`, `mode == CipherMode.ECB`, `case CipherMode.ECB:`,
   `rsa.Decrypt(data, RSAEncryptionPadding.Pkcs1)`, `OaepSHA256`, `csp.Encrypt(data, true)` and `PaddingMode.None`
   are not. Green: handler (`SetValues.IsSet` for the `ECB` reference), row, message, fixtures, counts +1.
3. **`strong-crypto-key`.** Red: `RSA.Create(1024)`, `new RSACryptoServiceProvider(1024)`, `new DSACng(1024)`,
   `rsa.KeySize = 1024`, `new RSAOpenSsl { KeySize = 1536 }`, a `const int Bits = 1024` argument, `new ECDsaCng(192)`,
   `ECDsa.Create(ECCurve.NamedCurves.brainpoolP192r1)`, `ECCurve.CreateFromFriendlyName("nistP192")` are reported
   with the detail; `RSA.Create(2048)`, `RSA.Create()`, `new RSACryptoServiceProvider()` (D3), a size from a
   parameter, `ECCurve.NamedCurves.nistP256` and `brainpoolP224r1`, and `KeySize` on an `AsymmetricAlgorithm`
   variable are not. Green: three `Thresholds.cs` constants, handler, row, message, fixtures, counts +1.
4. **Shared fixed-value look-through.** Move `IsFixed`/`IsWrittenOrPassedOn` from `PasswordSaltPattern` into
   `Queries/FixedBytes.cs` as `FixedBytes.IsFixedValue(ctx, expression, sinkArguments)`. Red: none new; the
   `password-salt` tests stay green. No count change.
5. **`unpredictable-iv`.** Red: `aes.IV = new byte[16]`, `= new byte[] { 1, 2, ... }`,
   `= Encoding.UTF8.GetBytes("0123456789abcdef")`, through a local and through a `static readonly` field,
   `new AesManaged { IV = ... }`, `aes.CreateEncryptor(key, new byte[16])` and `aes.EncryptCbc(data, fixedIv)` are
   reported; `GenerateIV()`, `RandomNumberGenerator.GetBytes(16)`, a local passed to `RandomNumberGenerator.Fill`,
   a parameter, `CreateDecryptor(key, new byte[16])`, `DecryptCbc` and `AesGcm.Encrypt` with a fixed nonce are not.
   Green: handler, row, message, fixtures, counts +1.
6. **Self-scan and docs.** `./run .`; expected 0. README counts +4 (Symbol +4); `01-placeholders/crypto.md`
   headings for the four revived rows get "- revived by plan 32" (and, per D8, the AEAD nonce follow-up); plans
   index row; plan done.

## Risks

- **Known-answer tests** use fixed IVs and ECB on purpose; with D9 they are reported in test files and need a
  human-confirmed suppression or a narrower D9.
- **`DecryptEcb` and decrypt-only `IV` setters** (D5) are reported when the code only reads data another system
  wrote. The fix is outside this repository; the messages say to tell the user.
- **The curve name list** is short and fixed; a curve outside it is missed, not misreported.

## Effort

About 2.5 days: steps 1 and 4 half a day together, steps 2, 3 and 5 half a day to a day each, docs an hour.
