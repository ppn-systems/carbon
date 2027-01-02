# ADR-076: Procedural Overworld Cave Entrances, Underground Caverns, and Mineral Rebalance

- **Date**: 2026-12-13
- **Status**: Accepted
- **Amends**: [ADR-050](ADR-050-multi-world-zones-skyhaven-and-portals.md) (`WorldKind.Dungeon = 2`), [ADR-062](ADR-062-worldgen-climate-ecotones-and-spaced-landmarks.md)
- **Scope**: `engine/Carbon.Maps`, `engine/Carbon.Creatures`, `server/Carbon.Application`, `server/Carbon.Host`, `desktop/`, `resources/`, `tests/`
- **Amended by**: [ADR-227](ADR-227-a-world-under-the-mines.md) (2027-01-02: a deep shaft in each mine leads to a second world below)

## Context

Surface Overworld mineral veins, field boulders, and scrub stones were overly dense across open terrain, reducing exploration incentive for dedicated mining. At the same time, `WorldKind.Dungeon` (`2`) was reserved in ADR-050 without a concrete dungeon zone or procedural underground environment.

## Decision

- **D1 — `"caverns"` Dungeon Zone (`resources/config/worlds.json`)**:
  - Register `"caverns"` with `worldKind: "Dungeon"`, `generatorKind: "cavern"`, sharing `WorldSeed` and `Frequency` with `"overworld"` in `Carbon.Host`.
  - Reuse existing `PortalInteract` (`0x110C`), `WorldZoneTransfer` (`0x1134`), `WorldDirectory`, and `ChunkDelta` persistence keyed by `(WorldId, ChunkX, ChunkY)` with zero wire or schema changes.
- **D2 — Sparse Deterministic Cave Entrances (`CaveEntranceResolver`)**:
  - Partition the world into `448 × 448`-tile cells (`CellMargin = 96`), gating ~58% of cells to place a single `StructureKind.CaveEntrance` (`27`) on dry, flat land at least `110` tiles from `(0, 0)` and `48` tiles clear of Overworld `PointOfInterestResolver` villages/shrines.
  - Pair each Overworld `CaveEntrance` 1:1 at the same `(TileX, TileY)` with an underground `StructureKind.CaveExit` (`28`) inside `"caverns"`.
  - Amended by [ADR-194](ADR-194-mines-worth-the-way-down.md): cell size, chance and generator version.
- **D3 — Bounded Multi-Chamber Cavern Generation (`CavernWorldGenerator`, `CavernPocketPlan`)**:
  - Each active `CaveEntranceSite` carves an isolated `160 × 160`-tile (`HalfExtent = 80`) pocket of 7–10 chambers connected by a Prim's MST + loop Bezier tunnel network, domain-warped walls, morphological smoothing, flood-fill connectivity verification, walkable `HeightLevel = 1` stone terraces in grand halls, and rich tier-scaled mineral veins + bioluminescent `MushroomCluster` scatter.
  - Warm chunk queries read from a bounded `ConcurrentDictionary` cache (`MaxCachedPlans = 256`) with zero heap allocations.
  - Amended by [ADR-194](ADR-194-mines-worth-the-way-down.md): five kinds of mine.
- **D4 — Overworld Mineral Density Rebalance**:
  - Reduce Overworld vein node frequency (`% 5` → `% 9`), field boulder frequency (`% 37` → `% 79`, noise threshold `0.58` → `0.68`), biome `VeinThreshold` (+0.03), and scrub boulder/stone scatter (~55% reduction).
- **D5 — Underground Darkness, Slower Dungeon Spawning & Sanctuary Respawn**:
  - Client `Atmosphere` locks `WorldKind.Dungeon` to perpetual deep subterranean ambient (`RGB 0.045, 0.052, 0.082`) and suppresses sky/cloud/rain/sun-shadow passes while lighting `CaveEntrance` lanterns and `CaveExit` daylight shafts.
  - 2026-12-27: the cave ambient is `RGB 0.115, 0.133, 0.2`, so that walls and landmarks are seen in play; an arena is lighter (`0.17, 0.19, 0.28`), night vision lighter still, and the lantern of empty hands is stronger under the ground only (radius 130 at 0.6), below every item light.
  - Minimap (`MinimapIconCollector`, `MinimapRadarWidget`) and expanded World Map (`ExploredMapArchive`, `WorldMapModalWidget`) display `CaveEntrance` icons on the Overworld, `CaveExit` icons + circular rim exit arrows underground, and persist discovered cave landmarks in `.cmap` archives.
  - `SpawningConfig.ForDungeon()` applies `resources/config/spawning.json` `"dungeon"` settings (`baseCellCap = 2`, `spawnIntervalTicks = 1050` / 35s, `respawnDelayTicks = 7200` / 4 min, `packSpawnChance = 0.20`, `exitSafeMarginTiles = 8`, no night/Blood Moon surges).
  - Players who die in `WorldKind.Dungeon` and choose `RespawnMode.Sanctuary` revive at full vitals in `"skyhaven"` (`WorldKind.TownHub`) while preserving `"overworld"` as their `ReturnWorldId`.
- **D6 — Subterranean Signature Monsters (`archetypeId` `141..144`)**:
  - Add 4 cavern-preferred monster species across early, mid, and deep cavern levels: `blood_bat` (`141`), `crypt_spider` (`142`), `bone_stalker` (`143`), and `abyss_gazer` (`144`), with dedicated `.cvg.json` vector rigs (`>= 30` shapes), `bleeding`/`poisoned`/`slowed`/`slimed`/`weakness`/`blindness` procs, `loot.json` tables, `enchantments.json` family mappings, and `en.ini`/`vi.ini` localization.
- **D7 — Atmospheric & Creepy Cavern Decorations (`MapPropKind` `29..32` & `cavern.cvg.json`)**:
  - Add `BonePile` (`29`), `CobwebCluster` (`30`), `SoulBrazier` (`31`, indestructible spectral light source framing `GrandHall` & `MidGrotto` perimeters), and `StalagmiteSpire` (`32`), plus creepy `cavern.cvg.json` ground decals (`bone_scraps`, `dark_ichor`, `glow_fissure`, `web_strand`).
