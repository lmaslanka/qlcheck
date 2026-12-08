# Plan 15: finish incomplete checks

Status: Done 2026-11-29 (agreed 2026-11-29) · Depends on: 14

## Progress

- **Step 1, `no-trace-write`** (2026-11-29): `SymbolPatterns.TraceWrite` reports `Write` and `WriteLine` whose
  resolved method is on `System.Diagnostics.Trace`, so qualified and `using static` calls count and a user `Trace` type
  does not. The row left `NameOnlyAllowlist`. Self-scan 0.
- **Step 2, `no-unsafe`:** `StylePatterns.UnsafeCode` reports every `UnsafeKeyword` token, so modifiers on types,
  members, fields and local functions and `using unsafe` aliases count, and an `unsafe` statement keeps its line and
  column. The row left `NameOnlyAllowlist`. Self-scan 0.
- **Step 3, `no-async-identifier`:** `StylePatterns.AsyncIdentifier` reports identifier tokens whose `ValueText` is
  `async` or `await`. The good fixture is an `async` method that awaits; the row left `NameOnlyAllowlist` and
  `GoodFixtureTemplate.txt`. It was the last `Row.Ident` row, so `Row.Ident` and `Match/IdentMatch.cs` are deleted.
  Self-scan 0.
- **Step 4, `no-weak-hash` and `robust-cipher`:** `WeakHashPattern` reports each form in design 4 by symbol, on the
  invocation or creation, so `MD5.Create()` keeps its line and column. `HashAlgorithm.Create` and
  `CryptoConfig.CreateFromName` take the name from `GetConstantValue`, so a named `const` counts. `no-weak-hash` left
  `NameOnlyAllowlist`. `CreatesWeakCipher` dropped `MD5`; the `robust-cipher` good fixture is `Aes.Create()`, and
  both its fixtures gained `using System.Security.Cryptography;`, so the row left `GoodFixtureTemplate.txt` and also
  `FixturesCompile.txt`. Self-scan 0.
- **Step 5, `password-salt`:** `PasswordSaltPattern` finds the `salt` argument through the operation's parameter and
  reports it when `Queries/FixedBytes` holds for it, directly or after one local or `static readonly` field with an
  initializer. Addition to the design: the local or field must not be assigned, have an element assigned, or be passed
  to another call anywhere in the file, so `var salt = new byte[16]; RandomNumberGenerator.Fill(salt);` and a field
  filled in a static constructor are not reported. A UTF-8 literal (`"salt"u8`) counts as constant. The Finding is on
  the salt argument. The `ComputeHash` tests and fixture are replaced. Self-scan 0.
- **Step 6, `no-plaintext-password`, fast hash:** `PlaintextPasswordPattern` reports a call on a `HashAlgorithm`
  type (HMACs included) to `ComputeHash`, `TryComputeHash` or `ComputeHashAsync` whose first argument, or to the
  static `HashData`, `TryHashData` or `HashDataAsync` whose `source` argument, is password-named
  (`Queries/PasswordValues`). Besides `GetBytes`, `+` and interpolation holes, the name test also looks through `??`,
  `?.` and parentheses. The fixture's bad case is `SHA256.HashData` of a password and its good case
  `Rfc2898DeriveBytes.Pbkdf2`; `ReportHashAlgorithmComputeHash` is deleted. Self-scan 0.
- **Step 7, `no-plaintext-password`, storage:** `Queries/EntityTypes` indexes the `T` of every `DbSet<T>` property on a
  source type derived from `DbContext`, once per compilation (`ConditionalWeakTable`); a type counts when it or a base
  type is in the index. `PlaintextPasswordPattern` reads each simple assignment, object initializers included, as an
  `ISimpleAssignmentOperation`, and reports it when the target is a `string` property or field with a password word
  (new `SecretNames.HasPasswordWord`) on an entity instance and the value is password-named. The fixture's bad case
  stores a password in `PasswordHash` on a stub entity; its good case stores `PasswordHasher.HashPassword(...)`. Both
  compile. Self-scan 0.
- **Step 8, result:** `./run .` reports no Findings and exits 0, as expected: none of the new predicates matches
  qlcheck's own code. Tests: 2,041 unit (1,942 before the plan) and 9 architecture. The README's sample message for
  `no-plaintext-password`, plan 05's follow-up and plan 01's list of incomplete rows point here.
  `FixturesCompile.txt` lost `robust-cipher` and `GoodFixtureTemplate.txt` lost `no-async-identifier` and
  `robust-cipher`; nothing was added to either.

## Goal

Six default-on rows report the wrong thing or only part of what their message says. The audit of 2026-11-27 traced them
to follow-ups that earlier plans recorded but never took up:

1. `no-plaintext-password` and `password-salt` run one shared predicate, every `HashAlgorithm.ComputeHash` call
   (plan 05, "Follow-ups"). Every checksum is reported twice, and neither row looks at a password or a salt.
2. `no-trace-write`, `no-weak-hash`, `no-unsafe` and `no-async-identifier` were kept by plan 01 as WORKS but
   incomplete (plan 01, "Risks"; triage rows): each misses part of what its message names.
3. `robust-cipher` reports `MD5.Create()`, which is a hash, so it is reported twice with `no-weak-hash`.

This plan gives each row a predicate that matches its message, by symbol where a type is involved.

Acceptance:
- Each change has red-first tests, and each row's catalog fixture compiles and its guards stay green.
- `no-trace-write`, `no-weak-hash`, `no-unsafe` and `no-async-identifier` leave `NameOnlyAllowlist` in `CatalogTests`.
- `no-async-identifier` and `robust-cipher` leave `Baseline/GoodFixtureTemplate.txt`, which is shrink-only.
- No new fixture is added to `Baseline/FixturesCompile.txt`.
- The self-scan stays at 0 Findings (expected: none of the new predicates matches qlcheck's own code), recorded in
  Progress and in `docs/plans/README.md`.

## Current state

| Row | Class | Row today | Gap |
|---|---|---|---|
| `no-plaintext-password` | Symbol | `SymbolPatterns.NoPlaintextPassword` → `ReportHashAlgorithmComputeHash` (`SymbolPatterns.cs:579`) | Reports every `ComputeHash` on a `HashAlgorithm`. Nothing about passwords; misses static `HashData`; nothing about plaintext storage. |
| `password-salt` | Symbol | `SymbolPatterns.PasswordSalt` → the same predicate (`SymbolPatterns.cs:581`) | Same call, same Findings. Nothing about salts. |
| `no-trace-write` | Symbol | `Row.Invoke("WriteLine", "Trace")` | Syntax text match on the receiver; misses `Trace.Write`, and `System.Diagnostics.Trace.WriteLine` or `using static` calls. |
| `no-weak-hash` | Symbol | `Row.Invoke("Create", "MD5")` | Misses SHA-1, `HashData`/`TryHashData`/`HashDataAsync`, the `*CryptoServiceProvider`/`*Managed`/`*Cng` types, `HashAlgorithm.Create("MD5")`, `IncrementalHash`. |
| `no-unsafe` | Syntax | `Row.Kinds(UnsafeStatement)` | Misses the `unsafe` modifier on types, members and local functions, and `using unsafe` aliases. |
| `no-async-identifier` | Syntax | `Row.Ident("async")` | Misses `await`. Its good fixture is the empty template. |
| `robust-cipher` | Symbol | `StylePatterns.CipherCreate`: `Create` on `DES`, `MD5`, `RC2` by text | `MD5` is a hash; `MD5.Create()` is reported by both rows. Its good fixture is the empty template. |

Today's fixtures for the two password rows are a bare `ComputeHash` on an `MD5` and a `SHA256` parameter, which the new
predicates must not report.

## Design

Shared conventions: types are matched by resolved symbol and full metadata name, never by receiver text, so an
unresolved type is not reported (the plan 14 rule). Findings are located on the same node as today where a row keeps
its shape, so existing ids and suppressions survive (`no-trace-write` on `Trace.WriteLine`, `no-weak-hash` on
`MD5.Create()`, `no-unsafe` on an `unsafe` statement).

### 1. `no-trace-write`

`Row.Handle` over invocations whose method symbol is `Write` or `WriteLine` on `System.Diagnostics.Trace`, every
overload. `WriteIf` and `WriteLineIf` are not reported: they belong to `no-trace-write-line-if` in
`01-placeholders/logging.md`. `Debug.Write*` is not reported (compiled out of release builds).

### 2. `no-unsafe`

Every `UnsafeKeyword` token in the tree: the `unsafe` statement, the modifier on a type, method, property, indexer,
operator, constructor, field, delegate or local function, and `using unsafe` aliases. Each `unsafe` is reported on its
keyword, which is where the `unsafe` statement's Finding already starts, so statement ids do not move. A nested
`unsafe` block inside an `unsafe` member is reported too: each is a separate decision to widen unsafe scope.

### 3. `no-async-identifier`

Identifier tokens whose `ValueText` is `async` or `await`. `ValueText` makes `@await` count too: escaping it still
names a variable `await`. The `async` modifier and the `await` operator are keyword tokens and stay unreported.

### 4. `no-weak-hash`, and `robust-cipher` without MD5

Reported, by symbol in `System.Security.Cryptography`:
- `Create`, `HashData`, `TryHashData` and `HashDataAsync` on `MD5` or `SHA1`, and `Create` on any type derived from
  them;
- `new` of a type derived from `MD5` or `SHA1` (`MD5CryptoServiceProvider`, `SHA1Managed`, `SHA1Cng` and others);
- `HashAlgorithm.Create(name)` and `CryptoConfig.CreateFromName(name)` with a constant `name` that names MD5 or SHA-1
  (`"MD5"`, `"SHA"`, `"SHA1"`, `"SHA-1"`, and the `System.Security.Cryptography.*` full names), compared ignoring case;
- `IncrementalHash.CreateHash(HashAlgorithmName.MD5 | HashAlgorithmName.SHA1)`.

Not reported: `HMACMD5` and `HMACSHA1` (still sound as MACs, and required by protocols such as TOTP), and
`HashAlgorithmName.SHA1` passed to signing or key-derivation APIs (D3).

Whether an MD5 is used for security cannot be read from the code, so every use is reported and the message gives the
dated-suppression route for non-security uses (ETags, cache keys, checksums), as `jwt-strong-signature` does.

`robust-cipher` drops `MD5` from `CreatesWeakCipher` and keeps `DES` and `RC2`. Its good fixture becomes
`Aes.Create()`, so its line leaves `GoodFixtureTemplate.txt`.

### 5. `password-salt`: a constant salt in a key derivation

The `salt` argument of a password key derivation, found by parameter name through the method symbol (so named and
reordered arguments work):
- `new Rfc2898DeriveBytes(password, salt, ...)` and `Rfc2898DeriveBytes.Pbkdf2(password, salt, ...)`;
- `Microsoft.AspNetCore.Cryptography.KeyDerivation.KeyDerivation.Pbkdf2(password, salt, ...)`.

The salt is constant when it is, after one step through a local, a `const` or a `static readonly` field with an
initializer:
- an array creation or collection expression whose elements are all constants;
- `new byte[n]` with no initializer (all zeros);
- `Encoding.X.GetBytes(c)`, `Convert.FromBase64String(c)` or `Convert.FromHexString(c)` with a constant `c`;
- a constant string, for the overloads that take one.

A salt from a parameter, a field without such an initializer, or a call such as `RandomNumberGenerator.GetBytes(16)`
is not reported. The `Rfc2898DeriveBytes(password, saltSize)` overloads generate a random salt and are never reported.

### 6. `no-plaintext-password`: fast hashes and plaintext storage

Two shapes, one row. A value is **password-named** when its name classifies as `SecretNameKind.Password` through the
existing `Secrets.SecretNames.Classify` (`password`, `pwd`, `passphrase`, `credential`, ...; `PasswordHash`,
`PasswordPolicy` and other "about a password" names do not count). The name is read from an identifier, the last name
of a member access, or a parameter, local, field or property symbol. The value is looked through
`Encoding.X.GetBytes(v)`, `string` concatenation and interpolation holes: one password-named part is enough.

**a. Fast hash.** The input of a fast hash is password-named:
- `ComputeHash`, `TryComputeHash` and `ComputeHashAsync` on a receiver derived from
  `System.Security.Cryptography.HashAlgorithm` (HMACs included: a peppered fast hash is still fast);
- static `HashData`, `TryHashData` and `HashDataAsync` on `MD5`, `SHA1`, `SHA256`, `SHA384`, `SHA512`, the `SHA3_*`
  types and the `HMAC*` types.

Reported on the invocation.

**b. Plaintext storage.** A password-named value is assigned, by `=` or in an object initializer, to a `string`
property or field of an **EF Core entity type** whose name has a password word (`Password`, `PasswordHash`, `Pwd`,
...: the word test of `SecretNames`, without the "about a password" exclusion, since `PasswordHash` holding a raw
password is the bug). An entity type is a `T` of a `Microsoft.EntityFrameworkCore.DbSet<T>` property declared on a type
derived from `Microsoft.EntityFrameworkCore.DbContext`, anywhere in the compilation. The set is built once per
compilation, cached in a `ConditionalWeakTable<Compilation, ...>` like `Queries/ConstantUsage`.

Not storage (D1): DTOs and request models, options classes, connection-string builders and other types that are not
entities, which hold a plaintext password by design. Raw ADO.NET or Dapper parameters are not followed either.

Reported on the assignment.

### Messages

| Row | New message |
|---|---|
| `no-plaintext-password` | Do not store a password as plaintext or as a fast hash (SHA-256, MD5, HMAC). Hash it with `PasswordHasher<TUser>` from ASP.NET Core Identity, or with `Rfc2898DeriveBytes.Pbkdf2` using SHA-256, at least 600,000 iterations and a random 16-byte salt stored with the hash. Passwords already stored need rehashing, for example at each user's next sign-in: tell the user, because that needs a migration. |
| `password-salt` | Do not derive a password hash from a fixed salt. Generate a new random salt for each password with `RandomNumberGenerator.GetBytes(16)` and store it with the hash. Hashes already stored with the fixed salt stay weak until rehashed: tell the user. |
| `no-trace-write` | `Trace.Write` and `Trace.WriteLine` should not be used. Log through `ILogger` or a `TraceSource` instead. |
| `no-weak-hash` | MD5 and SHA-1 are broken for security use. Use SHA-256 or stronger, for example `SHA256.HashData`. If this hash is not used for security (a checksum, ETag or cache key), tell the user; once they confirm, add `// qlcheck-ignore: no-weak-hash checked-on:<YYYY-MM-DD>` on this line or the line above. |
| `no-unsafe` | Unsafe code should not be used. Use `Span<T>`, `Memory<T>` or `MemoryMarshal` instead of pointers. |
| `no-async-identifier` | Unchanged. |
| `robust-cipher` | Unchanged. |

The 600,000 iterations follow OWASP's 2023 Password Storage Cheat Sheet for PBKDF2-HMAC-SHA256.

## Implementation steps (one commit each, test-first)

1. **`no-trace-write`.** Red in `SymbolPatternsTests`: `Trace.Write("x")`, `System.Diagnostics.Trace.WriteLine("x")`
   and a `using static System.Diagnostics.Trace;` `WriteLine("x")` are reported; `Debug.WriteLine`,
   `Trace.WriteLineIf` and a user type named `Trace` are not. Green: `Row.Handle` with the symbol test; the message;
   the row leaves `NameOnlyAllowlist`. The fixture's good case stays `Trace.Flush()`.
2. **`no-unsafe`.** Red in `StylePatternsTests` (or a new `UnsafePatternTests`): an `unsafe` method, class, field,
   local function and `using unsafe` alias are reported; an `unsafe` statement is still reported at the same line and
   column; a nested block in an `unsafe` method gives two Findings. Green: the token walk; the message; leaves the
   allowlist.
3. **`no-async-identifier`.** Red: `int await = 1;` in a non-async method, `@await` and `@async` are reported; an
   `async` method that awaits is not. Green: the `ValueText` test over both names; leaves the allowlist. The good
   fixture becomes `async Task M() { await Task.Yield(); }`, and the row leaves `GoodFixtureTemplate.txt`.
4. **`no-weak-hash` and `robust-cipher`.** Red: each reported form in design 4; `HMACSHA1`, `SHA256.Create()`, a
   user type named `MD5`, and `HashAlgorithm.Create("SHA256")` are not; `MD5.Create()` gives no `robust-cipher`
   Finding. Green: the handler, the message, leaves the allowlist; `CreatesWeakCipher` drops `MD5`; the
   `robust-cipher` good fixture becomes `Aes.Create()` and leaves `GoodFixtureTemplate.txt`.
5. **`password-salt`.** Red: each constant form in design 5 is reported, through a local and through a
   `static readonly` field; a salt from `RandomNumberGenerator.GetBytes(16)`, from a parameter, the `saltSize`
   overload and a named `salt:` argument out of order are handled as designed. Replace the two `PasswordSalt` tests
   and the fixture (bad: `Rfc2898DeriveBytes.Pbkdf2(password, new byte[16], 600000, HashAlgorithmName.SHA256, 32)`;
   good: the same with `RandomNumberGenerator.GetBytes(16)`). Green: `PasswordSalt` gets its own predicate.
6. **`no-plaintext-password`, fast hash.** Red: `SHA256.HashData(Encoding.UTF8.GetBytes(password))`,
   `sha.ComputeHash(Encoding.UTF8.GetBytes(user.Password + salt))` and `HMACSHA256.HashData(key, pwdBytes)` are
   reported; `SHA256.HashData(fileBytes)` and a hash of `passwordPolicy` are not. Replace the two
   `NoPlaintextPassword` tests. Green: shape (a); `ReportHashAlgorithmComputeHash` is deleted.
7. **`no-plaintext-password`, plaintext storage.** Red, with stub `DbContext`/`DbSet<T>` types in the
   `Microsoft.EntityFrameworkCore` namespace: `user.Password = password;`, `new User { PasswordHash = request.Password }`
   on an entity are reported; the same assignment to a DTO, to an options class and to a
   `SqlConnectionStringBuilder.Password` is not; `user.PasswordHash = hasher.HashPassword(user, password)` is not.
   Green: the entity index and shape (b). The fixture: bad = the storage case on a stub entity, good = the
   `PasswordHasher` assignment; both compile.
8. **Self-scan and docs.** Run `./run .`, record the count in Progress and in `docs/plans/README.md`; update the
   catalog fixtures' notes and `docs/plans/05-secrets.md`'s follow-up line to point here; mark the plan done.

## Files touched

- `src/Qlcheck/Languages/CSharp/Catalog`: `SymbolEngine.cs`, `SyntaxEngine.cs`, `SymbolPatterns.cs` (or a new
  `PasswordPatterns.cs` and `WeakHashPattern.cs` if `SymbolPatterns.cs` would pass the `file-length` limit),
  `StylePatterns.cs` (`CreatesWeakCipher`, the `unsafe` and identifier walks), a new `Queries/EntityTypes.cs`,
  `checks.json`
- `tests/Qlcheck.Tests/Catalog`: `SymbolPatternsTests.cs`, `StylePatternsTests.cs` (or new per-pattern test files),
  `CatalogTests.cs` (`NameOnlyAllowlist`), `fixtures.json`, `Baseline/GoodFixtureTemplate.txt`
- Docs: this plan, `docs/plans/README.md`, `docs/plans/05-secrets.md`

`Secrets/SecretNames.cs` is reused as it is; storage needs only its password-word test, which may need a small public
helper (`HasPasswordWord`).

## ADR needed?

No. These change what six existing rows match; none changes how Checks are found, run or configured. The entity index
follows the per-compilation cache that `Queries/ConstantUsage` already uses.

## Risks

- **Password names are a heuristic.** A password held in a variable named `input` or `value` is missed; a hash of
  something named `credentialId` is reported. `SecretNames` already carries plan 05's exclusions, and a wrong Finding
  takes a dated suppression.
- **Storage covers EF Core entities only.** Plaintext written through raw SQL, Dapper, a document store or a file is
  missed (D1). The entity set needs `DbSet<T>` properties; models registered only through `modelBuilder.Entity<T>()`
  are missed.
- **`no-weak-hash` reports non-security MD5.** ETags and cache keys get a Finding the user has to suppress once. The
  message says how (D3).
- **Two Findings on one call.** `MD5.HashData(passwordBytes)` is reported by `no-weak-hash` and
  `no-plaintext-password`. They describe different problems, and fixing the password one removes both.
- **New Findings on existing code.** `no-unsafe` and `no-weak-hash` report more than before; the two password rows
  report far less. Suppressions of old password Findings on `ComputeHash` calls become unused.

## Effort

About 3 days: steps 1-3 half a day together, `no-weak-hash` half a day, `password-salt` half a day, the fast-hash shape
half a day, the entity index and storage shape a day, self-scan and docs an hour.

## Decisions (resolved)

- **D1. `no-plaintext-password` reports both a fast hash of a password-named value and plaintext storage** (user,
  2026-11-29). Storage is scoped to string members with a password word on EF Core entity types (`DbSet<T>` on a
  `DbContext`), so DTOs, options and connection-string builders, which hold plaintext by design, are not reported.
- **D2. `password-salt` reports a constant salt passed to a password key derivation** (`Rfc2898DeriveBytes`,
  `KeyDerivation.Pbkdf2`), not a fast hash with no salt, which `no-plaintext-password` already reports.
- **D3. `no-weak-hash` covers MD5 and SHA-1 hashing by symbol, not `HMACMD5`/`HMACSHA1`,** and reports every use,
  with dated-suppression advice for checksums and cache keys rather than guessing intent from names.
- **D4. `robust-cipher` drops MD5,** so `MD5.Create()` is reported once, by `no-weak-hash`.
- **D5. `no-trace-write` leaves `WriteIf`/`WriteLineIf` to `no-trace-write-line-if`** in
  `01-placeholders/logging.md`. Replaced by [plan 26](26-revive-logging.md): `no-trace-write-line-if` was merged into
  `no-trace-write`, which now reports `WriteIf` and `WriteLineIf` too.
- **D6. `no-async-identifier` counts escaped names** (`@await`, `@async`) through `ValueText`.
