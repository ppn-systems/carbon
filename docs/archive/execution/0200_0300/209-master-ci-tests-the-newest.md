# 209 — Master's CI tests the newest commit and everything since the last green one

> **Type:** ci
> **Scope:** `.github`, `tools/ci`, `tests/architecture`
> **Depends on:** none
> **ADR:** none (CI configuration only)
> **Declared paths:**
> - `.github/workflows/ci.yml`
> - `tools/ci/scope.py`
> - `tests/architecture/Carbon.Architecture.Tests/CiCoverageTests.cs`
> - `.claude/skills/review-gates/SKILL.md`

## Context

Every push to master gets a CI run of its own (`concurrency` in `.github/workflows/ci.yml`: the group of a push holds its sha), and no run is ever dropped. About 13 jobs run at the same time in this repository. When several pull requests land within an hour, the runs of master and the runs of pull requests wait in one queue. On 25 December at 00:29Z seventeen master runs with five to nine jobs each were waiting or running; a master run took about 2.5 hours from start to end, and a pull request waited more than an hour for 35 minutes of work. The commits between are tested one by one although only the newest one is the state that people build on.

A push run tests what changed since `github.event.before` (`BASE_SHA` in the step `scope`, read by `tools/ci/scope.py`). If a waiting run were simply dropped, the changes of its commit would never be tested on master before the daily full run. So the base has to change together with the group.

Check each statement about the workflow before you act on it. Where it differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Pushes to master share one concurrency group. A run that has started always ends. A run that still waits gives way to a newer push, which is what GitHub does with a second waiting run of a group when `cancel-in-progress` is false. Pull requests keep today's rule (a newer commit cancels the older run). The daily run and a manual run keep a group of their own.
- A push run plans its scope from the last commit of master that CI proved, not from `github.event.before`. That is the newest ancestor of `HEAD` on the first-parent line, `HEAD` itself left out, whose push run of `ci.yml` ended with `success`. The changes of a red, cancelled or dropped commit stay in the scope of every later run until one is green.
- `scope.py` gets the heads of the last 100 successful push runs of master as input (one `gh api` call in the workflow, `actions: read` is there) and chooses the base with a pure function that the self-test covers: nothing proven, the parent proven, three commits skipped, a proven sha that is no ancestor, and an answer that cannot be read. No usable base means everything runs, as today.
- The tree-dedup gate may skip a push run only when nothing before it is left untested: the paths between the proven base and the first parent of `HEAD` select no job. Else the run ignores the gate and plans its scope. A pull request's run proves its tree only for the paths of that pull request.
- The two comment lines above `concurrency` say the new rule and its reason. `review-gates` says in one sentence what a dropped master run means: the next one tests its changes too.
- Every doubt still runs everything. No job, no test and no timeout changes.

## Tasks

1. The pure function with its self-test cases; break each case once and see the self-test fail.
2. The workflow: group, the input for `scope.py`, the condition of the tree-dedup gate, the comments.
3. `CiCoverageTests` holds what the workflow must keep: pushes to master share one group and never cancel a started run; the base of a push is not `github.event.before`.
4. Prove the choice on real data: run the script on a checkout of master with the answer of `gh api` for today's runs, and put the chosen base, the number of commits since then and the selected jobs into the pull request.

## Constraints

- Python standard library only; the scripts stay readable without the workflow.
- `run:` lines that build a layer keep the form `CiCoverageTests` asks for.
- Stay strictly inside `Declared paths`.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each new self-test case fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request says what differs from this prompt and what could not be tried before the merge (the group works only on master).
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
python3 -I tools/ci/scope.py self-test
python3 -c "import yaml; yaml.safe_load(open('.github/workflows/ci.yml', encoding='utf-8'))"
python3 -I tools/audit/stale_doc_refs.py --instructions
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Cancelling runs that wait today, larger runners, caches, the split of the test jobs.
