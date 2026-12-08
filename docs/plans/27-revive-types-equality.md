# Plan 27: types, equality and events, the revivals

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 26 (chain order); 08 (`Symbols.IsVisibleOutsideAssembly`, done)

## Progress

- **Step 1, `no-anonymous-unsubscribe`:** `AnonymousUnsubscribePattern` (Syntax) reads `SubtractAssignmentExpression`
  nodes; the right side through `Shapes.Unwrapped` is an `AnonymousFunctionExpressionSyntax` (lambdas and anonymous
  methods) or a one-argument object creation of one. Self-scan 0.
- **Step 2, `type-name-not-namespace`:** `TypeNameNamespacePattern` (Symbol) indexes the source namespaces of
  `compilation.Assembly.GlobalNamespace` by simple name once per compilation (`ConditionalWeakTable`), and reports a
  top-level `Arity: 0` type on its first declaration's identifier. `MatchFixtures.Context` gains `otherFiles` for the
  second-file cases. The self-scan found the 3 expected; renamed per D8 (`Cli` → `CommandLine`, `Catalog` →
  `CheckCatalog`, `Report` → `ReportWriter`, files moved with them, `ReportTests`' alias dropped, the layering rule's
  text names `CommandLine.cs`). Self-scan 0.
- **Step 3, `equatable-sealed`:** `EqualityPatterns.EquatableSealed` (Symbol) over class declarations, on the first
  part's identifier. The source-type walk moved out of `EntityTypes` into `Queries/SourceTypes.cs` (`All`), which
  also holds the derived-type index (`HasSubclass`, base `OriginalDefinition`s cached per compilation). Self-scan 0.
- **Step 4, `suppress-finalize-needs-destructor`:** `SuppressFinalizePattern` (Symbol). The finalizer walk reads
  `WellKnownMemberNames.DestructorName` members with `MethodKind.Destructor` up to `object`; metadata `Finalize`
  overrides come through as destructors, so the `SafeHandle` case is skipped against the real reference. Self-scan 0.
- **Step 5, `equatable-value-type`:** `EqualityPatterns.EquatableValueType` (Symbol) over `StructDeclaration` nodes
  (a `record struct` is its own syntax kind), on the identifier of the part that declares the `Equals(object)`
  override; `IsRefLikeType` skips `ref struct`s, and a public `Equals(Self)` leaves it to `typed-equals-interface`.
  Self-scan 0.
- **Step 6, `comparable-equals`:** `EqualityPatterns.ComparableEquals` (Symbol) over class and struct declarations
  (records are other kinds) whose base list binds to `System.IComparable` or ``System.IComparable`1``; the members of
  the type and its bases up to `object`/`ValueType` must include an `Equals(object)` override and user-defined
  `op_Equality`/`op_Inequality`; detail "Missing: ...". D3: `no-equality-on-reference` (a Syntax row) skips a class
  whose own base list names `IComparable` by simple name, generic or not. Self-scan 0.
- **Step 7, `hashcode-immutable`:** `MutableHashCodePattern` (Symbol) reads the `IdentifierName`s of a class's or
  record's `GetHashCode` override that are bare or follow `this.` (so `other._id` and `new Item()._id` are not
  reads of this object), skipping members the method assigns; auto-properties are recognised by
  `DataTypes.IsAutoProperty`, now public for this. Self-scan 0.
- **Step 8, `generic-event-handler`:** `GenericEventHandlerPattern` (Symbol) over event fields (first variable's
  symbol, one Finding per declaration) and event declarations. The "stubbed metadata `KeyEventHandler`" case uses the
  real references instead: `PropertyChangedEventHandler` and `ConsoleCancelEventHandler` are metadata delegates of the
  standard shape, so no stub assembly is needed. The override and interface-implementation tests assert the single
  Finding lands on the base or interface declaration. Self-scan 0.
- **Step 9, self-scan and docs:** self-scan 0 (the 3 `type-name-not-namespace` Findings were fixed in step 2). README
  401 checks (Syntax 169, Symbol 163); the ten headings in `01-placeholders/types-equality.md` marked (eight revived,
  `event-args` and `event-handler-signature` merged into `generic-event-handler`); plans index row. Plan done.

## Goal

Revive the ten `types-equality` rows the revival review kept (#44-51, #54, #55). #47-49 become one Check, so this
plan adds eight. They report types whose equality, hashing, events or names break what callers and collections rely
on:

1. **`comparable-equals`**: a type with an order (`IComparable`) but no matching `Equals`/`==`.
2. **`equatable-sealed`**: an unsealed class implementing `IEquatable<T>`; a subclass cannot keep `Equals` symmetric.
3. **`equatable-value-type`**: a struct overriding `Equals(object)` without `IEquatable<T>`; every comparison boxes.
4. **`generic-event-handler`** (merged #47-49, id per D1): a public event not typed `EventHandler`/`EventHandler<T>`.
5. **`hashcode-immutable`**: `GetHashCode` reads a member that can change, so a key gets lost in its `HashSet`.
6. **`no-anonymous-unsubscribe`**: `-=` with a lambda removes nothing.
7. **`suppress-finalize-needs-destructor`**: `GC.SuppressFinalize(this)` in a sealed type with no finalizer.
8. **`type-name-not-namespace`**: a type named like a namespace of the same project (`Report.Report.Write`).

```csharp
public class Money : IComparable<Money> { public int CompareTo(Money o) => ...; }   // comparable-equals
public event Action<string> Changed;                                                 // generic-event-handler
button.Click -= (s, e) => Save();                                                    // no-anonymous-unsubscribe
```

Acceptance:
- Red-first tests for each reported and skipped shape below; compiling bad and good fixtures for all eight rows.
- Counts +8: Symbol +7, Syntax +1.
- Self-scan recorded. Expected: 3 `type-name-not-namespace` (`Qlcheck.Report.Report`, `Qlcheck.Cli.Cli`,
  `Qlcheck.Languages.CSharp.Catalog.Catalog`), fixed in step 2 (D8), so the plan ends at 0.

## Current state

- **Ids:** none of the ten ids is in `checks.json`, the engines or the tests. Write-ups in
  `01-placeholders/types-equality.md`. Out: `no-delegate-subtraction` (#52) and `no-public-pointer` (#53) were dropped
  by the review (rare); `no-recursive-inheritance` and `no-suppress-finalize` were never to be revived (plan 01, D5).
- **Equality helpers** in `EqualityPatterns.cs`: `EquatableName` (`:16`), `IsEquatable` (`:123`, `IEquatable<Self>`
  among `AllInterfaces`), `OverridesEquals` (`:110`, classes only). The three equality rows go in this file.
- **Live rows nearby:**
  - `typed-equals-interface` (`EqualityPatterns.cs:73`): a public `Equals(T)` on a class **or struct** `T` without
    `IEquatable<T>`. Overlaps `equatable-value-type` (D5).
  - `no-equality-on-reference` (`OperatorPatterns.cs:18`, Syntax): **every** class with `operator ==`. It conflicts
    with `comparable-equals`, which asks a comparable class for `==` (D3).
  - `seal-private-class` (`QuietPatterns.cs:485`): a `private` class without `sealed`. Overlaps `equatable-sealed` (D4).
  - `disposable-pattern` (`ResourcePatterns.cs:181`, `NeedsSuppressFinalize` `:202`): asks for
    `GC.SuppressFinalize` exactly when the class is unsealed or declares a finalizer: the complement of
    `suppress-finalize-needs-destructor`. It looks only at the class's own finalizer, not a base's.
  - `invoke-event` (`StylePatterns.cs:194`) and `no-virtual-field-event` (`QuietPatterns.cs:118`): other event shapes.
  - `operators-consistent`, `no-base-equals`, `use-equals-not-operator`: no overlap with the shapes below.
- **Visibility (plan 08):** `Symbols.IsVisibleOutsideAssembly(ISymbol)` (`Queries/Symbols.cs:93`) and its declaration
  overload (`:108`). `Symbols.ImplementsInterface` (`:115`) handles explicit implementations only for methods and
  properties, but its implicit branch (`FindImplementationForInterfaceMember`) works for events; an explicit event
  implementation is never visible anyway.
- **Source types of a compilation:** `Queries/EntityTypes.cs:34-46` walks `compilation.Assembly.GlobalNamespace`
  (source only) and caches the result per compilation in a `ConditionalWeakTable`. Same shape for D4's derived-type
  index and for D7's namespace lookup.
- **Policy helpers:** `GeneratedFiles.IsGenerated` (`GeneratedFiles.cs:14`), `ctx.IsTestFile` (`WalkContext.cs:43`).
- **Theme-file claims now out of date:** `equatable-sealed` and `generic-event-handler` were Syntax; both need symbols
  now (a `sealed` on another partial part; the event's delegate type and visibility). `suppress-finalize`'s "source
  base types" must include metadata bases (`SafeHandle` has a finalizer). `type-name-not-namespace`'s fixed BCL list
  is gone (review #55).
- **qlcheck itself:** no `IComparable`, `IEquatable`, struct `Equals` override, `GetHashCode` override, event,
  `-=` with a lambda or `SuppressFinalize` call (checked with `rg`). It does have three types named like their
  namespace, and the cost shows: `QlcheckApp.cs:17` `Cli.Cli.TryParse`, `:76` `Report.Report.Write`, and
  `ReportTests.cs:1` `using ReportWriter = Qlcheck.Report.Report;`.

## Design

Shared: each row reports once per type, on the part (of a partial type) that holds the reported syntax. Generated
files are skipped and test files included (D9). Rows read declarations, so a file with compile errors is still judged.

### 1. `comparable-equals` (Symbol)

A class or struct, not a record, whose own base list names `System.IComparable` or `System.IComparable<T>` (any `T`),
and which lacks either of:
- an override of `Equals(object)`, on the type or (for a class) a base other than `object`;
- user-defined `==` and `!=` (`op_Equality`/`op_Inequality`) on the type or a base.

Ordering operators (`<`, `>`...) are not required. Finding on the type's identifier; the detail names what is
missing (`Equals(object)`, `==`, `!=`). In the same step, `no-equality-on-reference` skips classes that implement
`IComparable`/`IComparable<T>` (D3).

### 2. `equatable-sealed` (Symbol)

A class that implements `IEquatable<Self>` (`IsEquatable`) and is not sealed (on any part), abstract, static, a
record or `private` (D4). Skipped when a type in the same compilation derives from it (D4): sealing would not
compile. Finding on the identifier.

### 3. `equatable-value-type` (Symbol)

A struct, not a `record struct` or `ref struct`, that declares `override bool Equals(object)` and does not implement
`IEquatable<Self>`. Skipped when it declares a public `Equals(Self)`: `typed-equals-interface` reports that (D5).
Finding on the struct's identifier.

### 4. `generic-event-handler` (Symbol, merges #47-49)

Candidates: each `EventFieldDeclaration` and `EventDeclaration` in a class, struct or interface whose event symbol is
visible outside the assembly (`Symbols.IsVisibleOutsideAssembly`: the event and every containing type `public`,
`protected` or `protected internal`; plan 08, D2-D3).

Not reported:
- the event's type is `System.EventHandler` or `System.EventHandler<T>`, any `T` (review #47);
- an `override` event, or one that implements an interface event (`Symbols.ImplementsInterface`): its type is fixed
  elsewhere (`INotifyPropertyChanged.PropertyChanged` uses `PropertyChangedEventHandler`);
- a delegate type from a referenced assembly with the standard shape `void (object, TArgs)`, `TArgs` deriving from
  `System.EventArgs` (D2), such as WinForms' `KeyEventHandler`.

Reported: `Action`, `Action<...>`, `Func<...>`, any delegate declared in the scanned source (with the standard shape
too: the old `generic-event-handler` case), and other metadata delegates. Finding on the declaration's type syntax,
once per declaration (`public event Action A, B;` is one). The detail names the replacement: `Action` →
`EventHandler`; `Action<T>` or a one-parameter delegate → `EventHandler<T>`; a `(object, TArgs)` delegate →
`EventHandler<TArgs>`; more parameters → an `EventArgs` class that holds them. No replacement text: raise sites change.

### 5. `hashcode-immutable` (Symbol)

An `override int GetHashCode()` in a class or record (not a struct, D6). Reported when its body reads, through an
`IdentifierName` bound to an instance member of `this` type or a base:
- a field that is not `readonly` or `const`; or
- an auto-property declared in source with a `set` accessor (`private set` included), not `init`.

Skipped: fields the method itself assigns (a cached hash, `_hash ??= ...`), computed properties, statics, and
`base.GetHashCode()`. One Finding per method, on its identifier, with the detail listing the members (D6).

### 6. `no-anonymous-unsubscribe` (Syntax)

A `SubtractAssignmentExpression` whose right side, parentheses removed, is a lambda, an anonymous method, or
`new D(<lambda or anonymous method>)`. C# accepts a lambda after `-=` only for an event or a delegate-typed target, so
no model is needed. Finding on the right side; no replacement. Not reported: a method group, `new D(Method)`, a local
or field holding a delegate, and `+=`.

### 7. `suppress-finalize-needs-destructor` (Symbol)

`System.GC.SuppressFinalize(this)` (by symbol; the argument is `this`, parentheses removed), where the nearest
enclosing type is sealed (a `sealed` class or record on any part, or a struct), and neither it nor any base type
other than `object`, in source or metadata, has a finalizer (a member named `WellKnownMemberNames.DestructorName`
with `MethodKind.Destructor`). Finding on the invocation; no replacement. `GC.SuppressFinalize(other)` is not
reported. Consistent with `disposable-pattern`: it never asks a sealed class without a finalizer for the call.

### 8. `type-name-not-namespace` (Symbol)

A top-level, non-generic type (class, struct, interface, enum, record, delegate) named `N`, where a namespace named
`N` (`A.N`, `A.B.N`) is declared in the compilation's own source (`compilation.Assembly.GlobalNamespace`, walked and
cached as `EntityTypes` does) (D7). Code inside that namespace's parent that writes `N` binds to the namespace before
any imported type (CS0118): with `namespace A.B.Report` declared, code in `A.B` cannot write `Report` for a class
`A.Report`. A generic type is skipped: `N<T>` never binds to a namespace. Finding on the identifier; the detail names
the namespace (the first, if several).

### Messages

| Row | Message |
|---|---|
| `comparable-equals` | This type defines an order (`IComparable`) but not a matching equality, so `CompareTo` can say two values are equal while `Equals` and `==` say they are not, and sorted and hashed collections disagree about them. Override `Equals(object)` and `GetHashCode` to agree with `CompareTo`, and define `==` and `!=`. |
| `equatable-sealed` | Seal this class: it implements `IEquatable<T>`, and a subclass that adds state cannot keep `Equals` symmetric (`a.Equals(b)` true, `b.Equals(a)` false). If it is meant to be subclassed, make it a record, whose generated equality compares the runtime type. |
| `equatable-value-type` | This struct overrides `Equals(object)` but does not implement `IEquatable<T>`, so every comparison boxes it, including those inside `Dictionary`, `HashSet` and `List.Contains`. Implement `IEquatable<T>` with a typed `Equals(T)` and call it from `Equals(object)`. |
| `generic-event-handler` | Declare a public event as `EventHandler` or `EventHandler<T>`. Callers in other assemblies expect the `(object sender, T e)` shape; with `Action<T>` or a custom delegate their handlers fit only this event, and adding data later breaks them. |
| `hashcode-immutable` | `GetHashCode` reads a member that can change after the object is created. If it changes while the object is in a `HashSet` or is a `Dictionary` key, the object can no longer be found. Make the members it reads `readonly` or `init`-only, or hash only members that never change. |
| `no-anonymous-unsubscribe` | This `-=` removes nothing: the lambda makes a new delegate that was never subscribed, so the original handler stays attached and keeps its target alive. Keep the handler in a field or local, or use a method, and subscribe and unsubscribe with that same delegate. |
| `suppress-finalize-needs-destructor` | Remove this `GC.SuppressFinalize(this)`: the type is sealed and neither it nor a base type has a finalizer, so there is nothing to suppress. |
| `type-name-not-namespace` | This type has the same name as a namespace of this project, so code in that namespace's parent that writes the name gets the namespace, not the type, and must qualify it (`Report.Report.Write`) or fails with CS0118. Rename the type. |

## Decisions

Resolved:

- **`comparable-equals` requires `Equals(object)` and `==`/`!=`**; ordering operators optional; records exempt (user,
  revival review 2026-12-05).
- **`equatable-sealed` as planned**; records and abstract classes exempt (user, revival review 2026-12-05).
- **`equatable-value-type` only for structs that override `Equals(object)`** (CA1066); `record struct` exempt (user,
  revival review 2026-12-05).
- **#47-49 merge into one Check:** a public event on a public type, by effective accessibility as in plan 08, uses
  `EventHandler`/`EventHandler<T>` with any `T`; this plan picks the id (D1) (user, revival review 2026-12-05).
- **`hashcode-immutable`, `no-anonymous-unsubscribe`, `suppress-finalize-needs-destructor` as planned** (user,
  revival review 2026-12-05).
- **`type-name-not-namespace` only for namespaces declared in the scanned code** (the CS0118 case); no fixed BCL list
  (user, revival review 2026-12-05).
- **`no-delegate-subtraction` and `no-public-pointer` dropped** (user, revival review 2026-12-05).
- Plan 01: D5 (`no-suppress-finalize` stays out; `suppress-finalize-needs-destructor` is the Check for misuse), D9
  (one theme file per plan, S-sized first). Plan 08: D2 (visibility is the compiler's), D3 (`InternalsVisibleTo`
  does not count).

Agreed with the recommendation (user, 2026-12-08):

- **D1. The merged id.** Recommended: `generic-event-handler`; it names the fix (CA1003, "use generic event handler
  instances"), and plain `EventHandler` is its non-generic form. Alternatives: `event-handler-signature` (accurate
  only if D2 accepts every standard-shape delegate), `event-args` (misleading: `T` need not derive from `EventArgs`).
- **D2. Standard-shape delegates from referenced assemblies.** Recommended: not reported; a control that re-exposes
  WinForms' `KeyEventHandler` follows the framework's own convention. Alternative: report every type other than
  `EventHandler`/`EventHandler<T>`, as the review note reads literally.
- **D3. `comparable-equals` against `no-equality-on-reference`.** Adding the `==` that `comparable-equals` asks for
  makes `no-equality-on-reference` report the class. Recommended: `no-equality-on-reference` skips classes that
  implement `IComparable`/`IComparable<T>` (no count change): a comparable class is a value by design. Alternative:
  ask classes only for `Equals(object)` and structs for `==`/`!=` too, which narrows the review's decision.
- **D4. `equatable-sealed` scope.** Recommended: skip a class another type in the compilation derives from (sealing
  would not compile; small cached index like `EntityTypes`), and skip `private` classes, which `seal-private-class`
  already reports. Alternative: report both, and let the message offer the record route.
- **D5. `equatable-value-type` against `typed-equals-interface`.** A struct with `Equals(object)` and a public
  `Equals(Id)` but no interface gets both. Recommended: skip it here; the live row gives the same fix. Also skip
  `ref struct`s (no boxing, and no interfaces before C# 13). Alternative: report both.
- **D6. `hashcode-immutable` details.** Recommended: classes and records only (a struct key in a collection is a copy
  nobody else can change); members of base types count; fields the method assigns (hash caches) are skipped; one
  Finding per method listing the members. Alternatives: include structs; one Finding per member read.
- **D7. Which namespaces count for `type-name-not-namespace`.** Recommended: any namespace of that name declared in
  the compilation's source; code in its parent namespace that wants the type collides, wherever the type lives.
  Alternatives: only a namespace that is a member of the type's containing namespace or an enclosing one (misses a
  child `A.B.Report` against a class `A.Report`, which code in `A.B` cannot name); only the type's own containing
  namespace (`Qlcheck.Report.Report`; narrowest). All three give qlcheck the same three Findings.
- **D8. qlcheck's three Findings.** Recommended: rename in step 2: `Report` → `ReportWriter` (the alias the tests
  already use), `Cli` → `CommandLine`, `Catalog` → `CheckCatalog`. Alternative: narrow the rule; a suppression comment
  is for human judgment calls, not for this.
- **D9. Generated and test code.** Recommended: skip generated files (`GeneratedFiles.IsGenerated`; nobody edits
  them) and include test files, as plans 19 and 21. Alternative: no generated-file skip, like most live rows.

## Implementation steps (one commit each, test-first)

1. **`no-anonymous-unsubscribe`.** Red: `-= (s, e) => ...`, `-= x => ...`, `-= delegate { }`, `-= ((s, e) => ...)`,
   `-= new EventHandler((s, e) => ...)`, on an event and on an `Action` field, are reported; `-= OnClick`,
   `-= new EventHandler(OnClick)`, `-= handler` (a local) and `+= (s, e) => ...` are not. Green: handler, row (Syntax
   class), message, fixtures, counts +1.
2. **`type-name-not-namespace`.** Red: `namespace A.Report { class Report { } }`, a class `Report` in `A.B` with a
   namespace `A.Report` in another file of the compilation, a class `A.Report` with `namespace A.B.Report`, and an
   enum and a delegate named like a namespace are reported; `class Report<T>`, a nested `Report`, a namespace
   `Report` only in a referenced assembly, `class ReportWriter` beside `namespace A.Report`, and a generated file are
   not. Green: handler, row (Symbol), message, fixtures, counts +1. Rename qlcheck's three types (D8); self-scan
   back to 0.
3. **`equatable-sealed`.** Red: an unsealed public class implementing `IEquatable<Self>` is reported; a sealed one,
   `sealed` on another partial part, an abstract class, a record, a `private` class, a class with a subclass in
   another file, and a class implementing only `IEquatable<Other>` are not. Green: the derived-type index (beside
   `EntityTypes`), handler, row, message, fixtures, counts +1.
4. **`suppress-finalize-needs-destructor`.** Red: the call in `Dispose` of a sealed class, of a struct, and inside a
   local function there are reported; an unsealed class, a sealed class with `~C()`, a sealed class whose base (in
   source, and a stub deriving from `SafeHandle`) has a finalizer, and `GC.SuppressFinalize(_inner)` are not.
   Green: handler, row, message, fixtures, counts +1.
5. **`equatable-value-type`.** Red: a struct overriding `Equals(object)` without the interface is reported; one with
   `IEquatable<Self>`, one without an override, a `record struct`, a `ref struct`, and one with a public
   `Equals(Self)` (left to `typed-equals-interface`, which still reports it) are not. Green: handler, row, message,
   fixtures, counts +1.
6. **`comparable-equals`.** Red: a class and a struct with `IComparable<T>` and nothing else are reported, with a
   detail naming the missing members; with `Equals` but no `==`, still reported; with `Equals`, `==` and `!=`
   (no `<`/`>`) not; a record not; a class whose base provides `Equals` and the operators not.
   `no-equality-on-reference` gives nothing for a comparable class with `==` and still reports a plain class (D3).
   Green: handler, row, message, fixtures, counts +1.
7. **`hashcode-immutable`.** Red: a mutable field, a `{ get; set; }` and a `{ get; private set; }` property read in
   `GetHashCode` (also as `this.Id` and inside `HashCode.Combine`) and a mutable field of a base class are reported,
   one Finding listing them; `readonly` fields, `{ get; init; }` and get-only properties, a computed property, a
   cached-hash field the method assigns, a static field, and a struct are not. Green: handler, row, message,
   fixtures, counts +1.
8. **`generic-event-handler`.** Red: `public event Action<string>` and a public event of a source delegate
   `void (object, OrderEventArgs)` in a public class, and an event in a public interface, are reported with the
   suggested type; an `EventHandler<string>`, an internal class, a public class nested in an internal one, a
   `private` event, an override, an implicit `INotifyPropertyChanged.PropertyChanged`, and a stubbed metadata
   `KeyEventHandler` are not. Green: handler, row, message (D1 id), fixtures, counts +1.
9. **Self-scan and docs.** `./run .`; expected 0 after step 2's renames. README counts +8 (Symbol +7, Syntax +1);
   `01-placeholders/types-equality.md` headings for the ten revived rows get "- revived by plan 27" (#47-49 noting
   the merge into the D1 id); plans index row; plan done.

## Risks

- **`hashcode-immutable` on entities.** EF entities that hash a settable `Id` are reported; that is the bug (the hash
  changes when the row is saved), but the fix may be a design discussion. The message offers "hash only members that
  never change".
- **Renames in step 2** touch `QlcheckApp.cs`, the tests and `ReportTests.cs`'s alias; no behaviour change.
- **D3 changes a live row** (`no-equality-on-reference`) without a count change; its existing tests stay green.

## Effort

About 3.5 days: steps 1-4 half a day each, steps 5-8 half a day to a day each, docs an hour.
