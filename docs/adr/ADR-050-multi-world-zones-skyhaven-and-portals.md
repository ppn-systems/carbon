# ADR-050: Multi-World Zones, Skyhaven Floating Citadel, and Airship Portals

- **Date**: 2026-11-30
- **Status**: Accepted
- **Amends**: [ADR-039](ADR-039-no-save-compatibility-before-release.md) (`WireProtocol.Version = 12`)
- **Scope**: `contracts/`, `engine/Carbon.Maps`, `resources/`, `server/`, `desktop/`, `tests/`
- **Update 2026-12-26:** [ADR-187](ADR-187-a-journey-takes-time.md): a journey by waystone, recall scroll or balloon takes its time, and leads back where it began.

## Context

Previously, Carbon simulated a single monolithic `Overworld` where `(0, 0)` served as both starter sanctuary and wilderness, causing spatial conflicts and leaving no abstraction for separate realms or dungeons. Splitting out **Skyhaven** (`"skyhaven"`, `TownHub`) as a floating sky citadel and managing each zone as a `WorldInstance` inside `WorldDirectory` decouples starter commerce from open-world gameplay and enables data-driven multi-world portals.

## Decision

- **D1 — Data-driven worlds (`resources/config/worlds.json`)**: `WorldTemplateCatalog` loads `WorldKind : byte` (`TownHub = 0` safe/no-combat/no-build, `Overworld = 1`, `Dungeon = 2` reserved) and static portal links:
  - `"skyhaven"`: `TownHub`, `GeneratorKind = "skyhaven"`, `WorldSeed = 50501`, `TileSize = 32f`, `Frequency = 0.02f`, `IsStarterDefault = true` → links to `"overworld"`.
  - `"overworld"`: `Overworld`, `GeneratorKind = "procedural"`, `WorldSeed = 1337`, `TileSize = 32f`, `Frequency = 0.02f` → links to `"skyhaven"`.
- **D4 — Server, Generator & Client**:
  - `WorldDirectory` owns and ticks `WorldInstance`s (each holding `ChunkWorld2D`, `WorldSimulation`, AoI grid, edit store, portals) and executes atomic transfers on `PortalInteract`.
  - `SkyhavenGenerator` (`IWorldGenerator`) builds the floating citadel (stone plaza, 4 quadrants, ramparts, cloud/void edge, Airship/Balloon Dock); `Overworld` places a Hot-Air Balloon near spawn.
  - Client hot-swaps `ChunkWorld2D`/prediction/entities on `WorldZoneTransfer` with a fade, floating-sky backdrop in `TownHub`, and localized Balloon Destination Picker (`E`).

## Wire & Persistence

- **D2 — Wire (`WireProtocol.Version = 12`)**:
  - `CharacterEnterWorld` (`0x0111`, S2C) adds `WorldId`, `WorldKind`, `GeneratorKind` (defaults `"skyhaven"`, `TownHub`, `"skyhaven"`).
  - `PortalInteract` (`0x110C`, C2S): `TargetWorldId`, `PortalTileX`, `PortalTileY` (proximity-validated).
  - `WorldZoneTransfer` (`0x1134`, S2C): `WorldId`, `WorldKind`, `GeneratorKind`, `WorldSeed`, `TileSize`, `Frequency`, `PositionX`, `PositionY`, `PlayerNetworkId`, `ServerTick`.
- **D3 — Persistence**: `CharacterRecord` & SQLite add `WorldId` (`"skyhaven"`), `ReturnWorldId` (`"overworld"`), `ReturnPositionX/Y`, `HasReturnPosition`. Ascending from Overworld saves return coordinates; descending from Skyhaven restores them.
