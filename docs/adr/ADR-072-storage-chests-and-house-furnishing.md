# ADR-072: Storage Chests and Village House Furnishing Caps

- **Date**: 2026-12-09
- **Status**: Accepted
- **Amends**: [ADR-025](ADR-025-villages-from-real-structures-and-trader-npcs.md), [ADR-027](ADR-027-organic-village-layout-and-generated-buildings.md), [ADR-053](ADR-053-smelting-furnace.md)
- **Scope**: `engine/Carbon.Maps/Settlements/Buildings/`, `engine/Carbon.Maps/Building/Storage/`, `engine/Carbon.Maps/Streaming/ChunkDelta*.cs`, `contracts/Carbon.Contracts.Items/`, `server/`, `desktop/`, `resources/localization/`

## Context

Village houses (`VillageBuildingRole.House`) could previously generate up to 2 beds and 1–3 chests across their front and back rooms, and chests could spawn adjacent or diagonally next to exterior or interior doors. In addition, `StructureKind.WoodChest` (`id: wood_chest`) was decorative/structural only and had no item storage behavior.

## Decision

- **D1 — Village house furnishing caps & door clearance (`GeneratorVersion = 36`)**:
  - `VillageBuildingFurnisher` limits every `VillageBuildingRole.House` to at most **1 `WoodBed`** and **1 `WoodChest`**.
  - `VillageFurniturePlacer.TryPlaceChest` enforces door clearance by rejecting any anchor within Chebyshev distance 1 (`dx in [-1..1]`, `dy in [-1..1]`) of any `DoorCell`.
  - Bumps `ProceduralWorldGenerator.GeneratorVersion` to **36**.
- **D2 — 18-slot storage container (`ChestState`)**:
  - Each placed `WoodChest` holds 18 `StoredItemSlot` entries (preserving `ItemId`, `Quantity`, `InstanceId`, `Durability`, `UpgradeLevel`, `FreshnessSeconds`, `EnchantLines`, `EnchantCount`).
  - Contents live in `ChunkDelta.Chests` (server-side only, never replicated in `MapChunkDelta`, and never bumping chunk revision).
- **D3 — Persistence (`ChunkDeltaCodec` format v9)**:
  - `ChunkDeltaCodec` advances `FormatVersion` to **9**, appending serialized chest slot contents after the furnace section.
  - `Deserialize` continues to accept v8 blobs (treating omitted chests as empty) so existing worlds remain loadable.
- **D4 — Wire protocol (`WireProtocol.Version = 27`)**:
  - Appends `ItemOpCode.ChestOpen` (`0x40D0`), `ItemOpCode.ChestTransfer` (`0x40D1`), and `ItemOpCode.ChestStatus` (`0x40D4`) with pooled S2C dispatch.
- **D5 — Permissions & demolition**:
  - Unowned and faction/village chests are publicly usable. Player-owned chests check `BuildPermissionTable.CanModify(actorOwnerId, ownerId)`.
  - Demolishing a stocked chest spills all stored `ItemSlot` entries as ground loot during the periodic `ChestService` sweep.
  - 2026-12-26: the sweep is run by `ChestRound` and the spill is done by `ChestSpill` (prompt 202); the behaviour is unchanged.

## Consequences

- Existing village houses are capped cleanly at 1 bed and 1 chest, with chests kept clear of doors.
- Players can open, deposit into, and withdraw from any accessible `WoodChest` with full item metadata preserved across server restarts and zone transfers.
