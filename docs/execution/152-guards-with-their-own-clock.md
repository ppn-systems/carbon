# 152 — Allocation guards run on their own clock

> **Type:** test
> **Scope:** `tests`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `tests/**`
> - `docs/execution/152-guards-with-their-own-clock.md`

## Context

`KillRewardAllocationTests` failed in CI at `cf843f44` (352 B) and `729f8c3b` (728 B), both only in the repeat window, with 144 and 131 kills there.

The cause is the world boss (ADR-102). Its schedule reads the wall clock, and `TickAllocationHarness` gave the world no clock, so it read the system's. A run that reached hh:50 of an odd UTC hour measured the warning (352 B, all in `WorldBossService`), and one that reached the even hour measured the boss rising, which then took a victim slot of the test and lowered the kill count. The server behaves as designed.

## Decisions

1. The harness gets its own clock when the caller gives none: it starts at a fixed instant (2026-11-03 12:30 UTC, a day without a festival) and moves one tick length with every tick of the world. The double is `tests/shared/TickClock.cs`. The harness states how many ticks fit before the world's next boss work, and the clock throws past them.
2. A test shows the rule: with the default clock the time follows the ticks and no world boss is announced, searched for or standing.
3. Other fixtures under `tests/server` that build an `AuthoritativeWorld` without a clock get the same clock if there are 15 or fewer; otherwise they are left and listed in the PR for the next test clean-up.
4. `KillRewardAllocationTests` and the list in `WorldBossService.Dispatch` stay as they are.

## Definition of done

- [ ] The new test fails without the change.
- [ ] `KillRewardAllocationTests` passes 20 times in a row.
- [ ] With the real clock faked to 17:49, 17:50 and 18:00 UTC it fails without the change and passes with it.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```
