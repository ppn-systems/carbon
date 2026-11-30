# ADR-050: Multi-World Zones, Skyhaven Floating Citadel, and Airship Portals

- **Date**: 2026-11-30
- **Status**: Accepted
- **Amends**:
  - [ADR-039](ADR-039-no-save-compatibility-before-release.md) (bumps `CarbonProtocol.Version` to 12)
- **Scope**: `contracts/`, `engine/Carbon.Maps`, `resources/`, `server/`, `desktop/`, `tests/`

## Context

Previously, Carbon simulated a single monolithic procedural `Overworld` where site `(0, 0)` acted simultaneously as the starter sanctuary and the outer wilderness. Mixing starter commerce, respawn safety, and procedural wilderness on the same infinite map creates spatial conflicts (such as spawn-radius monster clamps and village-vs-wilderness terrain constraints) and leaves no clean abstraction for additional worlds or instanced dungeons.

Separating the starter sanctuary into a dedicated floating sky citadel — **Skyhaven** (*Vân Thành*, world id `"skyhaven"`) — and treating each playable zone as an independent `WorldInstance` managed by a `WorldDirectory` solves both problems cleanly:

1. **Skyhaven (`TownHub`)** is a peaceful floating island citadel suspended above the clouds, housing the starter plaza, merchants, smithy, scroll trader, and an **Airship / Hot-Air Balloon Dock** for descending to the Overworld (and future unlocked worlds or dungeons).
2. **Overworld (`Overworld`)** remains the procedural open wilderness (`ProceduralWorldGenerator`), with an anchored **Hot-Air Balloon** near spawn so players can ascend back to Skyhaven at any time.
3. **Future Extensibility**: Adding new realms or `Dungeon` zones requires only new entries in `worlds.json` and portal destinations, with zero changes to transport or login framing.

## Decision

### D1 — Data-Driven World Templates (`worlds.json`, `WorldKind`, `WorldTemplateCatalog`)

1. Introduce `Carbon.Contracts.Maps.WorldKind` (`byte`):
   - `TownHub = 0`: Safe non-combat town hub (no hostile monster spawning, PvP/combat disabled, player building disabled).
   - `Overworld = 1`: Procedural open world (monsters, gathering, building, day/night combat).
   - `Dungeon = 2`: Reserved for future instanced combat zones.
2. Add `resources/config/worlds.json` loaded by `WorldTemplateCatalog` in `Carbon.Maps`:
   - `"skyhaven"`: `WorldKind.TownHub`, `GeneratorKind = "skyhaven"`, `WorldSeed = 50501`, `TileSize = 32f`, `Frequency = 0.02f`, `IsStarterDefault = true`.
   - `"overworld"`: `WorldKind.Overworld`, `GeneratorKind = "procedural"`, `WorldSeed = 1337`, `TileSize = 32f`, `Frequency = 0.02f`.
3. Each world template lists its static portal links (e.g., Skyhaven Balloon Dock → `"overworld"`; Overworld Spawn Balloon → `"skyhaven"`).

### D2 — Wire Protocol Extensions (`CarbonProtocol.Version = 12`)

1. Bump `CarbonProtocol.Version` from `11` to `12`.
2. Extend `CharacterEnterWorld` (`IdentityOpCode.CharacterEnterWorld = 0x0111`, S2C) with:
   - `WorldId` (`string`, default `"skyhaven"`)
   - `WorldKind` (`WorldKind`, default `WorldKind.TownHub`)
   - `GeneratorKind` (`string`, default `"skyhaven"`)
3. Add `PortalInteract` (`MapOpCode.PortalInteract = 0x110C`, C2S):
   - Carries `TargetWorldId` (`string`) and `PortalTileX` / `PortalTileY` (`int`) so the server validates proximity to a valid portal / balloon dock before transferring.
4. Add `WorldZoneTransfer` (`MapOpCode.WorldZoneTransfer = 0x1134`, S2C push):
   - Carries `WorldId`, `WorldKind`, `GeneratorKind`, `WorldSeed`, `TileSize`, `Frequency`, `PositionX`, `PositionY`, `PlayerNetworkId`, and `ServerTick`.
   - Allows the client to hot-swap its active `ChunkWorld2D`, local prediction state, remote entity table, and scene backdrop without disconnecting TCP/UDP.

### D3 — Character Persistence (`CharacterRecord` & SQLite)

1. Extend `CharacterRecord` with:
   - `WorldId` (`string`, default `"skyhaven"`)
   - `ReturnWorldId` (`string`, default `"overworld"`)
   - `ReturnPositionX` (`float`, default `0f`)
   - `ReturnPositionY` (`float`, default `0f`)
   - `HasReturnPosition` (`bool`, default `false`)
2. When a player boards the Skyhaven Balloon to `"overworld"`, they land at their saved `(ReturnPositionX, ReturnPositionY)` if valid, or at Overworld spawn. When ascending from `"overworld"` to `"skyhaven"`, the server records their current Overworld coordinates in `ReturnPositionX/Y` so they can return directly to their expedition point (or overworld camp).

### D4 — Server `WorldDirectory` + `WorldInstance` & Client Floating Sky Experience

1. **Server**:
   - `WorldInstance` encapsulates one `ChunkWorld2D`, `WorldSimulation`, AoI grid, chunk/prop edit store, and portal registry.
   - `WorldDirectory` owns all active `WorldInstance`s (initially `"skyhaven"` and `"overworld"`), ticks them, routes per-world packets and broadcasts, and performs atomic cross-world player transfers on `PortalInteract`.
2. **Engine (`Carbon.Maps`)**:
   - `SkyhavenGenerator` implements `IWorldGenerator` to deterministically build the floating island citadel: a central stone plaza, 4 quadrants for Guild/Commerce, Smithy, Scroll/Alchemy, and Stash/Sanctuary, enclosed by citadel ramparts and surrounded by open sky (`Void`/impassable sky edge), with a South/East **Airship & Hot-Air Balloon Dock**.
   - `Overworld` anchors a **Hot-Air Balloon** landmark near `SpawnLocator` spawn so players can fly back up to Skyhaven.
3. **Client (`Carbon.Desktop`)**:
   - Handles `WorldZoneTransfer` with a brief fade transition and world hot-swap.
   - Renders a floating-sky / drifting-cloud horizon backdrop when `WorldKind == WorldKind.TownHub` (`"skyhaven"`).
   - Displays a dedicated **Skyhaven Airship / Balloon Destination Picker** modal when interacting (`E`) with a Balloon portal, with full `en.ini` and `vi.ini` localization.
