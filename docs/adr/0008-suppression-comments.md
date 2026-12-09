# A dated suppression comment defers a finding, not silences it forever

Some findings are a judgment call qlcheck cannot make itself — `csrf-enabled` is the example:
whether antiforgery validation may be turned off depends on how the endpoint is called (a
bearer token in a header, or a cookie the browser sends by itself), which the code does not
show. That check's message tells the agent to ask the user rather than change the code. Once
the user has weighed in and accepted the current choice, a `// qlcheck-ignore: <rule-id>
checked-on:<YYYY-MM-DD>` comment on the flagged line or the line above suppresses that one
finding — but only for one year from `checked-on` (`Run/Suppressions.cs`). After a year the
finding resurfaces even though the comment is still there, forcing a fresh look rather than a
permanent exemption; the code doesn't silently rot on a decision that might no longer hold
(an endpoint called only with bearer tokens today may be called with a cookie next year). This
differs from `no-inline-suppression` (plan 22), a Check that reports `[SuppressMessage]`
attributes and the `#pragma warning disable` directives that hide qlcheck's compiler-backed
Findings.
Neither is a qlcheck suppression. qlcheck does not read `[SuppressMessage]`, and the compiler
ignores it for its own warnings, so it never hides a Finding; it silences only the project's
analyzers. A `#pragma warning disable` does hide the Findings qlcheck takes from compiler
diagnostics (the nine nullable ids behind `null-dereference` and its siblings, and `CS8019` behind
`unused-using`), with no date and no review. A dated comment is the only way qlcheck itself
silences a Finding, and it expires.

Filtering happens once, in `CheckRun.Execute`, against the flat `Finding` list and each file's
raw text — not inside individual Check predicates, not Roslyn-trivia-based — so it applies
uniformly regardless of which engine or language produced the finding. This mechanism is
general (any Check id can be used in the comment), not `csrf-enabled`-specific; other
Checks whose "fix" is actually a judgment call can use their own message to point at it the same
way.

Amended 2026-12-09 (plan 35, D12): the example was `jwt-strong-signature`, which asked the user
about every JWT call. It now reports only what is known to be weak (`none`, an algorithm outside
the JWA SHA-2 set, an unsigned token, validation that accepts one) and asks nothing, so the
example moved to `csrf-enabled`. The decision is unchanged.
