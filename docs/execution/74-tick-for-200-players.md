# 74 — Bring the tick with 200 spread players inside its budget

> **Type:** perf
> **Scope:** `engine/ai`, `engine/simulation`, `server/world`
> **Depends on:** none; 71 edits the save path of `AuthoritativeWorld.TickAndAoi.cs` in parallel
> **Declared paths:**
> - `engine/Carbon.AI/**`, `engine/Carbon.Simulation/**`, `engine/Carbon.Physics/**`, `engine/Carbon.Creatures/**`, `engine/Carbon.Maps/Streaming/**`
> - `server/Carbon.Application/World/AuthoritativeWorld.TickAndAoi.cs`, `server/Carbon.Application/World/AuthoritativeWorld.Creatures.cs`, `server/Carbon.Application/World/AuthoritativeWorld.Pets.cs`
> - `server/Carbon.Application/World/SpatialAoiTracker.cs`, `server/Carbon.Application/World/Replication/**`, `server/Carbon.Application/World/Actors/**`, `server/Carbon.Application/World/Pets/**`
> - `tools/benchmarks/**`, `docs/performance.md`, `docs/monster-ai.md`
> - `tests/**`

## Context

A tick has 33 ms. `docs/performance.md` measured a mean of 36.8 to 44.3 ms for 200 spread players, and pets added to it since. ADR-112 allows monsters far from everybody to think every fourth tick; read it first.

## Findings

- Verified: `TickTimingReport` in the host tests reports p50, p99, mean and bytes per tick for 1, 50 and 200 players, spread and together.
- Verified: `docs/performance.md` names the next candidates: AI of distant monsters, steering raycasts, collision broadphase, replication.
- Suspected: AI dominates again after pets, mounts and events; profile `master` before choosing.

## Tasks

1. Measure `master` first, in interleaved runs, with and without pets.
2. ADR-112 D1 to D5 hold.
3. Take the next largest costs until the p99 with 200 spread players is under 33 ms on the session's machine, or show by measurement what keeps it above.
4. Tests: the rate of near, distant, fighting, returning, boss, arena and pet entities; the switch in the same tick; equal state gives equal results; no allocation in the tick.

## Constraints

- Apart from ADR-112, results stay identical: compare every message the server sends over 1,200 ticks before and after, as `docs/performance.md` describes.
- Wrong result: a faster benchmark because monsters stop, spawn less or see less.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `docs/performance.md` holds the new table with the ranges of before and after, and the method.
- [ ] The tests of task 4 pass, and the PR says which was seen failing without the change.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Several threads for the tick.
- The client frame.
- Extracting classes from `AuthoritativeWorld`.
