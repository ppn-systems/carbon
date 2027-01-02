---
name: prompt-execute
description: >-
  How to execute a numbered prompt from docs/execution/ unattended and deliver
  a draft PR. Use for "run 12" or "chạy prompt 12", when a session starts as
  an executor, and when a review or decision arrives for that prompt.
---

# Execute a numbered prompt

## Rules

- **Never ask a person.** Open one issue per blocker and continue with what is not blocked:

  ```bash
  gh api repos/ppn-systems/carbon/issues -f title="[exec <N>] <blocker>" -f "labels[]=blocked" \
    -f body="<what blocks; evidence; options; what is done>"
  ```

- **Stay inside `Declared paths`.** Any other file is a blocker, however obvious the edit. Edit it only after the coordinator approved it by name on that issue, and link the issue in the PR. Never edit the prompt.
- **Keep out of files every PR meets**, since each edit there makes the other open PRs conflict. Archiving a prompt only moves its file: `docs/archive/README.md` and other indexes are not edited. Leave `tools/ci/test-seconds.json` alone: no check asks for a new test class in it. In files that mostly grow (locale, scenarios, catalogues), put a new line beside its relatives, not at the end, and do not reorder or reformat.
- **One writer per branch.** Push only to yours (the `screenshots` branch, through `tools/screenshots/publish.sh`, is the one exception). Merge, never rebase or force-push.
- **Never merge the PR** or mark it ready.
- **Report only what happened**, including what did not run and why.

## Steps

1. **Find** exactly one `docs/execution/<N>-*.md` on the prompt's branch or `origin/master`. Otherwise: blocker.
2. **Pre-flight.** Unshallow the clone. If `master` already holds `[exec/<N>]` work outside `docs/execution/`, report and stop. An unmerged dependency, or code that contradicts the findings, is a blocker.
3. **Branch.** Continue `<type>/<N>-<slug>` when it holds only the prompt commit; otherwise create it from fresh `origin/master`. Anything else on it is a blocker.
4. **Read the skills** for the areas you touch.
5. **Do the tasks in order.** Merge `origin/master` before you open the PR and when the coordinator says so.
6. **Verify** as `review-gates` says: scoped tests here, everything else on CI, also where an older prompt lists whole solutions or the gate. See each new test fail without the change. Every Definition of done item is met literally, left to CI by name, or recorded as a blocker.
7. **Check the diff** against the declared and approved paths.
8. **Commit** `<type>(<scope>): <subject> [exec/<N>]`, push, and open a draft PR with the template's headings: what changed, each command with its result, what did not run, the Definition of done as a checklist, blocker links.
9. **Report**, ending with exactly:

   ```text
   EXEC-PR: <PR URL or "none">
   EXEC-HEAD: <full head sha>
   EXEC-ISSUES: <issue URLs or "none">
   ```

## After the PR is open

- **Review**: arrives once and the fix gets no second review. Fix with new commits and answer each comment with the commit or the technical reason. Fix notes inside your paths; list the rest under "Follow-ups".
- **Decision**: apply it, keep every other constraint, and report again.
- **CI**: a real failure is yours to fix, also after merging `master`. Do not wait for the run in a loop; the coordinator tells you when it is red.

Run several numbers one after another, with one branch and PR each.
