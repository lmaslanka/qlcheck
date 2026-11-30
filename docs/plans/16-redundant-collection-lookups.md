# Plan 16: redundant collection lookups

Status: Done 2026-11-29 (agreed 2026-11-29) · Depends on: 15

## Progress

- **Step 1, `LookupGuards`** (2026-11-29): `Queries/LookupGuards.Read` returns a `LookupGuard` (call, receiver, item,
  negated, on a dictionary) for `Contains` on an `ICollection<T>` and `ContainsKey` on either dictionary interface;
  extension methods (`Enumerable.Contains`) are excluded by symbol. `IsStable` and `Same` implement the shared rule.
  Plan 07's `WrittenBetween` moved to `LocalFacts.WrittenBetween`, takes any symbol, and now also counts `++`/`--`.
  Self-scan 0.
- **Step 2, `redundant-contains-guard`:** `RedundantContainsGuardPattern` reports each table shape on the `if`, with
  the call (or the built `TryAdd`) as replacement when the branch holds nothing else, and an `if (call)` detail when it
  does. `TryAdd` is offered only when `LookupSymbols` finds a two-parameter `TryAdd` on the receiver, extensions
  included, and the value is stable. Catalog 327, enabled 326. Self-scan 0 (`ArchitectureFiles.cs:42` computes its
  value with a call, so D2 leaves it alone).
- **Step 3, `double-dictionary-lookup`:** `DoubleDictionaryLookupPattern` walks each region in source order and
  reports when a read of `d[k]` comes before any write. A write is an assignment or `++`/`--` of `d[k]` or of a
  variable the dictionary or key is read from, a `ref`/`out` argument of one, the dictionary passed to a call, or a
  call on it other than `ContainsKey`, `ContainsValue`, `TryGetValue`, `GetValueOrDefault` or `Contains`. An `if`
  whose then-branch exits is a guard clause only when negated; `if (d.ContainsKey(k)) return d[k];` reads in the
  branch. `GetValueOrDefault` is advised only for `guard ? d[k] : stable` when the receiver has it. Catalog 328,
  enabled 327. Self-scan 0.
- **Step 4, result:** `./run .` reports no Findings and exits 0. Tests: 2,122 unit (2,041 before the plan) and 9
  architecture. README: 332 checks, Symbol 103, a `double-dictionary-lookup` sample row. `ideas.md` marks both ideas
  done.

## Goal

Two new Checks for code that asks a collection the same question twice, which agents write constantly
(`ideas.md`, "Strongest candidates", suggested order 1):

1. **`redundant-contains-guard`**: a `Contains`/`ContainsKey` test that only guards an `Add` or `Remove` that already
   handles both cases: `if (!set.Contains(x)) set.Add(x);`, `if (list.Contains(x)) list.Remove(x);`,
   `if (d.ContainsKey(k)) d.Remove(k);`, `if (!d.ContainsKey(k)) d.Add(k, v);`.
2. **`double-dictionary-lookup`**: a `ContainsKey` test followed by an indexer read of the same key:
   `if (d.ContainsKey(k)) v = d[k];`, where one `TryGetValue` does both.

Both are type-resolved, so a user type that merely has `Contains` and `Add` methods is not reported, and both avoid
suggesting a fix that changes behaviour.

Acceptance:
- Red-first tests for every reported and every skipped shape below; both rows have compiling bad and good fixtures.
- `CatalogCount`, `EnabledCatalogCount`, the `--stats` pin and the README counts grow by two (Symbol class).
- The self-scan stays at 0 Findings, or each new Finding is fixed in the step that adds the row.

## Current state

- No Check looks at `Contains` before `Add`/`Remove` or `ContainsKey` before an indexer. `prefer-contains` and
  `prefer-exists` are about `Any`, `simplify-linq` about `Where(...).First()`.
- Plan 07's `RedundantNullCheckPattern.WrittenBetween` already answers "is this local written between two points in
  source order", which the guard-clause form of design 2 needs; it moves to a shared query.
- qlcheck's own code has eight `ContainsKey` calls. Under this design none is reported:
  `ArchitectureFiles.cs:42` (`if (!files.ContainsKey(b)) files[b] = Read(b);`) computes its value with a call, so a
  `TryAdd` would read the file even when the key is there (design 1, the value rule); `ConfigLanguage.cs:55` is a
  query expression (`where d.ContainsKey(id) select d[id]`), out of scope (D4).

## Design

### Shared: the guard (`Queries/LookupGuards.cs`)

A **guard** is a condition that is, after parentheses, `recv.Contains(arg)`, `recv.ContainsKey(arg)` or its negation
with `!`. The call is resolved by symbol:
- `Contains` on a receiver implementing `System.Collections.Generic.ICollection`1` (`List<T>`, `HashSet<T>`,
  `SortedSet<T>`, `LinkedList<T>`, `Collection<T>`, ...) whose resolved method takes one `T`;
- `ContainsKey` on a receiver implementing `IDictionary`2` or `IReadOnlyDictionary`2`.

`Enumerable.Contains` (a LINQ extension) is not a guard: its receiver may be lazy.

Two uses match the guard when their receiver and argument are syntactically equivalent
(`SyntaxFactory.AreEquivalent`) and **stable**: built only from identifiers, `this`, member accesses and literals. A
call, `await`, `++`, assignment or element access anywhere in them disqualifies the pair, since evaluating it twice may
give two answers.

### 1. `redundant-contains-guard`

An `if` with no `else`, whose condition is a guard and whose then-branch **starts** with an expression statement that
discards the result of one of:

| Guard | Call | Requires | Fix |
|---|---|---|---|
| `!s.Contains(x)` | `s.Add(x)` | `s` implements `ISet`1`; the resolved `Add` returns `bool` | `s.Add(x);`, or `if (s.Add(x)) { rest }` |
| `c.Contains(x)` | `c.Remove(x)` | `c` implements `ICollection`1`; the resolved `Remove` returns `bool` | `c.Remove(x);`, or `if (c.Remove(x)) { rest }` |
| `d.ContainsKey(k)` | `d.Remove(k)` | the resolved `Remove` takes the key and returns `bool` | `d.Remove(k);`, or `if (d.Remove(k)) { rest }` |
| `!d.ContainsKey(k)` | `d.Add(k, v)` or `d[k] = v` | a `TryAdd(k, v)` is callable on `d` (instance, or `CollectionExtensions.TryAdd` on `IDictionary<K,V>`); `v` is stable (D2) | `d.TryAdd(k, v);` |

The `bool` return rules out immutable collections, whose `Add`/`Remove` return a new collection, and `List<T>.Add`,
which returns `void` because a list accepts duplicates (so `if (!list.Contains(x)) list.Add(x);` is correct code and is
not reported).

The Finding is on the `if` statement. When the then-branch is only the call, it carries a replacement: the call as a
statement. Otherwise the message names the `if (s.Add(x))` form and there is no replacement.

### 2. `double-dictionary-lookup`

A `ContainsKey` guard on a dictionary, then an indexer **read** `d[k]` of the same receiver and key (not an assignment
target, not `d[k]++` or a compound assignment) in one of these positions:
- the then-branch of an `if` whose condition is the guard;
- the right operand of `guard && ...`;
- the true arm of `guard ? d[k] : fallback`;
- after a guard clause: `if (!d.ContainsKey(k)) { return; | throw ...; | continue; | break; }`, then the read in a
  later statement of the same block.

Between the guard and the read, in source order, nothing may write the dictionary (`Add`, `Remove`, `Clear`,
`TryAdd`, an indexer assignment, passing it by `ref`/`out` or as an argument to another call) or the key's variables.
One Finding per guard, on the `ContainsKey` call, however many reads follow.

The message gives the matching fix: `if (d.TryGetValue(k, out var value))` for the `if` and guard-clause forms,
`d.TryGetValue(k, out var value) && ...` for `&&`, and `d.GetValueOrDefault(k, fallback)` for `?:` when the fallback is
stable (else `TryGetValue`). No replacement: the reads must be renamed by hand.

### Messages

| Row | Message |
|---|---|
| `redundant-contains-guard` | Do not test `Contains` before `Add` or `Remove`: they already handle both cases and return whether they changed the collection. Use the call's result instead (`if (set.Add(item))`), or `TryAdd` for a dictionary. |
| `double-dictionary-lookup` | This looks the key up twice. Look it up once with `TryGetValue` (`if (map.TryGetValue(key, out var value))`), or `GetValueOrDefault(key, fallback)`. |

## Implementation steps (one commit each, test-first)

1. **`LookupGuards`.** Red, `tests/Qlcheck.Tests/Catalog/Queries/LookupGuardsTests.cs`: each guard form is recognised
   on `List`, `HashSet`, `Dictionary`, `IReadOnlyDictionary` and `ConcurrentDictionary`; `Enumerable.Contains` and a
   user type with a `Contains` method are not; stable and unstable receivers and keys (`GetKey()`, `a[i]`, `i++`)
   pair as designed. Move plan 07's `WrittenBetween` into the query (or `Queries/LocalFacts.cs`) and keep
   `RedundantNullCheckPatternTests` green.
2. **`redundant-contains-guard`.** Red, `RedundantContainsGuardPatternTests`: each table row is reported, with the
   replacement when the branch is only the call; `List.Add` after `!Contains`, an `ImmutableHashSet.Add`, an `if` with
   `else`, a branch that does not start with the call, a `TryAdd` value that calls a method
   (`files[b] = Read(b)`), and a user type named `HashSet` are not. Green: the pattern, row in `SymbolEngine`,
   `checks.json`, fixture (bad: `if (!seen.Contains(id)) seen.Add(id);` on a `HashSet<int>`; good: the `List<int>`
   form), counts +1.
3. **`double-dictionary-lookup`.** Red, `DoubleDictionaryLookupPatternTests`: each position is reported once, also
   with two reads; a write to the dictionary or key between guard and read, a `d[k] = v` or `d[k]++` in the branch, a
   different key, an unstable key, and a read in an `else` are not. Green: the pattern, row, message, fixture (bad:
   `if (prices.ContainsKey(sku)) total += prices[sku];`; good: the `TryGetValue` form), counts +1.
4. **Self-scan and docs.** `./run .`; fix or explain each Finding; README counts (Symbol +2) and a sample row; mark
   the plan done; point `ideas.md` at it.

## Files touched

- New: `Catalog/Queries/LookupGuards.cs`, `Catalog/RedundantContainsGuardPattern.cs`,
  `Catalog/DoubleDictionaryLookupPattern.cs`, and their tests.
- Changed: `SymbolEngine.cs`, `checks.json`, `RedundantNullCheckPattern.cs` (shared `WrittenBetween`),
  `fixtures.json`, `CatalogTests.cs`, `QlcheckAppTests.cs`, `README.md`, `ideas.md`, `docs/plans/README.md`.

## ADR needed?

No. Two rows built from a query, like plan 07.

## Risks

- **User collections that break the contract.** A custom `ICollection<T>.Remove` that throws when the item is absent
  makes the fix wrong. Rare; the type check already excludes anything that is not an `ICollection<T>`.
- **Concurrent dictionaries.** `ContainsKey` then `d[k] = v` on a `ConcurrentDictionary` is also a race; `TryAdd`
  fixes both, so reporting it is right, but the message does not say "race".
- **Source-order writes** are an approximation of flow (as in plan 07): a write in an earlier branch of a loop body
  can be missed in theory. It errs toward silence for the guard-clause form, which only looks forward in one block.

## Effort

About 1.5 days: the guard query ½ day, each Check ½ day, self-scan and docs an hour.

## Decisions (resolved)

- **D1. Two Checks** (user, 2026-11-29): `redundant-contains-guard` and `double-dictionary-lookup`. The fixes differ
  (drop the guard vs. merge two lookups into `TryGetValue`), so separate messages are clearer.
- **D2. `!ContainsKey` + `Add`/assign reports only a stable value** (user, 2026-11-29): `TryAdd(k, Compute())` would
  compute even when the key exists, so a computed value is not reported.
- **D3. A guard followed by more statements is reported** (user, 2026-11-29), with the `if (s.Add(x)) { n++; }`
  advice and no replacement.
- **D4. LINQ query syntax is out of scope** (user, 2026-11-29); the query form needs its own matcher.
- **D5. Default-on, test files included** (user, 2026-11-29).
