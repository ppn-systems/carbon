# 85 — Cut what exploring and standing outdoors costs the server

> **Type:** perf
> **Scope:** `engine/maps`
> **Depends on:** ADR-114, in this branch; 79, 80 and 82 edit `server/Carbon.Application/World` and 83 deletes dead engine code in parallel
> **Declared paths:**
> - `engine/Carbon.Maps/**`
> - `tools/benchmarks/**`, `docs/performance.md`, `docs/README.md`
> - `docs/adr/ADR-114-landmark-sites-ahead-of-the-player.md`
> - `tests/**`

## Context

`TickTimingReport` walks players in small circles, so it never shows what travelling costs. An audit read the code and found the costs below. Its numbers are estimates; measure before and after. Read ADR-045, ADR-092 and ADR-114 first.

## Findings

- Verified: `RoomCosinessIndex` keeps 8,192 entries and clears them all when full, and one open-ground scan writes 300. With more than about 27 players apart, each player's lookup scans 300 tiles again every tick (estimate 5 ms per tick at 200). Open-ground entries are stamped with the revision of the whole world, so a wall anywhere drops them all.
- Verified: `PointOfInterestResolver.Resolve` runs up to 40 candidates on the tick and can build a river region there.
- Suspected: `ChunkStreamer.Stream` tests every far resident chunk against every keeper, then allocates and sorts a snapshot of all resident chunks, on each chunk crossing. The server never reads that snapshot. Estimate at 200 travelling players: 1.5 to 3 ms and 40 to 90 KB per crossing.
- Suspected: `RiverNetwork.Pin` adds up the pins of every player, so 200 players allow about 1,000 regions (540 MB) where far fewer are distinct.
- Suspected: `ChunkDeltaStore` copies the whole delta array for each row that `ImportDelta` loads, and `ConstructionLedger.ApplyChunk` probes 1,024 tiles for each.

## Tasks

1. Room comfort: stamp open ground with the cells the scan examined, and size the cache so that 200 standing players all hit. Memory grows only with use. A walking player rescans only outside the last area.
2. ADR-114 D1 to D4 hold.
3. Streaming: make the keeper test cheap (a hint per chunk with the full scan as fallback) and stop paying for a snapshot nobody reads. Eviction order stays the same.
4. River regions: count each pinned region once, as ADR-045 D7 means it, with a margin that leaves room for unpinned lookups. If the smaller bound makes regions build again on the tick, report it rather than raise it silently.
5. Loading stored deltas is linear in the number of rows.
6. Add a benchmark for `PopulateChunk` and one for a player crossing chunks among 200 others, and add the measured table to `docs/performance.md`.

## Constraints

- Results stay identical: chunks byte for byte, comfort points, eviction order, and the messages of `WorldMessageStreamTests`.
- Existing budgets and allocation tests stay; never raise one. A test that counts snapshot builds may change only if what it protects is still tested.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR gives before and after for each of tasks 1 to 5, three interleaved runs each, and says what gained nothing. Drop a change that gains nothing.
- [ ] Tests: 200 players apart cause no scan when standing; no site is resolved on the ticking thread after the background work settles; chunks are identical with it on and off.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Generating whole chunks off the tick.
- Raycasts, AI, and any file under `server/`.
