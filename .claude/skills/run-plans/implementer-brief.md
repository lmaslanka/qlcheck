# Implementer brief

Fill the `<...>` slots and send the result as the agent's prompt. Slot notes:

- `<landed>`: the plans of this run already landed, so the agent re-locates code by name where line numbers moved.
- `<exceptions>`: decisions the user chose against the recommendation, or "none".
- `<attribution>`: the commit trailer from your session's instructions (the `Co-Authored-By:` line), verbatim.

---

Implement plan <N> in /home/lmaslanka/projects/qlcheck (a C# static-analysis tool, .NET 10). Use `rg` for every text
search.

The plan is `docs/plans/<file>`. It is agreed: every decision takes its recommendation, except <exceptions>. The
decisions are settled; carry them out.

Plans landed just before you on `main`: <landed>. Line numbers the plan cites may have moved; find code by name.

## Conventions
- Read first: the plan in full, `CONTEXT.md` (glossary; use its terms), the ADRs and code the plan cites, and the
  `## Progress` section of the most recently Done plan, which shows how a step is recorded.
- Follow the plan's Implementation steps in order. One commit per step, **test-first**: write the failing tests and
  watch them fail on an assertion, then implement and watch them pass. Commit message:
  `<check-id or topic>: <what> (plan <N> step <k>)`, a blank line, then `<attribution>`.
- Each step's commit adds that step's line to `## Progress` (the first replaces "Not started."; Status reads
  `In progress` meanwhile): what was built, each **change from the design** with its reason, and "Self-scan 0."
- After each step: `dotnet test Qlcheck.slnx 2>&1 | rg "Passed!|Failed!|error"` shows 0 failed, and
  `./run . > <scratchpad>/p<N>-scan.txt` shows `"findings": []`. A finding in your code is fixed in the code.
- The last step is self-scan and docs as the plan lists. Its commit (or a following one) is
  `Plan <N> done: <summary>`, sets Status to `Done <today> (agreed <date>, drafted <date>) · Depends on: ...`, and
  updates the plan's row in `docs/plans/README.md` if the summary changed.
- Where the code contradicts the plan in a way that changes what a Check reports, take the option closest to the
  plan's intent, record it as a change from the design, and name it in your report.
- Work on `main`. Keep history as it is: new commits only, staged by path. `output.txt` stays unstaged
  (`git checkout output.txt` if a scan rewrote it). Pushing is the user's.

## Report back
1. Commit list. 2. Final test totals and self-scan result. 3. Every change from the design, one line each.
4. Anything unsure or left undone, and any live bug you noticed outside the plan (describe it; leave its code as is).
