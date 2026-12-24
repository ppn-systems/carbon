# 95 — Cut what the server's features cost over a long run

> **Type:** perf
> **Scope:** `server/world`, `server/host`
> **Depends on:** 79, 80, 82 and 85
> **Declared paths:**
> - `server/Carbon.Application/World/**`, `server/Carbon.Host/Lifecycle/**`
> - `server/Carbon.Abstractions/**`, `server/Carbon.Infrastructure/Persistence/**` (only loading chunk rows once)
> - `engine/Carbon.AI/**`, `engine/Carbon.Simulation/**`
> - `docs/performance.md`, `docs/farming.md`, `tests/server/**`, `tests/engine/**`

## Context

An audit read what each feature costs on the tick, and a second reader tried to refute each finding. Sizes are estimates; measure before and after. Read ADR-045, ADR-103 and ADR-112 first.

## Findings

- Verified: `SettlementNpcSpawner` spawns the people of a village once and never lets them rest. Far from every player their brains, movement and collision run each tick on chunks that are no longer loaded, so `ChunkWorld2D.PeekTileAtWorld` generates terrain for each lookup. Estimate: 2.5 to 15 ms per tick after 100 visited villages, growing until restart.
- Verified: each harvest starts a full save of all moved characters and dirty chunks, back to back while players reap.
- Verified: on SQLite the periodic flush runs on the tick loop (`WorldTickRunner.RunPeriodicFlushAsync`), so the next tick waits for the disk.
- Verified: one trap anywhere makes every tick read every actor.
- Reported by PR 417: villagers far from every player also keep sampling river regions that no player pins, so a region can be rebuilt on the tick.
- Suspected: draining stamina marks the stats dirty each tick, about 7 KB/s for that player, though the client predicts the bar.
- Suspected: the leaver walk in `SpatialAoiTracker` runs even when nobody left.
- Verified: each world reads the whole chunk delta table at start, and the codex keeps finished load tasks for ever.

## Tasks

1. A villager whose chunk is not loaded stands still and costs nothing: no brain, no movement, no terrain lookup. It goes on when the chunk loads. Ids, stock and spawn-once stay.
2. Harvest saves start at most once a second and still write everything together: a bag, a plot and a chunk are never saved without each other.
3. The periodic flush leaves the tick loop's thread. Look for everything it reads without the world lock first and fix it. One flush at a time, awaited at shutdown.
4. Traps look for monsters near traps, not for traps near all actors.
5. Send stamina drain at the regular rate; spending, refusals and exhaustion go out at once.
6. The leaver walk is skipped when the counts prove nobody left.
7. Chunk rows are read once per start and shared; finished codex loads are let go.

## Constraints

- Apart from villagers nobody sees and task 5, the messages of `WorldMessageStreamTests` stay identical.
- Crash safety is not reduced beyond the one second of task 2, and nothing can be duplicated by a crash.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR gives before and after for each task. Drop a change that gains nothing and say so.
- [ ] Tests: a tick samples no generator tile for a villager in an unloaded chunk; ticks continue while a slow store saves; many harvests in a second give one save and lose nothing.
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
- Smaller entity rows on the wire.
