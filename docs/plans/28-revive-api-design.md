# Plan 28: API design, the revivals

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 27 (previous in the revival chain; nothing in it is used here). Plans 12
(the liveness pass in `UnusedAssignmentPattern`) and 19 (the redundant-code conventions) are done.

## Progress

- **Step 1, `argument-exception-name`:** `ArgumentExceptionNamePattern` (Symbol) takes the `ParamNameArguments`
  literals whose text, cut at the first `.` or `[` (D3), names no `InScope` parameter. Self-scan 0.
- **Step 2, `use-value-keyword`:** `UseValueKeywordPattern` (Syntax) over `set`/`init`/`add`/`remove` accessors with
  a body; skips `{ }`, a block that is one `throw`, and `=> throw`. Self-scan 0.
- **Step 3, `no-write-only-property`:** `WriteOnlyPropertyPattern` (Symbol) over property and indexer declarations,
  `IsWriteOnly` and not an override, not `Symbols.ImplementsInterface`. Self-scan 0.
- **Step 4, `Queries/MemberReferences.cs`:** `MemberReferences.Of(member, compilation, current)` yields a
  `MemberReference(Name, Model, Kind)` for each name binding to the member (by `OriginalDefinition`) in every part of
  its type; `MemberReferenceKind` is `Read`, `Write`, `Out`, `Ref`, `StatementUpdate`, `ExpressionUpdate`,
  `Deconstruction`, `NameOf`. Only a name after `this.` is classified by the member access around it, as
  `UnreadPrivateFieldPattern.IsWriteOnly` did, so `other._f = 1` stays a read and unread-private-field's Findings do
  not change; that pattern now reads "anything but `Write`, `Out` or `StatementUpdate`". Self-scan 0.
- **Step 5, `auto-property`:** `AutoPropertyPattern` (Symbol): `Wrapper` finds the field both accessors use (`F` or
  `this.F`, one `return`/expression and one `F = value`), checks it is a plain backing field (private, not volatile,
  no attributes, same static-ness, same type with nullability), and `MemberReferences` must place every reference
  inside the two accessors. Self-scan 0.
- **Step 6, `unused-type-parameter`:** `Queries/Signatures.cs` holds `IsDictated` (was `SignatureIsDictated`) and
  `DoesNothing`, moved from `UnusedParameterPattern` unchanged, which now calls them (its tests unchanged).
  `UnusedTypeParameterPattern` (Symbol) reads method and local-function type parameters (body present, not
  `DoesNothing`, not `IsDictated`) and those of non-visible classes, structs and records over every part, on the first
  part's list. Self-scan 0.
- **Step 7, `parameter-name-matches-base`:** `BaseParameterNamePattern` (Symbol) over method and indexer
  declarations. It resolves base declarations from symbols (overridden member, explicit and implicit interface members
  by `FindImplementationForInterfaceMember`, `PartialDefinitionPart`) instead of making `OverridePatterns.Overrides`
  internal, since that helper yields methods only and this row covers indexers too. Bases whose name lists disagree
  give no Finding (D15). The self-scan found the 1 expected (`CSharpLanguage.Execute`'s `loaded`, now `files`, as
  `ILanguage` names it). Self-scan 0.
- **Step 8, `accessor-expected-field`:** `AccessorFieldPattern` (Symbol). The accessor shapes `auto-property` reads
  moved to `Queries/Accessors.cs` (`Returned`, `AssignedFromValue`, `FieldName`), shared by both rows. A setter with
  other statements counts when its one write of a field of the type (`=` target or `ref` argument) takes `value`
  (D5). Names compare after dropping `m_`/`s_`/`t_`/`_`, upper-cased. Self-scan 0.
- **Step 9, `argument-order`:** `ArgumentOrderPattern` (Symbol) reads each unnamed identifier `ArgumentSyntax` as an
  `IArgumentOperation` with `ArgumentKind.Explicit`; its parameter's `ContainingSymbol` gives the sibling parameters,
  so reduced extension calls (the `this` parameter included) and `: base(...)` line up. The self-scan found the 6
  expected in `RelationshipPattern.Breach`; the lambda parameter is now `pattern` (D1). Self-scan 0.
- **Step 10, `no-overlapping-overload`:** `OverlappingOverloadPattern` (Symbol) over method and constructor
  declarations: the first `IsOptional` parameter gives the required count, and `ContainingType.GetMembers(name)` (all
  parts, no bases) must hold another member of the same `MethodKind` and `Arity` whose parameters match the required
  ones in type and ref kind. Self-scan 0.
- **Step 11, `no-shadow`:** `ShadowPattern` (Symbol) over declarators of locals (`for`/`using` too), `foreach`,
  `catch`, single-variable designations and the parameters of lambdas, anonymous methods and local functions. Members
  are looked up by exact name up the base chain (non-private in bases, not implicitly declared); instance members are
  skipped when any enclosing symbol up to the type is static (D13). Self-scan 0.
- **Step 12, `unassigned-member`:** `UnassignedMemberPattern` is a `CompilationRow` (Compilation class, D8): fields
  from CS0649 on reportable, error-free, non-generated trees; auto-properties (`DataTypes.IsAutoProperty`, no
  initializer, not partial) with no `MemberReferences` write kind; both filtered to private, attribute-free,
  non-entity members (D10). CS0649 joins `CompilationEngine.CompilerIds`, so `no-inline-suppression` names this row for
  a `#pragma` that hides it; its "all rows" test case gained the id. Self-scan 0.
- **Step 12, `unassigned-member`:** `UnassignedMemberPattern` is a `CompilationRow` (Compilation class, D8): fields
  from CS0649 on reportable, error-free, non-generated trees; auto-properties (`DataTypes.IsAutoProperty`, no
  initializer, not partial) with no `MemberReferences` write kind; both filtered to private, attribute-free,
  non-entity members (D10). CS0649 joins `CompilationEngine.CompilerIds`, so `no-inline-suppression` names this row for
  a `#pragma` that hides it; its "all rows" test case gained the id. Self-scan 0.
- **Step 14, `no-ignored-initial-value`:** `IgnoredInitialValuePattern` (Flow) runs `Liveness.Analyze` on each body
  with an `=` token and reports, for each by-value parameter of `BodyGraph.Owner` not live at block 0, the first simple
  store in source order. A parameter named in a lambda, local function, query, catch, filter or `finally` is skipped;
  that test moved from `UnusedAssignmentPattern` to `Liveness.IsOpaque`, shared by both rows. Self-scan 0.
- **Step 15, self-scan and docs:** self-scan 0. README 413 checks (Syntax 170, Symbol 172, Flow 12, Compilation 8);
  the twelve headings in `01-placeholders/api-design.md` marked revived; plans index row. Plan done.

## Goal

Revive the 12 Checks the revival review (`revival-review.md`, #56-#80) kept from `01-placeholders/api-design.md`.
Each reports a member or call that compiles but is probably a bug, or tells the reader something false.

```csharp
int _width, _height;
public int Width { get => _height; set => _width = value; }    // accessor-expected-field
void Pay(int amount) => throw new ArgumentOutOfRangeException("amout");   // argument-exception-name
void Move(int x, int y) { }  ...  Move(y, x);                  // argument-order
void Save(string path) { path = "/tmp/x"; Write(path); }       // no-ignored-initial-value
```

1. **`accessor-expected-field`**: a property accessor that uses another property's field.
2. **`argument-exception-name`**: a `paramName` literal that names no parameter (narrowed by the review).
3. **`argument-order`**: an identifier argument named exactly like a different parameter.
4. **`auto-property`**: a property that only wraps a private field nothing else uses (redundant-code family).
5. **`no-ignored-initial-value`**: a parameter overwritten on every path before it is read.
6. **`no-overlapping-overload`**: optional parameters whose defaults another overload makes unreachable.
7. **`no-shadow`**: a local or lambda/local-function parameter named exactly like a field or property of the type.
8. **`no-write-only-property`**: a property or indexer with a setter and no getter (CA1044).
9. **`parameter-name-matches-base`**: a parameter renamed in an override, implementation or partial part (CA1725).
10. **`unassigned-member`**: a private field or private auto-property that nothing assigns.
11. **`unused-type-parameter`**: a type parameter used nowhere in its declaration.
12. **`use-value-keyword`**: a `set`/`init`/`add`/`remove` accessor that never uses `value` (S3237).

Acceptance:
- Red-first tests for every reported and skipped shape listed in the steps; compiling bad and good fixtures for all
  12 rows (stubs for EF Core where a test needs `DbContext`).
- Counts +12: Symbol +9, Syntax +1, Flow +1, Compilation +1 (D8 and D11 can move two of them to Symbol).
- `unused-assignment`, `unused-parameter` and `unread-private-field` give the same Findings after the shared code is
  moved out of them (their existing tests stay green).
- Self-scan recorded. Expected 7 before fixes on `src/` (a rough Roslyn scan, 2026-12-08): 6 `argument-order` in
  `RelationshipPattern.cs:28-34` and 1 `parameter-name-matches-base` at `CSharpLanguage.cs:34`; both fixed in their
  steps, so the final `./run .` stays at 0. Test files were not measured.

## Current state

What stays out: `field-used-as-local` is Deferred (review #60: needs dataflow across methods); `group-overloads`,
`implement-partial`, `no-case-only-field-difference`, `no-default-argument`, `no-literal-localized-arg`,
`no-optional-parameter`, `no-shadow-outer-static`, `omit-redundant-name`, `parameter-base-type`,
`parameter-name-not-method`, `prefer-params` and `type-param-in-signature` are Dropped (#61-#77); and
`validate-public-arguments` was revived by plan 02 (now the Flow row at `FlowEngine.cs:20`).

All 12 ids are free in `checks.json`. Engines today: `SyntaxEngine` 162 rows, `SymbolEngine` 116, `FlowEngine` 11,
`CompilationEngine` 7. A row is `Row.Handle(id, CheckClass.X, handler)` (`Row.cs:114`); `CompilationEngine` rows are
`CompilationRow` objects (`CompilationEngine.cs:8`). Generated code is not skipped by the walker; rows that skip it
call `GeneratedFiles.IsGenerated(ctx.Path, ctx.Text)` (`GeneratedFiles.cs:14`, used by
`NullForgivingNeedsNullablePattern.cs:18`). `ctx.IsTestFile` is `WalkContext.cs:43`.

Per Check:

- **`accessor-expected-field`.** Nothing normalizes field names today (no `TrimStart('_')`/`m_` helper in the
  catalog). `Shapes.cs:133` recognizes a get-only accessor list. No live row compares a property with its field.
- **`argument-exception-name`.** Since plan 34 (step 7) the live `prefer-nameof` (`PreferNameofPattern`, Symbol)
  reads exactly this row's sites, `Queries/ParamNameArguments.Literals`, and reports a literal that names a
  parameter in `ParamNameArguments.InScope` (every enclosing function, indexer, `value` accessor and primary
  constructor). This row takes the complement on the same sites: a literal that names none. Reuse both helpers, so
  the two rows split every site exactly.
- **`argument-order`.** `assert-argument-order` (`SymbolEngine.cs:9`, `AssertPatterns.cs:39`) reports
  `Assert.AreEqual` with a literal second argument only; it never reports two identifiers, so no overlap.
- **`auto-property`.** `UnreadPrivateFieldPattern.IsRead` (`UnreadPrivateFieldPattern.cs:44`) already walks every
  part of a type (`ContainingType.DeclaringSyntaxReferences`) and classifies each reference of a field as a write
  (`IsWriteOnly`, `:61`); it is private. No live row reports a trivial property.
- **`no-ignored-initial-value`.** The liveness pass is `UnusedAssignmentPattern` (`SymbolEngine.cs:117`, a
  **Symbol** row): a backwards fixed point (`DeadStores`, `UnusedAssignmentPattern.cs:36`) over
  `ctx.Dataflow.Graphs` (`BodyGraphs.cs:20`: one graph per method, constructor, operator, accessor and top-level
  program; lambdas and local functions are not graphs of their own). It tracks `ILocalSymbol` only: `Events`
  (`:109`) reads `ILocalReferenceOperation` and stores `ISimpleAssignmentOperation` on a local; everything else,
  deconstruction targets and `out` arguments included, is walked for reads (the conservative side). `Excluded`
  (`:137`) drops `ref`/`using`/`const` locals and locals named in a lambda, local function, query, catch, filter or
  `finally` (`IsOpaque`, `:164`). Scratch run (2026-12-08): a parameter is an `IParameterReferenceOperation`,
  `path = "x"` a simple assignment to it, a capturing lambda only an `IFlowAnonymousFunctionOperation`, and
  `path ??= "d"` reads it in a `FlowCapture` first. `unused-parameter` (`UnusedParameterPattern.cs:106`) skips a
  parameter named at all, so a written-but-never-read one has no row today. `AnalyzeDataFlow(body)` gives the same
  answer (written inside, not in `DataFlowsIn`); the self-scan estimate used it, and tests can use it as an oracle.
- **`no-overlapping-overload`.** `override-keeps-defaults` and `params-on-override` (`OverridePatterns.cs:33`, `:54`)
  compare parameters with the overridden method, not with sibling overloads. No overlap.
- **`no-shadow`.** No live row. A record's positional property is not implicitly declared
  (`IsImplicitlyDeclared` is false), so a local named like it is a candidate; the exemption is for the positional and
  primary-constructor **parameters** themselves (they are not locals, so they never become candidates).
- **`no-write-only-property`.** A syntax test is wrong for overrides: `override string P { set { } }` has no `get`
  in its syntax and `GetMethod` is null, but `IPropertySymbol.IsWriteOnly` is false because the getter is inherited
  (scratch run). An interface's `{ set; }` property is `IsWriteOnly`. So the write-up's Syntax engine becomes Symbol.
- **`parameter-name-matches-base`.** `OverridePatterns.Overrides` (`OverridePatterns.cs:179`, private) yields each
  override with its overridden method; `Symbols.ImplementsInterface` (`Symbols.cs:115`) finds implementations. The
  compiler's own CS8826 (partial method parameter names differ) only appears at warning level 9999, not at qlcheck's
  default 4 (`CSharpCompilations.cs:70`), so partial methods are not covered elsewhere.
- **`unassigned-member`.** qlcheck compiles at the default warning level 4, and CS0649 ("never assigned to, and will
  always have its default value") is in `Compilation.GetDiagnostics()` (scratch run): for private, `readonly`,
  struct-typed, generic and attributed fields, across partial parts, and for `internal` fields; not for a field
  passed by `ref` or in a `[StructLayout]` struct. Nothing warns about a never-assigned auto-property. In
  nullable-enabled code the member also gets CS8618, the live `non-nullable-uninitialized`
  (`CompilationEngine.cs:14`). `NullablePattern.Apply` (`NullablePattern.cs:18`) is the model for reading
  diagnostics (`ctx.ErrorTrees`, `ctx.Includes`); `EntityTypes.IsEntity` (`Queries/EntityTypes.cs:19`) finds EF Core
  entities, whose private members EF sets by reflection. `field-readonly` (`SyntaxEngine.cs:38`) needs a constructor
  assignment and `unread-private-field` needs no reads, so neither reports a read-but-never-assigned field.
- **`unused-type-parameter`.** `UnusedParameterPattern.SignatureIsDictated` (`UnusedParameterPattern.cs:61`, private)
  is the list of signatures something else fixes (virtual, abstract, override, extern, partial, interface members,
  visible outside the assembly, event handlers, method groups); `DoesNothing` (`:97`) skips empty and throw-only
  bodies. Partial types mean a type parameter can be used in another file, so the write-up's Syntax engine becomes
  Symbol.
- **`use-value-keyword`.** No live row. Syntax is enough: `value` cannot be redeclared inside an accessor.

Theme-file claims now wrong: the engines of `auto-property`, `no-write-only-property` and `unused-type-parameter`
(Syntax there, Symbol here, for the reasons above); `argument-order` compares case-insensitively there, exactly here
(review #58); `unassigned-member` searches syntax for writes there, reuses CS0649 here (review #78);
`no-ignored-initial-value` also covers `catch` and `foreach` variables there, parameters only here (review #65).

## Design

Shared: every row skips generated code and includes test files (D19). `unassigned-member` skips files with compile
errors (it reads diagnostics, ADR 0003, as `NullablePattern`); the symbol rows judge only what binds (an unbound name
or error type is never a candidate). "Visible outside the assembly" is `Symbols.IsVisibleOutsideAssembly`.

### 1. `accessor-expected-field` (Symbol)

A property `P` of type `T` with an accessor whose only job is one field `F` declared in `T` (any part):
`get => F`, `get { return F; }` (also `this.F`), `set => F = value`, `set { F = value; }`, and, per D5, a setter
with other statements whose one field write is `F = value` or a call passing `ref F` and `value`
(`SetProperty(ref _f, value)`). Names are normalized by dropping a leading `_`, `m_`, `s_` or `t_` and comparing
case-insensitively. Reported when `norm(F) != norm(P)`, another property `Q` of `T` has `norm(Q) == norm(F)`, and a
field `G` of `T` has `norm(G) == norm(P)`. Not reported: computed accessors (`_width * _height`), member accesses
(`_items.Count`), a field no other property is named after, or a type with no field named after `P`.

Finding on `F` in the accessor; detail "Expected `G`." No replacement (D6).

### 2. `argument-exception-name` (Symbol)

`Queries/ParamNameArguments.Literals` (plan 34): an argument bound to a parameter named `paramName` of a
constructor or static method declared on `System.ArgumentException` or a type derived from it (D4):
`new ArgumentNullException("x")`,
`new ArgumentException(message, "x")`, `ArgumentOutOfRangeException.ThrowIfNegative(n, "x")`. Candidate when the
argument is a string literal whose text names no parameter in `ParamNameArguments.InScope`: the enclosing method,
constructor, operator, indexer or accessor (`value` in a setter), every enclosing lambda and local function, and the
type's primary constructor. A dotted or indexed name (`"options.Url"`, `"items[0]"`) counts when the part before the first `.` or
`[` is a parameter (D3). `nameof(...)` and non-literal arguments are not looked at (review #57: `nameof` misuse is not
this row's). Finding on the literal. No replacement.

### 3. `argument-order` (Symbol)

Each `IInvocationOperation` and `IObjectCreationOperation` (constructor initializers included). For each argument
that is positional (no `name:`), not an expanded `params` element, and syntactically an `IdentifierName` `n`: reported
when `n` is not the name of its own parameter, another parameter of the target has exactly the name `n` (ordinal), and
`n`'s type converts implicitly to that parameter's type (`Compilation.ClassifyConversion`), so swapping would compile.
Parameters come from `IArgumentOperation.Parameter`, so reduced extension calls line up. Recursive calls are not
exempt (D2). Finding on the argument; detail "`y` is passed as `x`; `Move` has a parameter named `y`."

### 4. `auto-property` (Symbol, redundant-code family)

A non-abstract, non-partial property with exactly two accessors, `get` returning `F` and `set` (or `init`) assigning
`value` to `F`, in block or expression form, where `F` is a private, non-`volatile`, attribute-free field of the same
type, of the same static-ness and of exactly the property's type, and every reference to `F` in every part of the
type is inside those two accessors (no other read or write, no `ref`/`out`, no `nameof(F)`). A field initializer is
allowed; it moves to the property (`{ get; set; } = 5`). Get-only wrappers over a `readonly` field are not candidates
(D7). Finding on the property identifier; no replacement, since the field must be deleted too. Like plan 19's rows it
is on by default.

Shared with `unassigned-member`: `Queries/MemberReferences.cs`, every reference to a field or property across all
parts of its type, each with its semantic model and a read/write kind. `UnreadPrivateFieldPattern.IsRead` and
`IsWriteOnly` move there unchanged.

### 5. `no-ignored-initial-value` (Flow, D11)

Reuse requires moving the pass out of `UnusedAssignmentPattern` into `Dataflow/Liveness.cs`:
- the live sets hold `ISymbol` (an `ILocalSymbol` or `IParameterSymbol`) instead of `ILocalSymbol`;
- `Events` also turns `IParameterReferenceOperation` into a read and `ISimpleAssignmentOperation` with an
  `IParameterReferenceOperation` target into a store;
- the pass returns the live-in set of each block as well as the dead stores, so a caller can ask what is live at
  the entry block (`graph.Blocks[0]`);
- `Excluded` takes a symbol predicate: `IsOpaque` applies to parameters as it does to locals, and parameters with a
  `RefKind` other than `None` are excluded;
- `unused-assignment` keeps reporting dead stores to locals only, with its trivial-initializer rule (D12).

Candidate: a parameter of `BodyGraph.Owner` (method, constructor, operator, accessor `value`, top-level `args`) with
`RefKind.None`, not excluded, that has at least one simple store in the graph and is not live at entry: no path reads
the incoming value. Bodies are filtered as `unused-assignment` does (an `=` token). Not reported: a parameter read on
any path before a store (`if (b) p = x; Use(p);`), `p = p.Trim()`, `p ??= d`, compound assignments and increments,
deconstruction and `out` targets (counted as reads), captured parameters, parameters of lambdas and local functions
(D12). Signatures something else fixes are not skipped: the fix (a new local) does not touch the signature. Finding on
the first store in source order.

### 6. `no-overlapping-overload` (Symbol)

For each method or constructor `A` with optional parameters, its required parameters (in order) are compared with the
full parameter list of every other member `B` of the same kind and name in the same type (all parts; inherited
overloads are not looked at, D18): same count, same types by `SymbolEqualityComparer` and the same ref kinds, and the
same type-parameter count. When they match, a positional call without the optional arguments binds to `B`, so `A`'s
defaults are only reachable through named arguments. `params` parameters are not optional and not counted. Finding on
`A`'s first optional parameter; detail names `B`'s signature.

### 7. `no-shadow` (Symbol)

Candidates: locals (declarators, `foreach`, `catch`, `using`, pattern and `out var` designations, deconstruction)
and parameters of lambdas, anonymous methods and local functions. Reported when the containing type has a field or
property with exactly the same name (ordinal), declared in the type or inherited and accessible (D13). Not reported:
an instance member when the candidate is in a static member or static local function (D13); method, constructor,
primary-constructor and record positional parameters (not candidates, review #69); `_` discards. Finding on the
candidate's identifier; detail names the member and its kind.

### 8. `no-write-only-property` (Symbol)

A property or indexer whose symbol `IsWriteOnly` (a `set` or `init` and no getter, inherited ones included). Skipped:
overrides (the getter, if any, is the base's) and implementations of an interface member
(`Symbols.ImplementsInterface`: the interface's declaration is reported instead). All accessibilities (D14). Finding
on the identifier (`this` for an indexer).

### 9. `parameter-name-matches-base` (Symbol)

A method, or indexer, whose base declaration is the overridden member (`OverridePatterns.Overrides`, made internal),
the interface member it implements (explicitly or implicitly), or its partial definition. Each parameter whose name
differs (ordinal) from the base parameter at the same position is reported. Skipped: a parameter named only with
underscores, and a member that implements two base declarations that disagree with each other (no single name fits),
D15. Base declarations from metadata count. Finding on the parameter; detail "The base declaration names it
`count`." No replacement: renaming the declaration alone would break uses in the body.

### 10. `unassigned-member` (Compilation, D8)

A `CompilationRow`. Fields: each CS0649 warning in `ctx.Diagnostics` on a reportable tree without errors, whose
field is private, has no attributes, and whose type is not an EF Core entity (D10). Auto-properties: each private
auto-property (no accessor bodies, no initializer) with no attributes, not partial, not on an entity type, that
`MemberReferences` shows is never written (no assignment, no object-initializer entry, no constructor assignment, no
deconstruction target) in any part of its type. Members CS8618 also reports are kept (D9). Finding on the field or
property identifier; detail gives the default it always has.

### 11. `unused-type-parameter` (Symbol)

A type parameter of a method, or of a non-public class, struct or record (D16), that no `IdentifierName` binds to in
the declaration (every part for a type: base list, constraints, members, attributes, `typeof`, `nameof`, `default`).
Methods are skipped when `Signatures.IsDictated` (the list moved out of `UnusedParameterPattern`, which then calls the
shared copy) or when the body does nothing (`DoesNothing`, moved with it). Interfaces and delegates are not looked at
(D16). Finding on the type parameter.

### 12. `use-value-keyword` (Syntax)

A `set`, `init`, `add` or `remove` accessor with a body or expression body in which no `IdentifierName` is `value`.
Skipped: a body that only throws (review #80), an empty block `{ }` (D17). Finding on the accessor keyword.

### Messages

| Row | Message |
|---|---|
| `accessor-expected-field` | This accessor uses the field of another property while a field named for this property exists. This is usually a copy-paste mistake: use the property's own field. |
| `argument-exception-name` | The `paramName` here names no parameter of this member, so the exception points the caller at an argument that does not exist. Pass `nameof(...)` of the argument that is wrong; if no argument is wrong, throw `InvalidOperationException` instead. |
| `argument-order` | This argument is named like a different parameter of the method it is passed to, so the arguments may be in the wrong order. Check the order; if it is right, pass the argument by name (`x: y`) to show it is meant. |
| `auto-property` | This property only reads and writes a private field that nothing else uses. Make it an auto-property (`{ get; set; }`, with the field's initializer if it has one) and remove the field. |
| `no-ignored-initial-value` | The value passed for this parameter is never read: every path overwrites it first, so the caller's argument is ignored. Store the new value in a local instead; if the parameter is not needed, remove it. |
| `no-overlapping-overload` | These optional parameters can never be left out: a call without them binds to another overload with exactly the required parameters, so their defaults are never used. Remove the defaults, or merge the two overloads. |
| `no-shadow` | This variable has the same name as a field or property of the type, so inside its scope the name means the variable, and a later edit can easily use one for the other. Rename the variable. |
| `no-write-only-property` | This property can be set but not read, which callers do not expect. Add a getter, or replace the property with a method (`SetPassword(value)`). |
| `parameter-name-matches-base` | This parameter's name differs from the overridden, implemented or partial declaration, so a call with a named argument compiles through one and fails through the other. Use the base declaration's name. |
| `unassigned-member` | Nothing assigns this private member, so it always holds its default value (`null`, `0`, `false`). Assign it where it should be set, or remove it and use the default directly. |
| `unused-type-parameter` | This type parameter is used nowhere in its declaration, so callers must name a type that changes nothing. Remove it. |
| `use-value-keyword` | This accessor never uses `value`, so what the caller passes is ignored. Use `value`; if the member should not be settable, remove the accessor. |

## Decisions

Resolved (user, revival review 2026-12-05), each row's Note:

| # | Check | Decision |
|---|---|---|
| 56 | `accessor-expected-field` | as planned; catches copy-paste bugs where `Width` reads `_height` |
| 57 | `argument-exception-name` | narrowed: only a `paramName` literal naming no parameter; the `nameof` half is `prefer-nameof` |
| 58 | `argument-order` | only an identifier named exactly like a *different* parameter, with compatible types |
| 59 | `auto-property` | redundant-code family; the field is used nowhere outside the two accessors (no `ref`/`out`) |
| 65 | `no-ignored-initial-value` | parameters only (not `out`/`ref`); reuse `unused-assignment`'s liveness pass (plan 12) |
| 68 | `no-overlapping-overload` | as planned; the optional overload can never be called with the default |
| 69 | `no-shadow` | locals and lambda/local-function parameters; primary-constructor and record positional parameters exempt |
| 71 | `no-write-only-property` | as planned (CA1044) |
| 74 | `parameter-name-matches-base` | as planned (CA1725) |
| 78 | `unassigned-member` | private fields and private auto-properties; attributed members skipped; fields may reuse CS0649 |
| 79 | `unused-type-parameter` | dead code; overrides and interface implementations exempt |
| 80 | `use-value-keyword` | as planned (S3237); bodies that only throw skipped |

Also resolved: `field-used-as-local` Deferred and 12 Checks Dropped (same review, #60-#77); plan 01's conventions
(revival = `checks.json` entry, engine row, fixture; fixtures compile; tests first) and its D9 (this is the one
follow-up plan for `api-design.md`).

Agreed with the recommendation (user, 2026-12-08):

- **D1. `argument-order` on qlcheck itself.** The rough scan gives 6 Findings, all in `RelationshipPattern.cs:28-34`:
  `DottedNames.Matches(name, dependency.Source)` where the lambda parameter `name` holds a *pattern* and `Matches` is
  `(string pattern, string name)`. Recommended: keep the review's rule and rename the lambda parameter to `pattern`
  in the row's step; the old name misleads. Alternative: report only swaps (argument *i* named like parameter *j*
  and argument *j* named like parameter *i*), which gives 0 here but misses `Resize(height, 100)`.
- **D2. Recursive calls.** `Gcd(b, a % b)` inside `Gcd(int a, int b)` is reported. Recommended: no exemption; the
  message's fix, `Gcd(a: b, b: a % b)`, states the intent. Alternative: skip calls to the enclosing method.
- **D3. Dotted `paramName`** (`"options.Url"`, `"items[0]"`). Recommended: accept when the part before the first `.`
  or `[` is a parameter (it names part of an argument). Alternative: report, as CA2208 does.
- **D4. Throw sites read.** Recommended: any constructor or static method of `ArgumentException` or a derived type
  with a `paramName` parameter (covers `ThrowIfNull(x, "y")`). Alternative: the write-up's three BCL constructors.
- **D5. `accessor-expected-field` and change-notifying setters.** Recommended: include setters with other statements
  whose single field write is `F = value` or `SetProperty(ref F, value)`; view models are where the copy-paste
  happens. Alternative: simple one-statement accessors only.
- **D6. No replacement for `accessor-expected-field`**: an automatic fix breaks a deliberate `Width => _height` (a
  rotated view). Recommended: message and detail only. Alternative: replace `F` with `G`.
- **D7. `auto-property` id and shape.** Recommended: keep the id `auto-property` (the review's, and Sonar's S2292
  name); report get/set and get/init pairs only, allowing a field initializer; leave get-only wrappers over a
  `readonly` field out ("two accessors" in the review). Alternatives: rename to `redundant-backing-field`; include
  get-only wrappers.
- **D8. `unassigned-member` engine.** Recommended: Compilation class, fields from CS0649 (the compiler's exact rule:
  `ref` arguments, partial parts, `[StructLayout]`), auto-properties from `MemberReferences`. Alternative: one Symbol
  pass mirroring `unread-private-field` for both, with every write shape listed by hand.
- **D9. Double Findings with `non-nullable-uninitialized`.** A non-nullable reference-type member never assigned gets
  CS8618 and CS0649. Recommended: report both; they state different facts, and suppressing this one would let an
  agent silence CS8618 with `?` and keep a member that is always null. Alternative: skip members CS8618 reports.
- **D10. EF Core entities.** EF sets private fields and private properties by reflection, without attributes.
  Recommended: skip members of types `EntityTypes.IsEntity` finds. Alternative: rely on the attribute rule only.
- **D11. `no-ignored-initial-value` class.** Recommended: Flow (the write-up's engine, and README's "control flow
  from the compiler's analysis"). Alternative: Symbol, beside `unused-assignment`, where plan 12 filed it.
- **D12. Reach of the shared pass.** Recommended: parameters of the body's owner only (lambda and local-function
  graphs are not walked, as for `unused-assignment`), and `unused-assignment` stays locals-only, so its Findings do
  not change. Alternatives: walk the sub-graphs; let `unused-assignment` also report dead stores to parameters.
- **D13. `no-shadow` reach.** Recommended: members declared in the type or inherited and accessible; skip instance
  members when the variable is in a static context, where the member cannot be meant. Alternative: the write-up's
  `ContainingType.GetMembers(name)` only, static contexts included.
- **D14. `no-write-only-property` visibility.** Recommended: all accessibilities, as the write-up says; a value that
  cannot be read back surprises inside the assembly too. Alternative: visible outside the assembly (CA1044's default).
- **D15. `parameter-name-matches-base` exceptions.** Recommended: skip underscore-only names (a deliberate "unused",
  as `unused-parameter` honours) and members implementing two declarations that disagree. Alternative: report both.
- **D16. `unused-type-parameter` scope.** Recommended: methods, and non-public classes, structs and records; skip
  interfaces and delegates (marker shapes like `IRequest<TResponse>` carry a type parameter on purpose) and methods
  visible outside the assembly (removing a type parameter breaks callers, as `unused-parameter` reasons).
  Alternatives: methods only (no phantom-type risk at all); public methods too.
- **D17. Empty accessors.** `event EventHandler E { add { } remove { } }` and `set { }` are deliberate no-ops,
  usually for an interface. Recommended: skip empty blocks. Alternative: report them.
- **D18. `no-overlapping-overload` scope.** Recommended: methods and constructors (the same overload rule), extension
  methods within one static class, overloads in the same type only (inherited ones bind differently). Alternative:
  methods only, as the write-up says.
- **D19. Generated and test code.** Recommended: skip generated code in all 12 rows (`GeneratedFiles.IsGenerated`,
  plan 21 D2: nobody edits it, and `.Designer.cs` files shadow and wrap fields freely); include test files (plan 19
  D7: swapped `expected`/`actual` and shadowing are as real in tests). Alternative: skip test files for
  `argument-order` and `no-shadow`.

## Implementation steps (one commit each, test-first)

Each step: pattern and unit tests, the row with its class, the `checks.json` message, bad and good fixtures in
`fixtures.json`, counts +1 in `CatalogTests.cs`/`QlcheckAppTests.cs`, a generated-file case that is not reported
(D19), and the self-scan Findings of that row fixed.

1. **`argument-exception-name`** (S). Red: `new ArgumentOutOfRangeException("amout")` in `Pay(int amount)`;
   `new ArgumentException("m", "x")`; `ThrowIfNegative(n, "count")` with no `count`; `"Value"` in a setter;
   a stub `MyArgException(string paramName)`. Not reported: a literal naming a method, constructor, lambda,
   local-function, indexer or primary-constructor parameter; `"value"` in a setter; `"options.Url"` with an `options`
   parameter; `nameof(Other)`; `new ArgumentException("free text")` (a message, not a `paramName`). Green: Symbol.
2. **`use-value-keyword`** (S). Red: `set => _size = 10`, `set { _x = 0; }`, `init => _y = 1`, `add { _h = null; }`.
   Not reported: a setter using `value`, `set => throw new NotSupportedException()`, `set { }`, `add { } remove { }`,
   an auto-property. Green: Syntax.
3. **`no-write-only-property`** (S). Red: `public string Password { set { ... } }`, a private one, an `init`-only
   property with a body, a set-only indexer, an interface's `{ set; }`. Not reported: get and set, an override with
   only a setter over a base with a getter, an implementation of the interface's set-only member. Green: Symbol.
4. **`Queries/MemberReferences.cs`.** Red: references of a field across two parts of a partial type, each read or
   write kind (assignment, `out`, `ref`, increment as a statement, compound assignment, object-initializer entry,
   `nameof`). Green: the query; `UnreadPrivateFieldPattern` uses it and its tests stay green.
5. **`auto-property`** (S). Red: block and expression-bodied get/set over `_age`, get/init, a static pair, a field
   with an initializer. Not reported: a field also read in a method, passed by `ref`, used in `nameof`, written in a
   constructor, of a different type, `volatile` or attributed; a get-only wrapper; a setter that also notifies.
   Green: Symbol.
6. **`unused-type-parameter`** (S-M), with `Queries/Signatures.cs` (`IsDictated`, `DoesNothing` moved from
   `UnusedParameterPattern`, whose tests stay green). Red: `void Log<T>(string m)` private; an internal class
   `Box<T>` with no use of `T`. Not reported: `T` in a parameter, return, constraint of another type parameter,
   `typeof(T)`, `default(T)`; `T` used only in a second part of a partial class; a public method; an override,
   interface implementation, virtual or abstract method; an interface `IRequest<T>`; a throw-only body. Green:
   Symbol.
7. **`parameter-name-matches-base`** (M). Red: an override renaming `count` to `n`; an implicit and an explicit
   interface implementation renaming; a partial method's implementation part renaming; an override of
   `object.Equals(object? obj)` named `other`. Not reported: same names, a parameter named `_`, a method implementing
   two interface members that disagree. Green: Symbol; `OverridePatterns.Overrides` becomes internal. Fix qlcheck's
   `CSharpLanguage.Execute` parameter `loaded` to `files`.
8. **`accessor-expected-field`** (M). Red: `Width { get => _height; }` with `_width` and `Height` present; the setter
   form; `m_height`; `this._height`; a setter `{ _height = value; OnPropertyChanged(); }`; `SetProperty(ref _height,
   value)`. Not reported: `Width => _width`; `Area => _width * _height`; `Size => _length` with no `_size` field;
   `Width => _height` when no property is named `Height`. Green: Symbol.
9. **`argument-order`** (M). Red: `Move(y, x)`; `Resize(height, 100)` for `Resize(int width, int height)`;
   `new Point(y, x)`; a reduced extension call; `: base(y, x)`; `Gcd(b, a % b)` (D2). Not reported: `Move(x, y)`;
   `Move(x: y, y: x)`; an argument `Y` (case differs); `Find(y, 0)` for `Find(object x, DateTime y)` with a
   `string y` (it does not convert to `DateTime`); `params` elements. Green: Symbol. Rename the lambda parameter in
   `RelationshipPattern.cs:28-34` (D1).
10. **`no-overlapping-overload`** (M). Red: `Save(string p)` and `Save(string p, bool force = false)`; the same with
    constructors; two optionals over a one-parameter sibling; overloads split across partial parts. Not reported:
    different types (`Save(object p)`), a `ref` difference, a `params` array, an overload only in a base type,
    different type-parameter counts. Green: Symbol.
11. **`no-shadow`** (M). Red: a local `count` with a field `count`; a `foreach` variable, a `catch` variable, an
    `out var`, a pattern variable and a lambda parameter named like a field; a local named like a record positional
    property; a local named like an inherited `protected` field. Not reported: `_count` vs `count`; `Count` vs
    `count`; a primary-constructor or record positional parameter; a method or constructor parameter; an instance
    field from a static method; a `private` base field. Green: Symbol.
12. **`unassigned-member`** (M). Red: a private field only read (CS0649); a `readonly` one; one in a partial type
    read from the other part; a private `{ get; }` auto-property never assigned; a non-nullable one in
    nullable-enabled code (both rows report, D9). Not reported: a field assigned in a constructor, initialized, or
    passed by `ref` or `out`; an internal field; `[DataMember]`/`[JsonInclude]` members; a field of a `[StructLayout]`
    struct; a private field of an EF entity (EF Core stubs); a file with errors. Green: `CompilationRow`
    (Compilation class).
13. **`Dataflow/Liveness.cs`.** Red: a parameter's liveness at entry for `path = "x"; Write(path);` (not live),
    `if (b) path = "x"; Write(path);` (live), `path = path.Trim()` (live). Green: move the pass, generalize it to
    `ISymbol`, add parameter reads and stores; `unused-assignment` gives the same Findings (its tests unchanged).
14. **`no-ignored-initial-value`** (M). Red: `Save`'s `path`; both branches of an `if` overwrite before a read; a
    setter's `value` overwritten; `void Set(int x) => x = 3;`; a public method (not skipped). Not reported: a read
    on one path first; `p = p.Trim()`; `p ??= d`; `p += 1`; `(p, q) = t`; `int.TryParse(s, out p)`; a parameter a
    lambda captures; a parameter touched in a `catch`; `ref` and `out` parameters; a lambda's own parameter. Green:
    Flow (D11).
15. **Self-scan and docs.** `./run .` gives 0 Findings (the 7 expected were fixed in steps 7 and 9); record any
    others found in test files and fix them. README counts +12 (Symbol +9, Syntax +1, Flow +1, Compilation +1, or as
    D8/D11 decide); `01-placeholders/api-design.md` headings of the 12 sections get "- revived by plan 28"; plans
    index row; plan done.
