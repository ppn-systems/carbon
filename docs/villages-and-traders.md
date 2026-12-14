# Villages, Traders & Blacksmith

Generated tile-built settlements, deterministic restocking traders, and village blacksmiths ([ADR-025](adr/ADR-025-villages-from-real-structures-and-trader-npcs.md), [ADR-027](adr/ADR-027-organic-village-layout-and-generated-buildings.md)).

## 1. Village Generation & Materialization

- **Styles (`resources/config/village_buildings.json`)**: `temperate`, `desert`, `snow`, `swamp` (stilted `PlankDeck`). Validated by `VillageBuildingCatalog.Parse`. Editing requires bumping `ProceduralWorldGenerator.GeneratorVersion`.
- **Shared footprint sizing**: Server and client (`MultiplayerSession.CreateWorldGenerator`) both pass their loaded/synced `structures.json` (`StructureCatalog`) to `ProceduralWorldGenerator`.
- **Buildings (`VillageBuildingGenerator`)**: Rectangle/L-shape buildings (1–3 rooms with interior doors, south entrance, porch/yard apron, reachable furniture) for `House`, `Smithy`, `Store`, `Storehouse`, `Stall`.
- **Streets & Paving (`VillagePlanner`)**: Main street + side lanes branching from the well square (disconnected from `RoadNetwork`), paved with yard masonry (`LandmarkLayout.PavedTiles`) and door paths (`Paths`).
- **Materialization (`VillageMaterializer`)**: Idempotently places walls/doors/floors then furniture on `BuildingGrid` with owner `StructureOwners.Village` before chunk population or `MapChunkDelta` dispatch.
- **Protection (`PlacementValidator` / `StructureOwners`)**: Faction-owned tiles (`>= StructureOwners.FactionRangeStart`) reject player deconstruction, tool damage, and blueprint placement (`ProtectedSettlement`); doors open for everyone.
- **Art & Roofs**: Multi-tile structures (`size: [w, h]`) stamp at anchor. `RoofRenderer` draws wall-matched roofs, cuts away the occupied building, and fades nearby roofs (0.3 → opaque at 3.5 tiles).
- **NPCs (`SettlementNpcSpawner`)**: 1 guard by the well, 1 blacksmith at the smithy forge, plus traders at `store` and `stall`.

## 2. Traders & Blacksmith

- **Profiles (`resources/config/traders.json`)**: Server-only, hot-reloaded. Defines `Merchant` (stall, regional goods), `General trader` (store, basics/consumables), and `Blacksmith` (smithy + sanctuary, weapons/armor/tools).
- **Deterministic Epochs**: `epoch = floor((unixSeconds + jitter(trader)) / period)`. Stock is rolled deterministically from `(secretKey, traderKey, epoch, profile, style)` via `TraderStockRoller` (ADR-026); only sold quantities (`TraderBook`) persist in `trader_stock`.
- **Server & Wire**: `TradeService` drains commands on world tick (175 px reach).
  - C2S: `TraderOpen` (`0x4040`), `TraderSellBatch` (`0x4052`), `TraderBuyBatch` (`0x4053`) — atomic batch validation with `PricesChanged` / `Conflict` guards.
  - S2C: `TraderStock` (`0x4048`), `TraderBatchResult` (`0x4054`).
- **Blacksmith Repair & Forge**: Repairs use `RepairItemRequest` (`0x4050`, [ADR-028](adr/ADR-028-material-repair-per-item.md)); **Enhance…** opens the forge window (`U`, [ADR-024](adr/ADR-024-forge-enhancement-outcomes.md)).
- **Desktop**: `TradeModalWidget` + `TradeBasket` + `TraderSession`.

## 3. Verification

Tested by `VillageGenerationTests`, `LandmarkCollisionTests`, `VillageStructureKitTests`, `VillageStreetTests`, `SettlementNpcSpawnerTests`, `RoofRendererTests`, `TraderTests`, and `TraderWorldTests`.
