# ADR-040: Tree Regrowth Stages, Saplings and Permanent Stone

- **Date**: 2026-11-27
- **Status**: Accepted
- **Scope**: `engine/Carbon.Maps`, `server/`, `contracts/Carbon.Contracts.Maps`, `desktop/`, `graphics/`, `resources/config`, `resources/art`, `resources/localization`, `tests/`
- **Amends**: [ADR-014](ADR-014-server-authoritative-config.md) (`props.json`), [ADR-001](ADR-001-map-delta-sync.md) (chunk delta formats 4–6, prop growth on wire)

## Context

Previously, all destroyed props respawned in memory after a hardcoded 30 s, losing timers on server restart and allocating lists on the tick path. The owner requested staged tree regrowth (`stump → sapling → young → mature`), plantable saplings, and permanent destruction of stone and ore.

## Decision

- **D1, D1b, D1c — Tree lifecycle, digging & sapling rates**:
  - Mature trees fell into a **stump**, regrowing through `stump → sapling → young → mature` (~45 min default total) even while the chunk is unloaded.
  - Felling a **young** tree yields `trees.young.yield` logs and clears the tile; cutting a **sapling** uproots it into its item. Neither leaves a stump.
  - **Digging stumps (D1b)**: Any tool or bare hands (`trees.dig.bareHandDamage`, axes at `axeEfficiency` 0.5, pickaxes full) clears a stump permanently (costs stamina per ADR-033 and wears tools), allowing building/planting. Undug stumps and saplings block building (`BlockedByNaturalObstacle`).
  - **Sapling drops & planting (D1c)**: Mature trees drop ≤ 1 sapling at `trees.mature.saplingChance` (0.03), dug stumps at `trees.stump.saplingChance` (0.01) via `GameplayEntropy` (`GameplayDomain.SaplingDrop`, bounds 0–10%). Placeable saplings plant within `placementReachTiles` on valid tree biomes (`BiomePropTables.TryGetPlantedTree`) or dug-up stump tiles.
  - Other flora regrows whole after `regrowSeconds`; no stages.
- **D2, D3 — Permanent stone/ore & spawn forage**: Mineral props never respawn (`props.json` rejects mineral delays). Starter forage inside `SpawnClearingStage` respawns after `spawnForage.respawnSeconds` (45 s); outside, loose stones never return.
- **D4 — Config (`resources/config/props.json`)**: Synced, hot-reloadable ADR-014 config (`schemaVersion: 1`, `spawnForage.respawnSeconds: 45`, `blockedRetrySeconds: 10`, `regrowSeconds`, and `trees`: `deferWithinTiles: 6`, `stump: 900s`, `sapling: 900s`, `young: 900s`, `mature`, `dig`). Hot reloads apply to newly destroyed props.
- **D6, D7 — Occupancy deferral & zero-alloc tick**: Due props wait `blockedRetrySeconds` if a structure, construction site, or living player occupies the tile; tree stage transitions defer while a player is within `deferWithinTiles` (6 tiles). `ChunkWorld2D` reuses one scratch list and restores props in place (`Chunk2D.SetProp`) without chunk regeneration.

## Wire & Persistence

- **D5 — ChunkDelta formats 4–6 (no SQL migration)**:
  - Format 4: appends `uint32` remaining ticks per prop state (0 = permanent; server downtime pauses growth). Formats 1–3 dropped per [ADR-039](ADR-039-no-save-compatibility-before-release.md) D4.
  - Format 5: appends growth stage and tree type per prop state.
  - Format 6: appends planted tree `(tileIndex, treeType)` records (dropped on `GeneratorVersion` migration).
- **D8 — Wire (`WireProtocol.Version = 7`, no new opcodes)**: `MapChunkDelta` appends `PropGrowthStages` (`[30]`), `PlantedIndices` (`[31]`), and `PlantedTypes` (`[32]`); `MapPropChanged` appends `GrowthStage` (`[5]`). `GeneratorVersion` is unchanged.

## Note (prompt 229)

`props.json` holds the harvest table, chances included, so it is a server-only document now and is not synced. No client code read it; the copy built into `Carbon.Maps` for the shipped defaults remains.

## Note (2026-12-27, prompt 354)

A fallen branch that was picked up does not come back, like loose stones: `fallenBranch` has no `regrowSeconds`. Every
other plant that is listed keeps its time and, once due, waits `blockedRetrySeconds` at a time while a living player is
within `props.json:unseenWithinTiles` (64 tiles, the reach of the chunk stream), so nothing appears before anyone's eyes; trees keep
their stages and `props.json:trees.deferWithinTiles`. `spawnForage` is removed: the spawn clearing is empty, and nothing read the
delay. This replaces what D2, D3, D4 and D6 say about those.
