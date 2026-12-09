---
name: run-plans
description: Orchestrate sub-agents through the open plans in docs/plans, taking every recommendation, verifying each plan, and ending with a report of the choices taken.
disable-model-invocation: true
argument-hint: "[plan numbers, e.g. 41 40 42 43; default: every plan not Done, in index order]"
---

# Run plans

You are the **orchestrator**. Sub-agents implement the plans, one plan per agent; you agree, dispatch, verify and
report. The user has delegated every plan decision for this run: take each recommendation and keep going. Your
questions go into the final report, never to the user.

## 1. Pick the plans

Read `docs/plans/README.md`. The run covers the plans named in the arguments, else every plan whose `Status:` line
(line 3 of the plan file) is not `Done`. Order them as the index's text says to land them; otherwise by number.
Done when you hold an ordered list. If the list is empty, say so and stop.

## 2. Agree the plans

For each plan whose Status is `Drafted`:

- Read its `## Decisions`. Each open decision takes its **Recommended** option. A decision that already records a
  user choice (`Chosen (user, <date>)`) keeps that choice.
- Status becomes `Agreed <today> (drafted <date>)`. Under `## Decisions` add one line: `Agreed <today> (run-plans):
  every open decision below with its recommendation`, naming any user-chosen exception.
- In `docs/plans/README.md`, the section introducing these plans says they are agreed.
- Write every decision into your **ledger** (scratchpad file): plan, `Dn`, the question in a few words, the option
  taken, and whether it changes what a Check reports.

One commit for the batch: `Plans N-M agreed: every decision with its recommendation`. Done when every plan in the
run is Agreed and the ledger lists every decision.

## 3. Run each plan, one at a time

Plans share `checks.json`, the README counts and the engines, so exactly one implementer runs at a time.

1. **Dispatch.** Fill in [implementer-brief.md](implementer-brief.md) for this plan and launch one
   `general-purpose` agent with it, in the background. Wait for its report.
2. **Verify.** Run every check below yourself; the implementer's report is a claim, the checks are the evidence.
   - `git status --short` is clean and `git log --oneline <before>..HEAD` shows one commit per step.
   - The plan's Status is `Done <today> ...` and `## Progress` has a line per step.
   - `dotnet test Qlcheck.slnx 2>&1 | rg "Passed!|Failed!|error"` shows 0 failed.
   - `./run .` prints `"findings": []`.
   - **Probe**: a scratch folder (under the scratchpad, with a csproj when the target framework matters) holding,
     for each Check the plan adds or changes, at least one case the plan says is reported and one it says is
     not. Run `./run <folder>` and compare line by line.
   - Reproduce every live bug the implementer reports in passing.
3. **Repair.** A failed check goes back to the same implementer via `SendMessage` with the failing output; verify
   again. A live bug outside the plan: fix it yourself test-first in its own commit when it is a few lines, else
   record it in the report.
4. **Record.** Add to the ledger: commits, test totals, probe results, each "change from the design" the
   implementer recorded, bugs found and their fate.

Done with a plan when every verification check passes. Then dispatch the next plan.

**Blocked**: when a step needs something this session cannot do (a permission refused, a download that fails),
record it in the ledger with the exact error, mark the plan blocked, and move on to the next plan that does not
depend on it.

## 4. Report

Write `docs/plans/runs/<today>-plans-<first>-<last>.md` from the ledger, then commit it with the index updates:

```markdown
# Plan run <today>: plans <list>

## Outcome
<one line per plan: Done / blocked, commits, test totals, self-scan>

## Choices taken
### Plan N: <title>
| Decision | Taken | Changes reports |
|---|---|---|
| D1 <question> | <option> (recommended / user-chosen) | yes/no |
Changes from the design: <one line each, from the plan's Progress>

## Verification
<per plan: probe cases reported / not reported, as expected or not>

## Bugs found along the way
<bug, reproduction, fixed in <commit> / recorded where>

## Open items
<blocked steps, accepted risks the implementers raised, follow-ups>
```

Finish with a chat summary of the report and its path. Pushing stays with the user: leave the commits local unless
they ask.
