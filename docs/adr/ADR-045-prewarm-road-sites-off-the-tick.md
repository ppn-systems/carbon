# ADR-045: Plan Road Sites Off the Tick Thread

- **Date**: 2026-11-27
- **Status**: Accepted (D1–D6, D8, D7 per-world cache, D9, D10). The road parts (D1–D6, D8) are retired: inter-POI
  roads and `RoadNetwork` were removed in #251; D7 (per-world, pinned hydrology cache) still holds. See ADR-062.
- **Follows**: Audit round 3 ALLOC-12 (#228)
- **Scope**: `engine/Carbon.Maps` (`RoadNetwork`, `ProceduralWorldGenerator`, `ChunkWorld2D.UpdateAroundPosition`), `tests/engine`

## Context

When players entered unexplored chunks, `RoadStage` called `RoadNetwork.Query` synchronously on the tick thread, building uncached 7-chunk road sites (A* up to 420 tiles plus synchronous hydrology regions beyond `PrewarmHydrology`'s 320-tile radius). This stalled the 33 ms server tick for 20–200 ms (warm JIT) and allocated 0.6–4.9 MB per site, while the process-wide 128-region hydrology cache also evicted active regions across spread players or multiple worlds.

## Decision

- **D1 — Prewarm road sites**: `UpdateAroundPosition` calls `PrewarmRoads` on chunk-boundary crossings, queuing uncached/non-in-flight sites needed by chunks within `chunkRadius + K` (`K = 1` chunk, `ChunkWorld2D.RoadPrewarmMarginChunks`) onto the thread pool.
- **D2, D4 — Join in-flight builds & prewarm road hydrology**: Site cache holds `Lazy<RoadSiteData>` (`ExecutionAndPublication`); ticks join any unfinished build (no non-deterministic "no roads yet" fallback). Background road builds also touch needed river regions off the tick.
- **D3 — Determinism**: Concurrent/shuffled site builds produce identical `RoadLink` data and byte-identical chunks (`RoadPrewarm` on vs. off).
- **D5, D6 — Bounded queue & ownership**: Config-driven concurrency cap `N = 2` prevents thread-pool saturation; out-of-range queued sites drop before starting. Cache stays per generator instance and trims only completed entries.
- **D7 — Per-world, pinned hydrology cache**: Moved `RiverNetwork` region/block caches from static globals into each generator's `RiverNetwork` instance. Regions inside any online player's prewarm radius are pinned against eviction, and cache capacity scales to `max(128, coveredRegions + margin)`.
- **D8 — Guards**: Automated tests verify 0 road builds on the calling thread and 0 B `RoadStage` allocations after prewarm settles, including at top sprint speed (`RoadPrewarmTests`, `RoadPrewarmCoverageTests`).
- **D9, D10 — Lock-free & clean shutdown**: Background builds read only pure seed/terrain inputs and never take `AuthoritativeWorld` locks or `ChunkWorld2D` gates. `AuthoritativeWorld.StopBackgroundBuilds` cancels queued builds via a stop flag and awaits running tasks cleanly (zero `UnobservedTaskException`).

## Note (2027-01-02): river builds are capped

The cap of D5, two builds at once, now holds for the river regions too: before it, a player on cold land started one build per missing region, nine at once. `RiverRegionCache` queues them and its two workers take the region nearest the middle of a pinning rectangle first. A queued region nobody pins any more is dropped. A caller that needs a queued region builds it itself, as D2 has it. Stopping drops the queue and waits for the running builds (D10). Rivers do not depend on the order of the builds.
