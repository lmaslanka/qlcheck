# Plan 23: keywords and enums: a shadowed `field`, `[Flags]` enums, `this is Derived`

Status: Done 2026-12-08 (agreed 2026-12-08, drafted 2026-12-08) · Depends on: 22 (previous plan in the revival chain)

## Progress

- **Step 1, `FlagsEnums` and `flags-initialized`:** `Queries/FlagsEnums.cs` (`IsFlags` by symbol, `Bits` masked to
  the underlying size, `Defined`). `FlagsPatterns.Initialized` (Syntax) reports each member without a value after
  the first (D2) in an enum with a `Flags` attribute. Self-scan 0 after rewriting three test literals.
- **Step 2, `flags-none`:** `FlagsPatterns.None` (Symbol) reports the first zero-valued member of a `[Flags]` enum
  whose zero members include none named `None`. The enumeration of the file's `[Flags]` enums with their members is
  shared (`FlagsEnumsIn`) for step 3. Self-scan 0.
- **Step 3, `flags-attribute-only-flags`:** `FlagsPatterns.OnlyFlags` (Symbol), per initialized non-zero member:
  (a) bits no single-bit member defines, with the bits in the detail ("It uses bits 0x4 and 0x10, ..."); else (b)
  several bits with no member named in the initializer, replacement the OR of the single-bit members (first of two
  sharing a bit). Skipped: all-ones (`FlagsEnums.AllBits`, D4), enums with a `...Mask` member (D5). Found while
  self-scanning: the live `loop-more-than-once` reports any `for` whose condition compares with the literal `0`
  (`for (...; rest != 0; ...)`), a false positive left for a later plan; the loop here is a `while`. Self-scan 0.
- **Step 4, `no-bitwise-non-flags`:** `BitwiseNonFlagsPattern` (Symbol) reports `&`, `|`, `^` and their compound
  assignments whose operation type is an enum (or `Nullable<>` of one) without `[Flags]` declared in source (D3),
  once per chain (the outermost, through parentheses), and `HasFlag` on one (D6); detail "`Color` has no
  `[Flags]`.". New `Symbols.WithoutNullable`, now also used by plan 22's `DateTimeKeyPattern` and
  `BlazorQueryParamPattern`. Self-scan 0.
- **Step 5, `no-is-this`:** `IsThisPattern` (Symbol) starts from each `this` (through parentheses) tested by `is`,
  `as`, an `is` pattern or a `switch` statement or expression, and reads the tested types from the top-level pattern
  (type, declaration, recursive, `not`, `and`/`or`; property subpatterns ignored). Reported when one is a class
  deriving from the containing type and not nested in it (D8). Finding on the `is`/`as` expression or the switch's
  `this`. Self-scan 0.
- **Step 6, `escape-field-keyword`:** `FieldKeywordPattern` (Symbol) reports a `FieldExpressionSyntax` where
  `LookupSymbols(position, "field")` finds a member (own or inherited), local or parameter, with replacement `@field`
  (D1) and a detail naming it ("Before C# 14 it was the field `C.field`."); a C# 13 tree has no `FieldExpression`, so
  nothing is reported there. Self-scan 0.
- **Step 7, self-scan and docs:** `./run .` gives 0 Findings. README 364 Checks (Syntax 167, Symbol 130). The six
  headings in `01-placeholders/keywords-enums.md` say "revived by plan 23". Plans index row.

## Goal

Revive the six Revive rows of `01-placeholders/keywords-enums.md` (revival review #36, #39-43). Each was removed in
plan 01 as a name-only placeholder that was dead or noisy:

1. **`escape-field-keyword`**: since C# 14, `field` inside a property accessor means the property's backing field.
   Where a member, local or parameter named `field` exists, the same text used to mean that symbol, and the meaning
   changes without an error.
2. **`flags-attribute-only-flags`** (widened): a `[Flags]` member whose value uses a bit no single-bit member defines,
   or a multi-bit value written as a number instead of an OR of members.
3. **`flags-initialized`**: a `[Flags]` member without an initializer gets the next integer, not the next bit.
4. **`flags-none`**: the zero member of a `[Flags]` enum is not named `None`.
5. **`no-bitwise-non-flags`**: `&`, `|`, `^` on an enum without `[Flags]`, whose values are not bits.
6. **`no-is-this`**: `this is Circle` in `Shape`: a base type that tests for its own subtypes instead of using
   virtual dispatch.

```csharp
[Flags] enum Perm
{
    Nothing = 0,     // flags-none: name it None
    Read = 1,
    Write = 2,
    Exec,            // flags-initialized: Exec is 3, the same as Read | Write
    ReadWrite = 3,   // flags-attribute-only-flags: write Read | Write
}
enum Color { Red, Green }
var c = Color.Red | Color.Green;   // no-bitwise-non-flags: Red | Green == Green
class Shape
{
    int field;
    public int P { get => field; }   // escape-field-keyword: C# 14 reads the backing field
    public double Area() => this is Circle c ? c.R * c.R : 0;   // no-is-this
}
```

Acceptance:
- Red-first tests for each reported and skipped shape below; compiling bad and good fixtures for all six rows (plan 01
  D3, guards G1 and G3).
- Counts +6: Symbol +5, Syntax +1 (`flags-initialized`).
- Self-scan recorded, expected 0: qlcheck's one `[Flags]` enum (`TaintLabel`, `Dataflow/TaintLabel.cs:7`) has
  `None = 0` and initialized single-bit members; its bitwise operations are on `[Flags]` enums (`TaintLabel`,
  `StringSplitOptions`, `UnixFileMode`, `BindingFlags`); it has no `this is` and no `field` in a property accessor.

## Current state

- **Out of scope:** `enum-not-reserved` (#34, Drop: usually mirrors a wire or file format on purpose) and
  `escape-extension-keyword`, `escape-partial-return`, `escape-scoped` (#35, #37, #38, Drop: the compiler rejects them
  and they are vanishingly rare). `null-forgiving-needs-nullable` was revived by plan 21, `redundant-null-forgiving`
  by plan 19.
- **Ids:** none of the six is in `checks.json`. Related live rows: `enum-int32`, `enum-name`, `enum-name-suffix`
  (`SyntaxEngine.cs:29-31`, declarations only), `no-useless-bitwise` (`SyntaxEngine.cs:121`, `x & x` by text),
  `redundant-type-test` (`SymbolEngine.cs:100`, a test for the value's own type or a base) and `simplify-type-check`
  (`SymbolEngine.cs:105`, `GetType() == typeof(T)`). None reports these shapes.
- **Each project parses with its own language version** (plan 33: `<LangVersion>`, else the target framework's
  default; files outside a project as C# 14). In a C# 14 project `field` inside a property accessor is always a
  `FieldExpressionSyntax`, never an `IdentifierName`: the theme file's matcher (Syntax engine, `IdentifierName`
  `field` under an accessor) would find nothing. In a C# 13 or older project it is an `IdentifierName` that binds to
  the member, which is correct there, so the row finds nothing in such projects either: it reports only where the
  meaning has really changed. Checked with Roslyn 5.9 (qlcheck's version), 2026-12-08, for C# 14:

  | In a property accessor | Parsed as | Binds to | C# 14 compiler |
  |---|---|---|---|
  | `get => field;` with a field `int field;` in the type | `FieldExpression` | the backing field | CS9258 warning |
  | `get => this.field;` or `get => @field;` | `IdentifierName` | the member | nothing |
  | `int field = 1; return field;` | `FieldExpression` | the backing field | CS9273 error on the local, CS9258 on the use |
  | `(int field) => field` in a lambda inside the accessor | `FieldExpression` | the backing field | CS9273 + CS9258 |
  | `field()` with a method `field()` in the type | `FieldExpression` | the backing field | CS9258 + CS0149 |
  | `get => field;` with no symbol named `field` | `FieldExpression` | the backing field | nothing (intended C# 14) |

  `model.LookupSymbols(position, name: "field")` at a `FieldExpression` returns the shadowed member, local or
  parameter, and nothing when there is none: exactly the CS9258 cases. qlcheck surfaces only nullable compiler
  warnings (plan 02), so CS9258 reaches nobody today.
- **Flags:** no query reads `[Flags]` yet (`Patterns.cs:13` is only the `Flags` name suffix). `Shapes.HasAttribute`
  (`Queries/Shapes.cs:185`) matches `[Flags]`, `[FlagsAttribute]` and `[System.Flags]` by name;
  `Symbols.QualifiedName` (`Queries/Symbols.cs:78`) gives `System.FlagsAttribute` for the symbol test.
- **Enums from project references are metadata.** `ProjectReferences.AddProjectOutput` (`ProjectReferences.cs:137`)
  loads a referenced project's built DLL, so an enum from a sibling project of the scanned repository has no source
  location in this compilation (D3).
- **Type tests:** `RedundantTypeTestPattern.Read` (`RedundantTypeTestPattern.cs:35`) already reads `is T`,
  `is not T` and `is T t` from the operation tree; `no-is-this` takes the same approach.
- Helpers: `GeneratedFiles.IsGenerated` (`GeneratedFiles.cs:14`), `ctx.IsTestFile` (`WalkContext.cs:43`),
  `ctx.ReportWith` / `ctx.ReportCustom` (`WalkContext.cs:85-91`).
- **Theme-file claims now wrong:** `escape-field-keyword` is not a Syntax row over `IdentifierName` (above);
  `no-is-this` is Symbol, not Syntax (review); `flags-attribute-only-flags` is wider than the write-up (review).

## Design

Shared for all six: generated code is skipped (`GeneratedFiles.IsGenerated`, as plan 21, D2); test files are included.

### Shared: `Queries/FlagsEnums.cs`

- `IsFlags(INamedTypeSymbol)`: an enum carrying `System.FlagsAttribute`, by qualified name.
- `Bits(IFieldSymbol)`: the member's constant as a `ulong`, masked to the underlying type's size, so `-1` on an `int`
  enum is `0xFFFFFFFF`.
- `Defined(INamedTypeSymbol)`: the OR of every single-bit member value.

### 1. `escape-field-keyword` (Symbol)

- **Candidate:** a `FieldExpressionSyntax` where `LookupSymbols(node.SpanStart, name: "field")` is not empty: a
  field, property, method or event of the type or a base, a local, or a parameter of a lambda or local function
  inside the accessor (review: "report only when a member or local named `field` exists").
- **Skipped:** `this.field` and `@field` (they parse as `IdentifierName` and bind to the member); `field` with no
  symbol of that name in scope (the intended C# 14 keyword); `field` outside property accessors (indexers, methods).
- **Compile errors:** judged anyway. The binding is fixed by syntax, and the local and lambda-parameter shapes are
  CS9273 errors in a C# 14 project: real build errors, the shapes this row explains.
- **Finding** on the `field` token, replacement `@field` (D1); the detail names the symbol it meant ("the field
  `Shape.field`", "the local `field`").

### 2. `flags-attribute-only-flags` (Symbol)

For each member of a `[Flags]` enum declared in the file, with a non-zero value:
- **(a) undefined bit:** `Bits(member) & ~Defined(enum)` is not zero. Detail: "uses bit 0x4, which no single-bit
  member defines". No replacement.
- **(b) number instead of members:** otherwise, more than one bit is set and the initializer names no member of the
  same enum (`ReadWrite = 3`, `= 0b11`, `= 1 | 2`). Replacement: the OR of the single-bit members that make up the
  value, in declaration order (`Read | Write`), taking the first member when two share a bit.
- **Skipped:** zero members; an all-ones value (`~0`, `-1`, `uint.MaxValue`), which means "every flag, also future
  ones" (D4); a member without an initializer (`flags-initialized` reports it); every member of an enum that has a
  member named `...Mask` (D5).
- **Finding** on the initializer's value expression, one per member.

### 3. `flags-initialized` (Syntax)

- **Candidate:** an `EnumMemberDeclarationSyntax` with no `EqualsValue` in an enum for which
  `Shapes.HasAttribute(enum, "Flags")` holds. Syntax is enough: an implicit value needs no model, and a user type
  named `Flags` on an enum is not a real risk.
- **Skipped:** the first member (D2): its implicit value is 0, which is what a flags `None` should be.
- **Finding** on the member's identifier. No replacement: the right bit is the author's choice.

### 4. `flags-none` (Symbol)

- **Candidate:** a `[Flags]` enum declared in the file with at least one zero-valued member, none of them named
  `None`. The first zero member is reported.
- **Skipped:** an enum with no zero member (the name rule has nothing to say).
- **Finding** on the member's identifier. No replacement: renaming touches every use, and public enums are API.

### 5. `no-bitwise-non-flags` (Symbol)

- **Candidate:** an `IBinaryOperation` with `And`, `Or` or `ExclusiveOr`, or an `ICompoundAssignmentOperation` with
  those operators, whose operands are an enum type (or `Nullable<>` of one) that is not `IsFlags` and is declared in
  this compilation's source (`Locations.Any(l => l.IsInSource)`, D3). Also `HasFlag` called on such an enum (D6).
- **Skipped:** enums from referenced assemblies and project references (review; D3); `[Flags]` enums; operations
  after a cast to an integer (`(int)e & 1` is not an enum operation).
- **Finding** on the outermost operation of a chain (`A | B | C` gives one Finding). The detail names the enum.

### 6. `no-is-this` (Symbol)

- **Candidate:** a type test whose operand is `this` (`IInstanceReferenceOperation`), for a type `T` that derives,
  by class inheritance and compared by `OriginalDefinition`, from the containing type: `this is T`, `this is not T`,
  `this is T t`, `this is T { ... }`, `this as T`, and a `switch` statement or expression on `this` with a `T` arm
  (D7).
- **Skipped:** interface types (review); the containing type itself or a base (`redundant-type-test`'s territory);
  type parameters; a `T` nested inside the containing type, the closed-hierarchy idiom (`abstract record Result {
  sealed record Ok : Result; ... }` with `this switch`) (D8).
- **Finding** on the `is` or `as` expression, or on the `switch`'s governing `this` (one per switch). No replacement.

### Messages

| Row | Message |
|---|---|
| `escape-field-keyword` | Since C# 14, `field` in a property accessor means the property's backing field, not the member, local or parameter named `field` it meant before. Write `@field` (or `this.field`) to keep the old meaning, or rename that symbol if the backing field is meant. |
| `flags-attribute-only-flags` | This `[Flags]` value is not a combination of the enum's single-bit members. Give every flag its own bit and write combined values as an OR of members (`Read \| Write`). If the enum is not a set of flags, remove `[Flags]`. |
| `flags-initialized` | Give each member of a `[Flags]` enum an explicit value. Without one it gets the previous value plus one, which is usually not a new bit (`Exec` after `Write = 2` is 3, so it means `Read \| Write`). |
| `flags-none` | Name the zero member of a `[Flags]` enum `None`: zero means no flag is set, and `None` is the name callers expect to test against and to see in `ToString()` output. |
| `no-bitwise-non-flags` | Do not combine or mask values of an enum without `[Flags]`: its members are sequential numbers, not bits, so `Red \| Green` can equal another member. Add `[Flags]` and give each member its own bit, or compare values with `==`. |
| `no-is-this` | Do not test `this` for a derived type: the base class then has to know every subclass, and a new one is silently missed. Move the behaviour into a virtual or abstract member that each subclass overrides. |

## Decisions

Resolved:

- **`escape-field-keyword` is revived** for the silent C# 14 meaning change, reported only when a member or local
  named `field` exists (user, revival review 2026-12-05).
- **`flags-attribute-only-flags` is widened:** (a) a value using a bit no single-bit member defines, (b) a multi-bit
  value written as a numeric literal instead of an OR of members (user, revival review 2026-12-05).
- **`flags-initialized` and `flags-none` are revived as planned** (user, revival review 2026-12-05).
- **`no-bitwise-non-flags` covers only enums declared in the scanned source;** enums from referenced assemblies are
  skipped (user, revival review 2026-12-05).
- **`no-is-this` is a Symbol row** that reports only a `T` deriving from the containing type; interface tests are not
  reported (user, revival review 2026-12-05).
- **`enum-not-reserved`, `escape-extension-keyword`, `escape-partial-return` and `escape-scoped` are dropped** (user,
  revival review 2026-12-05).
- **One theme file per plan, S-sized Checks first** (plan 01, D9); **fixtures compile and `good` is not an empty
  template** (plan 01, D3: guards G1 and G3).

Agreed with the recommendation (user, 2026-12-08):

- **D1. `escape-field-keyword` replacement.** Recommended: `@field`, which keeps the meaning the code had before C# 14
  for a member, a static, a local and a parameter alike, as the compiler's CS9258 text suggests. Alternative:
  `this.field`, which fails for statics, locals and parameters; or no replacement, since new C# 14 code that has a
  member named `field` may mean the backing field (the message covers that case).
- **D2. `flags-initialized` and the first member.** Recommended: skip the first member, whose implicit value is 0
  (`[Flags] enum P { None, Read = 1 }` is correct). Alternative: report every member without an initializer, as the
  original message says.
- **D3. "Declared in the scanned source".** Recommended: in this compilation's source only. Project references load
  the other project's built DLL (`ProjectReferences.cs:137`), so a sibling project's enum is skipped where it is used,
  but every use inside its own project is still checked. Alternative: also accept enums from project-reference
  assemblies whose project lies under the scanned root, which needs a mapping from reference to project.
- **D4. An all-ones member** (`All = ~0`, `-1`, `uint.MaxValue`). Recommended: skip it in (a): it means "every flag,
  including future ones", a common and deliberate idiom. Alternative: report it, pushing `All = Read | Write | ...`,
  which must be updated with each new flag.
- **D5. Packed-field `[Flags]` enums** (`System.Reflection.MethodAttributes`: `MemberAccessMask = 7`, `Private = 1`,
  `Assembly = 3`). Their multi-bit values are numbers inside a field, not combinations, so (b) would advise the wrong
  OR. Recommended: skip every member of a `[Flags]` enum that has a member whose name ends in `Mask`. Alternative:
  report and let the user suppress.
- **D6. `HasFlag` on an enum without `[Flags]`.** Recommended: report it under `no-bitwise-non-flags`: it is the same
  bit test as `(e & X) == X`, and the removed placeholder matched `HasFlag`. Alternative: operators only, as the
  write-up says.
- **D7. Forms of `no-is-this`.** Recommended: `is` (type, negated, declaration and recursive patterns), `as`, and a
  `switch` on `this`; all are the same type dispatch. Alternative: `is` only, as the write-up says.
- **D8. The closed-hierarchy idiom.** C# has no discriminated unions; an abstract base with nested sealed subtypes and
  `this switch` (or `this is Ok`) is the common substitute and is deliberate. Recommended: skip a `T` nested inside
  the containing type. Alternative: also skip a containing type whose constructors are all private; or report every
  case.

## Implementation steps (one commit each, test-first)

1. **`FlagsEnums` and `flags-initialized`.** Red (query): `[Flags]`, `[System.Flags]` and `[FlagsAttribute]` enums are
   flags, a user `Flags` attribute is not; `Bits` masks `-1` on `int` and `long` enums; `Defined` ignores multi-bit
   and zero members. Red (row): `Write` after `Read = 1` and every uninitialized member after the first are reported;
   the first member with no initializer, a fully initialized `[Flags]` enum and an enum without `[Flags]` are not.
   Green: query, pattern, row (Syntax class), message, bad and good fixtures, counts +1.
2. **`flags-none`.** Red: `Nothing = 0` and an implicit zero `Empty` are reported, once per enum when two zero
   members exist; `None = 0`, `None` implicit, `Default = None` beside `None`, an enum with no zero member, and an
   enum without `[Flags]` are not. Green: pattern, row (Symbol class), message, fixtures, counts +1.
3. **`flags-attribute-only-flags`.** Red: `Odd = 5` with bits 1 and 2 defined (a, with the bit in the detail);
   `ReadWrite = 3`, `= 0b11` and `= 1 | 2` (b, replacement `Read | Write`); `long` and `byte` enums. Not reported:
   `All = Read | Write`, `None = 0`, `All = ~0`, `-1`, single bits, a member without an initializer, an enum with a
   `...Mask` member, an enum without `[Flags]`. Green: pattern, row (Symbol), message, fixtures, counts +1.
4. **`no-bitwise-non-flags`.** Red: `Color.Red | Color.Green`, `c &= Color.Red`, `a ^ b`, a `Color?` operand,
   `c.HasFlag(Color.Red)`, an enum declared in another file of the compilation; `A | B | C` gives one Finding. Not
   reported: a `[Flags]` enum, `BindingFlags` and other metadata enums, `(int)c & 1`, a generated file. Green:
   pattern, row (Symbol), message, fixtures, counts +1.
5. **`no-is-this`.** Red: `this is Circle`, `this is not Circle`, `this is Circle c`, `this is Circle { R: > 0 }`,
   `this as Circle`, `this switch { Circle c => ... }` and `switch (this) { case Circle: ... }` in `Shape`, with
   `Circle` a top-level subclass. Not reported: `this is IShape`, `this is Shape`, `this is object`, a type parameter,
   `other is Circle`, a `Circle` nested in `Shape`. Green: pattern, row (Symbol), message, fixtures, counts +1.
6. **`escape-field-keyword`.** Red: `get => field` with a field, a property, a method or an inherited protected field
   named `field`; a local and a lambda parameter named `field` (the file has CS9273 errors and is still judged); the
   replacement is `@field` and the detail names the symbol. Not reported: `this.field`, `@field`, `field` with no
   symbol of that name, a method parameter `field` outside accessors, a generated file, the same code in a `net9.0`
   (C# 13) project. Green: pattern, row (Symbol),
   message, fixtures (`bad` with a member `field`, `good` with `this.field`), counts +1.
7. **Self-scan and docs.** `./run .` and record the count (expected 0); README counts +6 (Symbol +5, Syntax +1); the
   six section headings in `01-placeholders/keywords-enums.md` get "- revived by plan 23"; plans index row; plan done.
