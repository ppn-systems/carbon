# 152 — Spawning monsters stops allocating once a world runs

> **Type:** fix
> **Scope:** `engine`, `server`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `engine/Carbon.Simulation/**`
> - `engine/Carbon.Creatures/**`
> - `engine/Carbon.AI/**`
> - `engine/Carbon.Combat/Stats/**`
> - `server/Carbon.Application/World/Monsters/**`
> - `tests/**`
> - `docs/**`

## Context

`KillRewardAllocationTests.MonsterKill_SteadyState_AllocatesNothingPerKill` failed in CI on two pull requests that do not touch this code: 352 B at `cf843f44` and 728 B at `729f8c3b`, both only in the repeat window, with 0 JIT compilations on the thread. It passed 35 of 35 times on a workstation, also pinned to one loaded CPU. The number of kills in the repeat window differed between the two CI runs (144 and 131), so something in the test depends on time or on another thread.

An executor measured every round and took EventPipe stacks. Rounds outside the measured ones do allocate, on master too:

- monster attachments created when more monsters live at once than ever before: `StatSheet` (408 B, `MonsterFactory.Spawn`), `ThreatTable` (168 B, `MonsterSpawnService.BindSpawned`), `PathWaypointBuffer` (about 2 KB);
- entity lists of spatial grid cells (`SpatialHashGrid2D.AddEntityToCell`, 120 B).

None of these is exactly 352 B alone; that number is not explained yet. Since ADR-118 the live count follows the time of day and the players, so new peaks come long after a world starts. Core rule 4 forbids allocation in the tick in steady state.

## Decisions

The owner's coordinator decided the following. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

- Find what varies between runs before changing anything: background work whose result lands on a tick (path finding, chunk or flow field builds), a clock, a hash seed. Name it in the PR with the evidence, or say plainly that it was not found.
- What a monster needs besides its components is reserved up to the world's monster budget (`worldBudget` and what may exceed it: bosses, minions, rifts, tower) when the world starts, or taken from a pool that is filled then. One owner per pool; the budget is read from the one place that has it.
- Grid cell lists come from a pool of the grid that is filled when the grid is made, and go back when a cell empties. If a cell list must grow, it grows by doubling and the larger list stays in the pool.
- Memory reserved at start is stated in the PR for the shipped budget, and is under 32 MB.
- The guard gets stronger, never weaker: no tolerance, retry, skip or longer warm-up. Add a guard that raises the live count to a new peak after warm-up, up to the budget, and measures 0 B. It fails without the change.
- If the varying cause sits in the test harness and not in the server, fix the harness and prove that by the same measurement.

## Tasks

1. Reproduce: vary time and thread timing on purpose (delay the background work, change the seed) until the repeat window allocates, and record stacks for it.
2. Build the pools and reservations, each in a class with that one job.
3. Add the guard for a new peak, and unit tests for the pools: return, reuse, growth.
4. Compare tick times before and after with the benchmark the repository has for monsters.

## Constraints

- One responsibility per class; no new partial file of a large type. A rule or number stands in one place.
- No path, field, fallback or setting stays for an older version.
- A pooled object is cleared when it is returned; nothing of a dead monster reaches the next one. A test shows it.
- No behaviour of spawning, threat, path or combat changes.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The new guard fails when the change is reverted.
- [ ] `KillRewardAllocationTests` passes 20 times in a row, also with the timing varied as in task 1.
- [ ] The PR names the source of the 352 B, or says that it was not found and what was ruled out.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Other allocation guards, unless the same cause makes them fail.
- Changes to the spawn rules or budgets.
