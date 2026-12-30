# 416 — Clear up test clocks, test paths and finished prompts

> **Type:** chore
> **Scope:** tests, docs
> **Depends on:** 409, 410 (they edit and archive prompts)
> **Declared paths:**
> - `tests/**`
> - `tools/audit/README.md`
> - `docs/archive/**`
> - `docs/execution/**`: moves only
> - `docs/**,` `.claude/**`: only a link a move breaks
> - `docs/execution/416-tests-and-papers-in-order.md`

## Context

What the survey found outside the product code: clocks of tests that race, one search for the repository's root written many times, and finished prompts that stand among the open ones.

## Findings

- Verified: `TimerClock` and `SkippingClock` in the tests change the time outside a lock while timer callbacks read it on other threads.
- Verified: about 18 test files walk up to the repository's root by hand although `tests/shared/RepositoryPaths.cs` and `DesktopTestPaths` do it. `python3 -I tools/audit/find_duplicate_rules.py walkup --tests` lists them.
- Verified: `docs/execution/` still holds prompts from before 401 whose work is on master, and `docs/archive/README.md` lists four of the five folders under `execution/`.

## Tasks

1. Make both clocks safe to advance and read from several threads.
2. Let every test find the root through the shared class.
3. Move each prompt whose `[exec/<N>]` work is on `master` to its folder in the archive. A prompt with no such commit, or with an open pull request or branch that is ahead, stays; list those in the pull request.
4. Complete the archive's index. This prompt is allowed to edit it.

## Constraints

- The plausible wrong result: a prompt archived that was only partly done or replaced. Judge by its Definition of done where the commits leave doubt.
- Refactoring only: nothing a player sees or an operator reads changes, except where a task says so. No recorded hash, golden or picture is written again.
- By the owner's word: no version number rises, no other game is named, and locally only an incremental Release build, the tests named below and the architecture tests run. `tools/ci/verify.sh` is not run; CI does the rest.
- No abstraction beyond the tasks, no forwarding member under an old name, no guard or limit loosened.
- Prompts 409 (`server/`) and 410 (`desktop/Carbon.Desktop.Networking/`) run beside this one. Both must be merged, since they touch prompts 342 and 344 and many tests.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker, not an ad-hoc change.

## Definition of done

- [ ] The walk-up search lists only the shared classes.
- [ ] A test advances each clock from several threads and reads the exact sum.
- [ ] `LivingDocumentTests` and `python3 -I tools/audit/stale_doc_refs.py --instructions` pass.
- [ ] No test was removed or weakened.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/stale_doc_refs.py --instructions
```

## Out of scope

- Splitting long test classes; the time CI takes.
- Faults found on the way: list them in the pull request.
