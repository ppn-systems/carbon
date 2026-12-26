# 269 — A byte is counted one way

> **Type:** test
> **Scope:** tests
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `tests/**`
> - `.claude/skills/testing-style/SKILL.md` (one line, if the rule is not there)

## Context

`tests/shared/AllocationProbe.cs` is "the one way every zero-allocation test measures": it runs the body until the code is in steady state, measures one window, repeats it as evidence, and says in its message what the runtime did meanwhile. About 80 files use it. About 30 test files still count by hand with `GC.GetAllocatedBytesForCurrentThread`, many after a single warm-up call. What the JIT, on-stack replacement or a static constructor allocates then falls into the window, depending on which test ran before.

`MonsterDeathTests.ThirtyTwoBodiesBreakingAtOnce_DrawNoMoreThanTheFramesBudgetAndAllocateNothing` (one warm-up frame, then 600 measured) fails with 176 bytes when its class runs alone, on master too, and has turned several CI runs red that had nothing to do with it.

`GC.GetAllocatedBytesForCurrentThread` outside the probe today: `git grep -n GetAllocatedBytesForCurrentThread -- tests`.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, find the cause first.** For `ThirtyTwoBodies…`, find what the 176 bytes are (run the class alone, move the window, look at the probe's evidence) and name it in the pull request. If the product allocates once, at its first use, that is steady-state free and the warm-up is the answer. If it allocates now and then while running, that is a fault of the product: a blocker issue with the evidence, not a longer warm-up.
- **D2, every test measures through the probe.** Each hand-made window becomes `AllocationProbe.Measure`, or `Start`/`Stop` where the work cannot be repeated, with a warm-up that reaches steady state. Where a test takes the smallest of several windows by hand (`Math.Min`), decide: the probe's first window, or, if several tests need it for a reason that stands in their comment, one method of the probe that says so by its name. Not two ways.
- **D3, no test gets weaker**: the same work, at least the same number of measured calls, the same limit. A test that proves that something *does* allocate keeps saying so.
- **D4, a guard.** One architecture test: only `AllocationProbe` reads the counter in `tests/`. No allowlist, unless `TickTimingReport` or `PetTickTests` (they report rather than assert) really cannot use the probe's window; then each with its reason.
- **D5, each of these tests passes alone**: run each touched test class by itself (`--filter`) once, and the list of classes with the result stands in the pull request.

## Tasks

1. D1.
2. The guard, red, with its list of offenders.
3. D2 project by project, each its own commit; then the guard is green.
4. D5.

## Constraints

- No product code. No retry, no sleep, no raised limit, no skipped test.
- Other branches change some of these files: touch only the measuring lines and unused `using` lines.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `git grep -l GetAllocatedBytesForCurrentThread -- tests` lists the probe, the comment in `Directory.Build.props`, the guard, and nothing without a written reason.
- [ ] `ThirtyTwoBodies…` passes alone, with its class and with the whole suite, five times each.
- [ ] The guard fails when a test reads the counter itself; say how you tried it.
- [ ] No assertion got weaker; the pull request lists for each file the measured calls before and after.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Benchmarks, frame budgets of the screenshot tool, new zero-allocation tests.
