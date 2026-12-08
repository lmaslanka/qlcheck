# Plan 25: LINQ and collections, the revivals

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 24b (previous in the revival chain); reuses plan 19's emptiness-test shape
(`RedundantEmptyGuardPattern`) and plan 18's EF Core stubs

## Progress

- **Step 1, `LinqCalls` and `SizeComparisons`:** `Queries/LinqCalls.cs` (`Resolve` → `LinqCall(Method, Owner)`, the
  declared method from `ReducedFrom`, owners `Enumerable`/`Queryable`/`EntityFramework`; `IsIndexed` reads the delegate,
  through `Expression<>`). The size query is named `SizeComparisons` (record `SizeTest`, enum `SizeTestKind`), not
  `SizeTests`: qlcheck's `test-has-case` takes a class named `...Tests` for a test class. `RedundantEmptyGuardPattern`
  reads its `NotEmpty` side and uses `Shapes.Unwrapped`. `EfCoreStubs` gained `CountAsync`, `LongCountAsync` and
  `AnyAsync` here (step 5 needs them; the `LinqCalls` test does now). Self-scan 0.
- **Step 2, `no-obsolete-base-type`:** `ObsoleteBaseTypePattern` (Symbol) maps the first base-list type of a class,
  by qualified name, to its detail. Self-scan 0.
- **Step 3, `prefer-generic`:** `PreferGenericPattern` (Symbol) reports every outermost name in a declared type
  (fields, events, properties, indexers, parameters, return types) and every creation that resolves to one of the six
  types; members that override or implement (methods, properties, events only: a primary constructor's parameter
  list belongs to its type) are skipped, and a field or property initializer creating its own declared type is left
  to the declared type. A first run of the self-scan crashed on a top-level record's primary constructor
  (`ImplementsInterface` on a type); fixed with a test. The self-scan now also checks that the JSON was written.
  Self-scan 0.
- **Step 4, `collection-size-compare`:** `SizeComparePattern` (Symbol) reports an `AlwaysTrue`/`AlwaysFalse`
  `SizeComparisons` read whose size side is a `LinqCalls` `Count`/`LongCount`, or a `Count`/`Length`/`LongLength`
  property declared on `string`, `Array`, a span or a type that is a collection by `Symbols.Is`. Self-scan 0.
- **Step 5, `prefer-any`:** `PreferAnyPattern` (Symbol) reads an `Empty`/`NotEmpty` `SizeComparisons` size side
  that is a `LinqCalls` `Count`/`LongCount` (`Enumerable`, `Queryable`) or an awaited EF `CountAsync`/`LongCountAsync`
  (D3); a predicate-less call on a receiver with an instance `Count`/`Length` property (its type, bases or interfaces)
  is skipped (D4). Replacement renames the call to `Any`/`AnyAsync`, keeping receiver and arguments, with `!` for
  `Empty`. Self-scan 0.
- **Step 6, `filter-before-sort`:** `FilterBeforeSortPattern` (Symbol) reports a non-indexed `Enumerable.Where`
  whose receiver ends in a run of `Enumerable` ordering calls, on the `Where` name, with the run's first ordering in
  the detail. Self-scan 0.
- **Step 7, `single-orderby`:** `SingleOrderByPattern` (Symbol) walks an ordering call's receiver back through
  non-indexed `Where`/`Select` and `ThenBy`/`ThenByDescending` (any `LinqCalls` owner) to an earlier ordering;
  reported on the later name with "Today this sorts like `Later(...).ThenBy(...)`" (`ThenByDescending` when the
  earlier one is descending). Self-scan 0.
- **Step 8, `no-collection-copy-property`:** `CopyPropertyPattern` (Symbol) reads a property's returned expression
  (expression body, `get =>`, or a single-`return` `get` block), through parentheses and casts: an `Enumerable`
  `ToArray`/`ToList`, `List<T>.ToArray`/`ToList`, `Array.Clone`, or a one-argument `List`/`HashSet`/`Dictionary`
  creation from an `IEnumerable`. The self-scan found the 2 D2 predicted (`CatalogWalker.ImplementedIds` and the
  `CheckDiscoveryTests` stub's `Checks`); both now compute their list once. Self-scan 0.
- **Step 9, `prefer-linked-list-ends`:** `LinkedListEndsPattern` (Symbol) reports a one-parameter `Enumerable`
  `First`/`Last` whose source (extension receiver or static first argument) is a `LinkedList<T>`; the replacement
  adds `!` when `GetNullableContext(...).WarningsEnabled()` at the call (D14). Self-scan 0.
- **Step 10, `generic-collection`:** `GenericCollectionPattern` (Symbol) judges classes, structs and interfaces
  visible outside the assembly by `INamedTypeSymbol.Interfaces` (declared only, D12): one that is or extends
  `IEnumerable` while `AllInterfaces` has no `IEnumerable<T>`; reported once, on the first declaration's identifier.
  Self-scan 0.
- **Step 11, `no-array-for-params`:** `ArrayForParamsPattern` (Symbol) reads each `ArgumentSyntax` as an
  `IArgumentOperation` with `ArgumentKind.Explicit` and a `params` parameter. A lone element is skipped when it is a
  `null`/`default` literal (a target-typed `default` in `new object[] { default }` has type `object`, so the literal is
  matched by syntax), has no type, or converts implicitly to the parameter type. The 5 spread calls in `src` are not
  reported. Self-scan 0.
- **Step 12, `no-array-covariance`:** `ArrayCovariancePattern` (Symbol) visits every `ExpressionSyntax` but
  `ArrayTypeSyntax`. A `new[] { names }` is a `string[][]` converted as a whole, so an element conversion needs an
  explicitly typed `new object[][] { names }`; the test says so. Self-scan 0.
- **Step 13, `readonly-collection-property`:** `Queries/DataTypes.cs` (`IsData`: a record, or only implicitly
  declared members, constructors, constants, nested types and auto-properties, read from every declaring syntax) with
  `DataTypesTests`. `ReadonlyCollectionPropertyPattern` (Symbol) visits `set` accessors; an interface implementation is
  found by `FindImplementationForInterfaceMember` over same-named interface members. The tests' helper interface and
  abstract base are data types, so they are not reported themselves. Self-scan 0.
- **Step 14, self-scan and docs:** self-scan 0; the only Findings the new rows raised on qlcheck were step 8's 2,
  fixed there. README 392 checks (Symbol 155); the 12 headings in `01-placeholders/linq-collections.md` marked; plans
  index row. Plan done.

## Goal

Revive the 12 Checks the revival review kept from `01-placeholders/linq-collections.md` (review #1-6, 9, 11, 13, 15-17).
Each was a name-only placeholder that plan 01 removed; each comes back as a predicate on resolved symbols. They cover
LINQ that does more work than it says (`prefer-any`, `filter-before-sort`, `single-orderby`, `prefer-linked-list-ends`,
and `collection-size-compare`, a size test that is always true or false), arrays that surprise the caller
(`no-array-covariance`, `no-array-for-params`, `no-collection-copy-property`), and collection types from before
generics or open to replacement (`generic-collection`, `no-obsolete-base-type`, `prefer-generic`,
`readonly-collection-property`).

```csharp
if (orders.Count() > 0) { Ship(); }                       // prefer-any: use orders.Any()
var r = users.OrderBy(u => u.Name).Where(u => u.Active);  // filter-before-sort: Where first
object[] items = new string[3];                           // no-array-covariance: items[0] = 1 throws
public List<string> Tags { get; set; }                    // readonly-collection-property (in a class with behaviour)
```

Acceptance:
- Red-first tests for each reported and skipped shape below; compiling bad and good fixtures for all 12 rows (G1), every
  row a `Row.Handle` (G2), no empty-template good fixture (G3).
- Counts +12 (Symbol class +12, with D1).
- Self-scan recorded, expected 2 before the fix (both `no-collection-copy-property`, D2), 0 after; real Findings fixed
  in the step that adds their row.

## Current state

- **Out of this plan** (review): `no-empty-collection-access` is Deferred (#7, until the flow engine has reaching
  definitions); `no-multidimensional-array` (#8), `no-public-multidimensional` (#10), `prefer-find` (#12) and
  `prefer-index` (#14) are Dropped; `redundant-to-array` was revived by plan 19; `prefer-first-not-or-default` was
  already "not worth reviving" in the theme file.
- **All 12 ids are free:** none is in `Catalog/checks.json`, `tests/Qlcheck.Tests/Catalog/fixtures.json` or any row.
  Counts today: `CatalogCount` 341 and `EnabledCatalogCount` 340 (`tests/Qlcheck.Tests/Catalog/CatalogTests.cs:12,14`),
  `Checks run 344` (`tests/Qlcheck.Tests/QlcheckAppTests.cs:204`); README 345, Symbol 116 (after plan 21).
- **Engine classes.** Rows live in `Catalog/SyntaxEngine.cs` and `Catalog/SymbolEngine.cs` and are labelled by
  `CheckClass` (`Catalog/CheckClass.cs`). Some Syntax-class rows already read the model (`simplify-linq`,
  `prefer-contains`, `prefer-exists`, `SyntaxEngine.cs:131,132,155`), but the README describes Syntax as "pure syntax
  tree shape" (`README.md:191`), so every row here, which resolves symbols, is Symbol class.
- **No shared LINQ query.** Five patterns each resolve "is this call `Enumerable`/`Queryable`" privately:
  `SimplifyLinqPattern.cs:22`, `CollectionMethodPattern.cs:77`, `RedundantEmptyGuardPattern.cs:148`,
  `RedundantToArrayPattern.cs:25`, `Dataflow/TaintModel.cs:107`. Only `Queries/Lookups.cs:18-21` knows EF Core's
  `EntityFrameworkQueryableExtensions` (the `...Async` forms). Step 1 adds `Queries/LinqCalls.cs` for the new rows.
- **The comparison shape exists, privately.** `RedundantEmptyGuardPattern.CountSide` (`:120`) reads `c > 0`, `c != 0`,
  `c >= 1` and their mirrors; `IsCount` (`:143`) takes a `Count`/`Length` property or a no-argument
  `Enumerable.Count()`. `prefer-any` needs the "empty" forms too and `collection-size-compare` the "always" forms, so
  step 1 moves it to `Queries/SizeTests.cs` and plan 19's row uses it.
- **Helpers to reuse:** `Symbols.Is`/`QualifiedName` (`Queries/Symbols.cs:65,78`) match types by metadata name;
  `IsVisibleOutsideAssembly` (`:93`, plan 08); `ImplementsInterface` (`:115`). `GeneratedFiles.IsGenerated`
  (`GeneratedFiles.cs:14`) is used by one catalog row (`NullForgivingNeedsNullablePattern.cs:18`); `ctx.IsTestFile`
  (`WalkContext.cs:31`); a lazy compile-error test (`RedundantCastPattern.cs:22`). EF Core test stubs
  (`tests/Qlcheck.Tests/Catalog/EfCoreStubs.cs`) have `FirstAsync` and friends, not `CountAsync`/`AnyAsync`.
- **No "data class" notion exists.** The only auto-property test is private (`StaticCandidatePattern.cs:43-54`);
  `PlaintextPasswordPattern.cs:15` mentions DTOs only in a comment. `readonly-collection-property` adds
  `Queries/DataTypes.cs`.

### Live Checks these touch

| New Check | Live Check | Overlap |
|---|---|---|
| `prefer-any` | `simplify-linq` (`SimplifyLinqPattern.cs:48`) | `xs.Where(p).Count() > 0`: both report; either fix leads to `xs.Any(p)` (D6) |
| `prefer-any` | `prefer-exists` (`CollectionMethodPattern.cs:36`) | `list.Count(p) > 0` → `list.Any(p)` → `prefer-exists` asks for `Exists(p)` (D5) |
| `prefer-any` | `redundant-empty-guard` (plan 19) | `if (xs.Count() > 0) foreach (... in xs)`: both report; dropping the guard clears both (D6) |
| `prefer-any` | `redundant-to-array` (plan 19) | `q.ToList().Count(p) > 0`: `Any` is one of its terminals, so it still reports after the fix |
| `filter-before-sort` | `simplify-linq` | `xs.OrderBy(k).Where(p).First()`: each fix clears the other's Finding (D6) |
| `readonly-collection-property` | `no-list-in-public-api` (`Patterns.cs:154`) | `public List<T> X { get; set; }` in a behaviour class gets both (D6) |
| `no-collection-copy-property` | `no-list-in-public-api` | `public List<T> X => _x.ToList();` gets both (D6) |
| `no-obsolete-base-type` | `no-general-exception` (`ExceptionPatterns.cs:22`) | none: that row reports `throw new Exception`, not a base type |

The lookup Checks of plans 18 and 20 take `First`/`Single`/`Last` with a criterion; `prefer-linked-list-ends` takes
`First()`/`Last()` with none, so they do not meet. `prefer-find` (the conflict the review cited) stays dropped.

### Theme-file claims that are now wrong

- `no-collection-copy-property` is listed as Syntax engine; telling `Enumerable.ToList()` from a user `ToList()` needs
  the model, and name-only matching is what plan 01 removed (D1).
- `prefer-generic`'s matcher ("containing namespace is exactly `System.Collections`") contradicts its own list: it would
  also take `IEnumerable`, `IComparer`, `IEqualityComparer` and `BitArray`, which have no generic replacement or are
  fine (D11).
- `single-orderby` says the second `OrderBy` discards the first. That holds for a SQL provider, not for `Enumerable`:
  `Enumerable.OrderBy` is a stable sort, so `xs.OrderBy(a).OrderBy(b)` sorts by `b` with `a` breaking ties, the same as
  `xs.OrderBy(b).ThenBy(a)`. The write-up's fix, `OrderBy(a).ThenBy(b)`, changes the result (D7).
- `no-array-for-params`: on .NET 9+ `string.Join(sep, [.. xs, y])` binds to `params ReadOnlySpan<string?>` in normal
  form, and a spread cannot be written as separate arguments. A scratch compilation of `src/Qlcheck` finds 5 such calls
  (`TanglePattern.cs:38`, `SdkGenerators.cs:56`, `StaticCandidatePattern.cs:52`, `JsonSettingsReader.cs:112`,
  `YamlReader.cs:195`), all with spreads (D10).

## Design

Shared rules for all 12 rows: calls and types are resolved by symbol (`ReducedFrom` for extension calls); a call or type
that does not bind gives no Finding. Generated code is skipped (D13). Test files are included, as for plan 19's rows.
`no-array-covariance` and `no-array-for-params`, which read conversions and overload results, skip a file with compile
errors.

### Shared queries (step 1)

- **`Queries/LinqCalls.cs`:** `LinqCalls.Resolve(model, invocation)` gives the method name and owner (`Enumerable`,
  `Queryable`, or EF Core's `EntityFrameworkQueryableExtensions`) of a LINQ call, else null; plus `IsIndexed(method)`
  for the `(x, i)` overloads of `Where`/`Select`.
- **`Queries/SizeTests.cs`:** `SizeTests.Read(binary)` gives the size side and a `SizeTestKind` for a comparison of an
  expression with the literal `0` or `1`, either way round: `NotEmpty` (`s > 0`, `s != 0`, `s >= 1`), `Empty`
  (`s == 0`, `s < 1`, `s <= 0`), `AlwaysTrue` (`s >= 0`), `AlwaysFalse` (`s < 0`); parentheses removed. Plan 19's
  `RedundantEmptyGuardPattern` switches to it; its tests stay green.

### 1. `collection-size-compare`

A comparison that `SizeTests` reads as `AlwaysTrue` or `AlwaysFalse` whose size side is a `Count`, `Length` or
`LongLength` property of an array, `string`, `Span<T>`/`ReadOnlySpan<T>` or a type implementing `ICollection`,
`ICollection<T>` or `IReadOnlyCollection<T>`, or a `Count()`/`LongCount()` call (`LinqCalls`, with or without
predicate). A user type's own `Count` property is not judged: nothing says it cannot be negative. Finding on the
comparison; the detail says "always true" or "always false". No replacement: dropping the test changes control flow.

### 2. `filter-before-sort`

A `Where` call (`LinqCalls`, owner `Enumerable` only, per the review) whose receiver is an `OrderBy`,
`OrderByDescending`, `ThenBy`, `ThenByDescending`, `Order` or `OrderDescending` call on `Enumerable`. Moving the
`Where` before the ordering gives the same result, because `Where` keeps order and the sort is stable. Skipped: the
indexed `Where((x, i) => ...)` (the index changes), and `Queryable` (the database plans both orders the same). Method
chains only (D8). Finding on the `Where` name; the detail names the first ordering call of the run
(`OrderBy(...).ThenBy(...)` counts as one). No replacement: reordering a chain with comments or line breaks is
left to the agent.

### 3. `generic-collection`

A type visible outside the assembly (`Symbols.IsVisibleOutsideAssembly`) that itself declares, in its base list, an
interface that is or extends `System.Collections.IEnumerable`, while no interface in its `AllInterfaces` is
`IEnumerable<T>` (D12). So `class Bag : IEnumerable` is reported, `class Bag : IEnumerable<int>` is not, and a class
deriving from `CollectionBase` or from an already reported type is not (its base is reported instead). Interfaces
count too (`public interface IBag : IList`). Finding on the type identifier.

### 4. `no-array-covariance`

An implicit reference conversion from an array type to a different array type: `GetTypeInfo(e)` gives an array `Type`
and a different array `ConvertedType`, and `GetConversion(e)` is implicit and a reference conversion. This covers
assignments, initializers, arguments (including a `string[]` passed to `params object[]`), returns, conditional
branches and collection elements, which is "all implicit covariant array conversions" (review). Type syntax nodes are
skipped (`ArrayTypeSyntax` is an expression and reports the same conversion again; checked in a scratch compilation).
A cast that performs only such a conversion, `(object[])names`, is reported too (D9); its conversion is on the
`IConversionOperation`, not on `GetConversion`. Not reported: conversions to `IEnumerable<T>`, `IReadOnlyList<T>`,
`Array` or `object`. Finding on the converted expression.

### 5. `no-array-for-params`

An argument whose `IArgumentOperation` has `ArgumentKind.Explicit` (normal form) and a parameter with `IsParams`, and
whose expression is an array creation with an initializer (`new T[] { a, b }`, `new[] { a, b }`), an empty array
(`new T[0]`, `new T[] { }`), or a collection expression (D10). Skipped:
- a single element whose type converts to the parameter type, or that is `null` or `default`: written alone it binds
  as the array itself (review);
- a collection expression with a spread (`[.. xs, y]`), which has no expanded form;
- an array of a computed size (`new T[n]`).

Finding on the array creation. Replacement: the elements joined with `, ` when the argument is not named and has at
least one element. An empty array gets no replacement (removing it also needs the comma before it); the detail says to
omit it.

### 6. `no-collection-copy-property`

A property getter (expression body, `get => ...`, or a `get` block that is a single `return`) whose returned
expression is a copy: `ToArray()`/`ToList()` on `Enumerable`, `List<T>.ToArray()`, `Clone()` on an array, or `new
List<T>(e)`/`new HashSet<T>(e)`/`new Dictionary<TKey, TValue>(e)` with a collection argument. The receiver can be a
field or a query (D2). A getter with more statements, such as a snapshot taken under `lock`, is not reported. Finding on
the copying call. No replacement.

### 7. `no-obsolete-base-type`

A class whose direct base type (by symbol) is `System.Collections.ArrayList`, `Hashtable`, `CollectionBase`,
`DictionaryBase`, `ReadOnlyCollectionBase` or `System.ApplicationException` (review: `ApplicationException`
included). Finding on the base type in the base list; the detail names the replacement: `Collection<T>` or `List<T>`
for `ArrayList` and `CollectionBase`, `Dictionary<TKey, TValue>` for `Hashtable` and `DictionaryBase`,
`ReadOnlyCollection<T>` for `ReadOnlyCollectionBase`, `Exception` for `ApplicationException`.

### 8. `prefer-any`

A comparison that `SizeTests` reads as `Empty` or `NotEmpty` whose size side is `Count()` or `LongCount()`, with or
without a predicate, on `Enumerable` or `Queryable` (review), or `await` of `CountAsync()`/`LongCountAsync()` on EF
Core (D3). Skipped: a no-predicate `Count()` on a receiver with a `Count` or `Length` property (D4), and
`xs?.Count()`. Finding on the comparison. Replacement: `xs.Any(args)` for `NotEmpty`, `!xs.Any(args)` for `Empty`,
with the same arguments (`await q.AnyAsync(args)` / `!await q.AnyAsync(args)` for EF Core). Always `Any`, never
`Exists` (D5).

### 9. `prefer-generic`

A reference to `System.Collections.ArrayList`, `Hashtable`, `Queue`, `Stack`, `SortedList` or `CollectionBase` (D11):
- in an object creation (anywhere, locals included);
- as the declared type of a field, property, event, parameter, or method, delegate or local function return type,
  including as a type argument or array element type (`List<Hashtable>`, `ArrayList[]`).

Not a local's declared type (review). A member that overrides or implements an interface member is skipped, since its
signature is fixed elsewhere; the base declaration is reported. A field or property whose initializer creates the same
type gives one Finding, on the declared type. Finding on the type syntax; the detail names the generic replacement.

### 10. `prefer-linked-list-ends`

`First()` or `Last()` with no arguments on `Enumerable` (`LinqCalls`) whose receiver type is
`System.Collections.Generic.LinkedList<T>`. `Last()` walks the whole list, since `LinkedList<T>` is not an `IList<T>`.
Finding on the call. Replacement: `x.First!.Value` / `x.Last!.Value` where nullable warnings are on at the call, and
`x.First.Value` / `x.Last.Value` where they are off, so the fix itself raises neither a `null-dereference` nor a
`null-forgiving-needs-nullable` Finding (D14). The `OrDefault` forms are not reported (review: "`First()` and
`Last()`").

### 11. `readonly-collection-property`

A property whose type is mutable and whose `set` accessor (not `init`) is `public`, in a type visible outside the
assembly (`Symbols.IsVisibleOutsideAssembly`) that is not a data type (review). `protected` and `private` setters are
not reported:
- **Mutable type:** an array, or a type implementing `ICollection<T>` or `System.Collections.IList`, except
  `ReadOnlyCollection<T>`, `ReadOnlyDictionary<TKey, TValue>`, `ReadOnlyObservableCollection<T>` and anything in
  `System.Collections.Immutable` or `System.Collections.Frozen` (replacing those is the only way to change them).
  `IEnumerable<T>` and `IReadOnlyList<T>` properties are not candidates.
- **Data type** (`Queries/DataTypes.cs`, D15): a record, or a type whose members are all auto-properties.
- **View models:** types implementing `System.ComponentModel.INotifyPropertyChanged` are skipped (D16).
- Overrides and interface implementations are skipped; the declaration that fixes the setter is judged.

Finding on the `set` accessor. No replacement: the fix is to remove the setter and initialise the collection, or to
make it `init` or `private set`, and which one depends on how the object is built.

### 12. `single-orderby`

An `OrderBy`, `OrderByDescending`, `Order` or `OrderDescending` call (`Enumerable` or `Queryable`) whose receiver
chain, walking back through `Where`, `Select` and `ThenBy`/`ThenByDescending` only, reaches another ordering call of
that set. Any other call stops the walk (`Take`, `Skip`, `GroupBy`, `Distinct`, `Reverse`, `Cast`, ...; review), and so
does an indexed `Where`/`Select`, whose index depends on the earlier order. Method chains only (D8). Finding on the
later ordering call's name; no replacement (D7).

### Messages

| Row | Message |
|---|---|
| `collection-size-compare` | This size test always has the same result: a `Count` or `Length` is never negative. Compare with the size you meant (`> 0` for "has elements", `== 0` for "empty"), or remove the test. |
| `filter-before-sort` | Filter before sorting: this `Where` runs after the `OrderBy`, so every element is sorted, including the ones it then drops. Move the `Where` before the `OrderBy`; the result is the same. |
| `generic-collection` | This public collection implements only the non-generic `IEnumerable`, so callers get `object` elements that need a cast, and value types are boxed. Implement `IEnumerable<T>` (or `ICollection<T>`, `IList<T>`), or derive from `Collection<T>`. |
| `no-array-covariance` | This treats an array as an array of a base type (`string[]` as `object[]`). It is still the original array, so storing any other kind of element in it throws `ArrayTypeMismatchException`. Use a read-only type (`IReadOnlyList<T>`, `IEnumerable<T>`), or create an array of the base type. |
| `no-array-for-params` | Do not build an array for a `params` parameter: pass the elements as separate arguments and the compiler builds it. For an empty array, omit the argument. |
| `no-collection-copy-property` | This property builds a new collection on every read, so code such as `for (...) x.Items[i]` copies it each time round. Return the stored collection as a read-only type (`IReadOnlyList<T>`, `AsReadOnly()`), or make this a method (`GetItems()`) so callers can see the cost. |
| `no-obsolete-base-type` | Do not derive from this outdated base type: the non-generic collection bases predate generics, and `ApplicationException` adds nothing to `Exception`. |
| `prefer-any` | Use `Any()` to test whether a sequence has elements: `Count()` goes through all of them (on a database query, a `COUNT` over every matching row), while `Any()` stops at the first. |
| `prefer-generic` | Use a generic collection: `ArrayList`, `Hashtable`, `Queue`, `Stack`, `SortedList` and `CollectionBase` store `object`, so value types are boxed and every read needs a cast. |
| `prefer-linked-list-ends` | Use the `First` or `Last` property of the `LinkedList<T>` (`.Value` of the node) instead of `First()`/`Last()`: `Last()` walks the whole list. The property is null on an empty list, where `First()`/`Last()` throw. |
| `readonly-collection-property` | Do not let callers replace this collection: with a public setter any caller can swap the whole collection out from under the object. Remove the setter and initialise the collection (callers can still add and remove items), or make it `init` or `private set`. |
| `single-orderby` | A second `OrderBy` makes its key the primary sort: in memory the earlier key only breaks ties, and a database query may drop it. Write one `OrderBy` followed by `ThenBy`. If the earlier key was meant to be primary, ask the user before changing it: that changes the order of the results. |

Details, appended as written in Design: "always true"/"always false"; "Move `Where` before `OrderBy(...)`."; the
replacement type ("Derive from `Collection<T>`.", "Use `List<T>`."); "Today this sorts like `OrderBy(b).ThenBy(a)`.".

## Decisions

Resolved:

- **`collection-size-compare`, `generic-collection`, `no-collection-copy-property`: as planned** (user, revival review
  2026-12-05).
- **`filter-before-sort`: `Enumerable` only; `Queryable` is skipped** because the database plans both orders the same
  (user, revival review 2026-12-05).
- **`no-array-covariance`: as planned, all implicit covariant array conversions** (user, revival review 2026-12-05).
- **`no-array-for-params`: an inline empty array is reported too** (fix: omit it); **a single element whose type is
  itself the array type is skipped**, since removing the array changes the meaning (user, revival review 2026-12-05).
- **`no-obsolete-base-type`: as planned, `ApplicationException` included** (user, revival review 2026-12-05).
- **`prefer-any` is widened to `Enumerable` and `Queryable`, with or without a predicate**; whether EF Core's
  `CountAsync() > 0` is in scope is left to this plan (D3) (user, revival review 2026-12-05).
- **`prefer-generic`: creations and declared member types (fields, properties, parameters, returns); not locals**
  (user, revival review 2026-12-05).
- **`prefer-linked-list-ends`: as planned, `First()` and `Last()`** (user, revival review 2026-12-05).
- **`readonly-collection-property`: `init` and data classes are exempt** (all members auto-properties: DTOs, request
  models, Options, records) (user, revival review 2026-12-05).
- **`single-orderby`: walk back through `Where`/`Select`; stop at `Take`, `Skip`, `GroupBy`, `Distinct` and similar**
  (user, revival review 2026-12-05).
- **Plan 01 D3** (guards G1-G3: fixtures compile, no name-only rows, no empty-template good fixture) and **D9** (one
  theme file per plan, S-sized Checks first) apply.

Agreed with the recommendation (user, 2026-12-08):

- **D1. Engine class for `no-collection-copy-property`.** Recommended: Symbol, like the other 11, resolving `ToList`,
  `ToArray` and `Clone` to `Enumerable`, `List<T>` and arrays. Alternative: Syntax as the write-up says, matching by
  name, which also takes a user type's `ToList()`.
- **D2. Which copies `no-collection-copy-property` takes.** Recommended: any copying call as the returned expression,
  whatever its receiver: `Implemented.OrderBy(...).ToList()` costs as much per read as `_items.ToList()`. Self-scan 2
  (`CatalogWalker.cs:37`; the test stub at `CheckDiscoveryTests.cs:61`), fixed by computing each once. Alternative:
  only a copy of a field or property (`_items.ToArray()`), as the write-up's matcher reads; self-scan 0.
- **D3. EF Core `CountAsync` in `prefer-any`.** Recommended: in scope. `await q.CountAsync() > 0` runs a `COUNT` over
  every matching row where `AnyAsync()` runs `EXISTS`, the costliest form of the problem; `LinqCalls` gets the EF owner
  from `Lookups`' list. Alternative: `Enumerable` and `Queryable` only, as the review fixed.
- **D4. `Count()` with no predicate on a type with a `Count`/`Length` property** (`list.Count() > 0`). Recommended: not
  reported, as the write-up says. `Enumerable.Count()` reads the property there, so there is no cost to save, and the
  right fix (the property) is not `Any()`. Alternative: report it, with "use `list.Count > 0`" as the detail.
- **D5. `prefer-any` on a `List<T>` or array with a predicate.** Recommended: always suggest `Any(p)`; `prefer-exists`
  then asks for `Exists(p)`, so the fix takes two steps, but `prefer-any` stays one rule and `q.ToList().Any(p)` stays
  visible to `redundant-to-array` (whose terminals include `Any`, not `Exists`). Alternative: name `Exists(p)` /
  `Array.Exists(a, p)` directly for those receivers.
- **D6. Overlaps with live Checks** (table under Current state). Recommended: report both; in each pair either fix
  clears or narrows the other, and none leads back to the original code. Alternative: the new row skips what the live
  one reports (`prefer-any` after `simplify-linq`/`redundant-empty-guard`, `filter-before-sort` before a terminal).
- **D7. `single-orderby`'s advice.** Recommended: no replacement; the message says the later key is primary today, the
  detail gives the behaviour-preserving form (`OrderBy(b).ThenBy(a)`), and the agent asks the user before making the
  earlier key primary, since that changes the order of results. Alternative: the write-up's `OrderBy(a).ThenBy(b)` as
  a replacement, which is what was usually meant but changes behaviour silently.
- **D8. Query syntax for `filter-before-sort` and `single-orderby`.** Recommended: method chains only, as the review and
  write-ups describe. Alternative: also adjacent `orderby`/`where` clauses; a `where` clause has no `GetSymbolInfo`
  symbol (checked in a scratch compilation) and needs `GetQueryClauseInfo`.
- **D9. Explicit casts in `no-array-covariance`.** Recommended: report `(object[])names` too; the cast performs the same
  covariant conversion and the array throws on the same writes. Alternative: treat a written cast as a deliberate
  choice and skip it.
- **D10. Collection expressions and `params` collections in `no-array-for-params`.** Recommended: in scope, with a
  spread skipped: `M([a, b])` for `params T[]` or a C# 13 `params ReadOnlySpan<T>` is the same thing written newer.
  Alternative: array creations only, as the write-up lists.
- **D11. The `prefer-generic` type list.** Recommended: the six classes the write-up names; not the non-generic
  interfaces (`IList`, `IComparer`: framework APIs still take them), `BitArray` (no generic counterpart) or
  `System.Collections.Specialized` (`NameValueCollection` comes from the framework). Alternative: the whole
  `System.Collections` namespace, as the write-up's matcher says.
- **D12. `generic-collection` judges only interfaces the type itself declares.** Recommended: yes, so a type deriving
  from `CollectionBase` gets only `no-obsolete-base-type`, and the subclasses of a reported type are not reported again.
  Alternative: every type whose `AllInterfaces` has a non-generic `IEnumerable` and no `IEnumerable<T>`.
- **D13. Generated code.** Recommended: all 12 rows skip it (`GeneratedFiles.IsGenerated`), as plan 21 (D2) does:
  nobody edits it, and `xsd.exe`/WCF-generated classes have array properties with setters and backing fields that
  `readonly-collection-property` would report by the hundred. Alternative: skip it only in the four declaration rows.
- **D14. `prefer-linked-list-ends` replacement.** Recommended: give one, with `!` only where nullable warnings are on.
  On an empty list the exception changes from `InvalidOperationException` to `NullReferenceException`; the message
  says the property is null there. Alternative: no replacement, message only.
- **D15. What a data type is.** Recommended: a record, or a class, struct or interface whose members, over all its
  partial declarations, are auto-properties, constructors, constants and nested types; one method, field, event,
  indexer, operator or property with an accessor body gives it behaviour. Base types are not looked at. Alternative:
  the review's words strictly (auto-properties only), so a DTO whose constructor sets `Tags = new()` is reported.
- **D16. View models in `readonly-collection-property`.** Recommended: skip types implementing
  `INotifyPropertyChanged`; their setters raise change notifications, and replacing an `ObservableCollection<T>` to
  rebind a view is deliberate. Alternative: report them like any other type with behaviour.

## Implementation steps (one commit each, test-first)

1. **Shared queries `LinqCalls` and `SizeTests`.** Red: `LinqCalls.Resolve` gives `Enumerable` for `xs.Count()`,
   `Queryable` for `q.Count()`, EF Core for `q.CountAsync()` (stub), null for a user `Count()` extension; `IsIndexed`
   for `Where((x, i) => ...)`. `SizeTests.Read` gives each kind for each operator and mirror, through parentheses, and
   null for `s > 1`, `s == 2` and a non-literal. Green: both queries; `RedundantEmptyGuardPattern` uses `SizeTests` and
   its tests stay green. Self-scan 0.
2. **`no-obsolete-base-type`.** Red: each of the six bases reported with its detail, on the base type; a class deriving
   from `Collection<T>`, from a user class named `CollectionBase`, or indirectly (through a user base) from
   `ArrayList`, is not; a generated file is not. Green: pattern, row (Symbol class), message, bad/good fixtures,
   counts +1.
3. **`prefer-generic`.** Red: `new ArrayList()` in a local, a `Hashtable` field, a `Queue` parameter, a `Stack`
   return, `List<SortedList>` as a property type are reported with their detail; a local's declared type
   (`ArrayList list = ...`, whose creation is reported), `IEnumerable`/`IComparer`/`BitArray` members, an override's
   parameter and a user type named `Stack` are not; `private ArrayList _x = new ArrayList();` gives one Finding.
   Green: pattern, row, message, fixtures, counts +1.
4. **`collection-size-compare`.** Red: `list.Count >= 0`, `arr.Length < 0`, `0 <= s.Length`, `0 > xs.Count()`,
   `xs.LongCount(p) >= 0` reported with "always true"/"always false"; `list.Count > 0`, `== 0`, a user type's
   `Count >= 0`, and `n >= 0` on an `int` local are not. Green: pattern, row, message, fixtures, counts +1.
5. **`prefer-any`.** Red: `xs.Count() > 0`, `xs.Count() == 0`, `0 < xs.Count(p)`, `xs.LongCount() >= 1` on
   `IEnumerable<T>`, `q.Count() != 0` on `IQueryable<T>`, `await q.CountAsync(p) > 0` (EF stub; D3) are reported
   with `xs.Any()`, `!xs.Any()`, `xs.Any(p)`, `await q.AnyAsync(p)` as replacements; `list.Count() > 0` on a
   `List<T>` (D4), `xs.Count() > 1`, `xs?.Count() > 0` and a user `Count()` are not. Green: pattern, row, message,
   fixtures; `EfCoreStubs` gets `CountAsync`, `LongCountAsync` and `AnyAsync`; counts +1.
6. **`filter-before-sort`.** Red: `xs.OrderBy(k).Where(p)`, `xs.OrderByDescending(k).ThenBy(j).Where(p)` and
   `xs.Order().Where(p)` on `Enumerable` reported on `Where`, the detail naming the first ordering call;
   `xs.Where(p).OrderBy(k)`, `q.OrderBy(k).Where(p)` on `IQueryable<T>`, `xs.OrderBy(k).Where((x, i) => ...)` and a
   query expression are not. Green: pattern, row, message, fixtures, counts +1.
7. **`single-orderby`.** Red: `xs.OrderBy(a).OrderBy(b)`, `xs.OrderBy(a).Where(p).Select(f).OrderByDescending(b)`,
   `xs.OrderBy(a).ThenBy(b).OrderBy(c)` and the `Queryable` forms reported on the later call, with the
   `OrderBy(b).ThenBy(a)` detail; `xs.OrderBy(a).ThenBy(b)`, `xs.OrderBy(a).Take(5).OrderBy(b)`,
   `xs.OrderBy(a).Distinct().OrderBy(b)` and `xs.OrderBy(a).Select((x, i) => ...).OrderBy(b)` are not. Green: pattern,
   row, message, fixtures, counts +1.
8. **`no-collection-copy-property`.** Red: `Items => _items.ToArray()`, `get { return _items.ToList(); }`,
   `Items => (int[])_array.Clone()` (on the `Clone()` call), `Items => new List<int>(_items)`,
   `Ids => _set.OrderBy(x => x).ToList()` (D2) are reported on the copying call; `Items => _items`,
   `Items => _items.AsReadOnly()`, a `lock` block with a `return`, a method `GetItems() => _items.ToList()`, and a user
   `ToList()` are not. Green: pattern, row, message, fixtures, counts +1. Fix the self-scan's 2 (`ImplementedIds` and
   the test stub's `Checks`) by computing each once.
9. **`prefer-linked-list-ends`.** Red: `ll.First()` and `ll.Last()` on a `LinkedList<int>` reported, with
   `ll.Last!.Value` under `#nullable enable` and `ll.Last.Value` under `#nullable disable`; `ll.First(p)`,
   `ll.LastOrDefault()`, `list.Last()` on a `List<T>` and a user `Last()` are not. Green: pattern, row, message,
   fixtures, counts +1.
10. **`generic-collection`.** Red: a public `class Bag : IEnumerable`, `: ICollection`, `: IList`, and
    `public interface IBag : IList` reported on the identifier; `: IEnumerable<int>`, `: IList, IList<int>`, an
    internal class, a class deriving from `CollectionBase`, and a subclass of a reported class are not. Green: pattern,
    row, message, fixtures, counts +1.
11. **`no-array-for-params`.** Red: `Log("x", new object[] { a, b })`, `Log("x", new[] { "a" })`, `S([1, 2])` for
    `params ReadOnlySpan<int>`, `new Foo(new object[] { a })` (constructor), `Log("x", new object[0])` and
    `Log("x", [])` reported, with `a, b` as replacement and none for the empty ones; `Log("x", a, b)`,
    `Log("x", new object[] { arr })` with `arr` an `object[]`, `Log("x", new object[] { null })`,
    `Log("x", [.. xs, y])`, `Log("x", new object[n])`, a non-`params` array parameter and a file with errors are not;
    a named argument gets no replacement. Green: pattern, row, message, fixtures, counts +1.
12. **`no-array-covariance`.** Red: `object[] items = new string[3];`, `P(names)` for `P(params object[])` with
    `string[] names`, `return names;` from an `object[]` method, `b ? names : objects`, `(object[])names` (D9) reported
    once each; `IReadOnlyList<object> items = names`, `object o = names`, `Array a = names`, `object[] o = new
    object[3]`, `int[]` to `int[]` and a file with errors are not. Green: pattern, row, message, fixtures, counts +1.
13. **`readonly-collection-property`.** Red: `public List<string> Tags { get; set; }`, `public int[] Ids
    { get; set; }`, `public IDictionary<string, int> Map { get; set; }` in a class with a method, reported on `set`;
    `init`, `private set`, `protected set`, a public class nested in an internal one, `IReadOnlyList<string>`,
    `ImmutableArray<int>`, `ReadOnlyCollection<int>`, a record, a class of only auto-properties and a constructor
    (D15), an `INotifyPropertyChanged` type (D16), an override and an interface implementation are not. `DataTypes`
    gets its own tests (record, partial class split over two files, field present, method present). Green:
    `Queries/DataTypes.cs`, pattern, row, message, fixtures, counts +1.
14. **Self-scan and docs.** `./run .`: expected 0 after step 8's fix; record the count and any Finding a row found and
    fixed in its step. README counts +12 (Symbol +12). `01-placeholders/linq-collections.md` headings for the 12 get
    "- revived by plan 25"; plans index row; plan done.
