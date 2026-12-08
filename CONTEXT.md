# Qlcheck

A CLI that reports code-state Findings so an AI agent can put a repository into a proper state.

## Language

**Check**:
A named inspection of source that emits Findings. It belongs to one Language.
_Avoid_: Rule, lint, analyzer

**Constraint**:
One declared statement of intended architecture, written by a human in the repository's architecture file: a component must not use another, a component is only used by certain others, or components under a prefix must not form a cycle. A component is a namespace or a type, named by its dotted name. A Finding reports a reference that breaks a Constraint.
_Avoid_: Rule, policy, layer rule

**Architecture file**:
The repository's `.qlcheck_architecture`, at the git root: the Constraints a human declared. Only a human edits it; an agent fixes the code instead.
_Avoid_: architecture config, rules file

**Copy**:
One place where duplicate code appears. Each copy gets its own Finding, which names the other copies.
_Avoid_: occurrence, instance

**Disabled check**:
A Check turned off for a directory tree (up to the whole repository), so it emits no Findings for files there unless it is asked for by name.
Only a human disables a Check, as a lasting policy. An agent never disables one to make its Findings go away.
_Avoid_: Skipped check, excluded check, ignored check

**Opt-in check**:
A Check off by default, because it asks for a design choice rather than finding a defect (`testable-clock` wants an injected `TimeProvider`). It counts as a Disabled check at the repository root: `!id` in a `.qlcheck_disable` turns it on for a directory tree, and `--check <id>` runs it alone.
_Avoid_: optional check, extra check

**Duplicate code**:
A sequence of statements, at least the threshold size, that appears in another place with the same shape. Identifiers may be renamed consistently; literals must match. Boilerplate such as member lists and runs of similar one-line statements doesn't count. When every copy is a whole method body, it is an identical method instead.
_Avoid_: clone (in messages), copy-paste

**Finding**:
One reported problem for an agent to fix. It has a stable ID.
_Avoid_: Violation, diagnostic, issue, error

**Language**:
A kind of file qlcheck can parse and inspect: a programming language (C#) or a configuration format (JSON settings, `.env`, YAML, XML config). A Check runs only on files of its Language.
_Avoid_: dialect, plugin, file kind

**Lookup**:
A call that fetches one object by a criterion: `First`, `Single`, `Last` and their `...OrDefault` forms on `Enumerable` or `Queryable`, their `...Async` forms in EF Core, and `Find`/`FindAsync` on `List<T>`, `Array`, `DbSet<T>` and `DbContext`.
_Avoid_: query, fetch

**Required lookup**:
A Lookup whose absence is a bug: corrupted data, misconfiguration, a broken invariant. When exactly one object must match, it is written with `Single` (or `SingleAsync`), which throws when there is none or more than one.

**Optional lookup**:
A Lookup whose absence is a valid state. It uses an `...OrDefault` form, and the caller branches on null and does something it can act on.

**Magic literal**:
A numeric or string literal used two or more times in one file that should be a named const or enum member. Messages, long strings, SQL, and literals in attributes, consts or collections don't count.
A **shared** magic literal is the same value fed to the same target (parameter, field, property or indexer) in another file, or a value that already has a const used for that target.

**Never-null result**:
The result of a method that cannot return null. Either the method is declared, with nullable annotations, to return a non-nullable value; or it has no nullable annotations, cannot be overridden, and is an iterator or returns only new objects, empty collections and other never-null results. A method annotated as possibly returning null never has a never-null result, whatever its body does today. Checking a never-null result for null is redundant.
_Avoid_: non-null return, safe result

**Nullable finding**:
A Finding from the compiler's own nullable-reference warnings (`null-dereference`, `nullable-argument`, `nullable-return`, `nullable-assignment`, `non-nullable-uninitialized`). Reported only where the compiler would warn and the file has no compile errors.
_Avoid_: null warning, nullability issue

**Sink**:
A place where untrusted data does harm: an argument, property or constructor parameter of a specific API (`DbCommand.CommandText`, `Process.Start`'s file name), or a shape such as an array's size. Each taint Check watches its own sinks.
_Avoid_: target, dangerous call

**Source**:
Where untrusted data enters a method: request input, console input, and, for the Checks that count them, the parameters of a method other assemblies can call. A value is tainted when it comes from a source and has not passed a barrier.
_Avoid_: input, origin

**Barrier**:
Code that makes untrusted data safe for a sink: a sanitizer that changes the value (`int.Parse`, `Path.GetFileName`, an encoder) or a guard that proves something about it on one branch (an allow-list check, `Url.IsLocalUrl`). A user's own validation method is not a barrier.
_Avoid_: sanitization, validation, filter

**String concatenation**:
Joining strings with `+` or `string.Concat`. Use interpolation instead.

**Tangle**:
Components under a `no-cycles` Constraint that depend on each other in a cycle. It is reported at its weakest link, the dependency with the fewest references.
_Avoid_: circular dependency, cycle (alone)

**Suppression comment**:
A `// qlcheck-ignore: <rule-id> checked-on:<YYYY-MM-DD>` comment on the flagged line or the line
above it. Silences that one Finding for one year from `checked-on`, then it resurfaces. Use it
only after a human has made the judgment call a Check's message asked for (e.g.
`jwt-strong-signature`) — never add it unilaterally to make a Finding disappear.
