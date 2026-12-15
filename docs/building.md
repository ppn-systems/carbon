# Building: Blueprint, Construction & Deconstruction

Tile-based construction (`engine/Carbon.Maps/Building/`), configured by `resources/config/structures.json` (synced per ADR-014, persisted per [ADR-011](adr/ADR-011-construction-sites-in-chunk-delta.md)).

## 1. Lifecycle & Rules

```
PlaceBlueprint ──► Blueprint ──DeliverMaterials──► Frame ──ApplyConstructionWork──► Complete
                       └──── CancelBlueprint (100% refund) ─────────────────────────┘
Complete ──ApplyDeconstructionWork──► Removed (75% refund)  |  0 HP ──► Removed (25% drop)
```

All mutations validate server-side through `PlacementValidator` and `ConstructionEngine` (`engine/Carbon.Maps/Building/` → `OpStatus`):
- **Terrain & Overlap**: Rejects water (`BlockedByWater`), cliffs (`BlockedByCliff`), low affordance (`InsufficientAffordance`), natural props, other sites/structures (non-floors may sit on finished floors), live entities on solid footprints (`BlockedByEntity`), missing floor (`RequiresFloor`), or doors without opposite walls (`RequiresWallsOnSides`).
- **Reach & Permissions**: `placementReachTiles` (4) for place/cancel, `builderReachTiles` (3) for deliver/work/deconstruct. Only owner or granted guests (`IBuildPermissions` / `build_permissions` table) may modify; faction settlements return `ProtectedSettlement` ([villages-and-traders.md](villages-and-traders.md)).

## 2. Server & Advanced Features

`ConstructionService` (`server/Carbon.Application/World/Construction/ConstructionService.cs`) drives build jobs on the fixed tick:
- **Architect Palette (`[B]`) & Builder's Hammer**: Placement requires carrying a `ToolCapabilities.Build` hammer matching `def.ToolTier` ([ADR-047](adr/ADR-047-builders-hammer-and-smart-architectural-tiles.md)); supports `[R]` rotation and drag-batch placement (`MapStructurePlaceBatch`, `0x1107`).
- **Upgrades, Repairs, Uninstall ([ADR-046](adr/ADR-046-construction-upgrades.md))**: Replace-in-place wall/floor upgrades swap atomically with 75% old refund; `MapStructureRepair` (`0x1108`) repairs over ticks; `MapStructureUninstall` (`0x1109`) packs `minifiable` furniture with 100% refund.
- **Smart Tiles & Rooms**: `SmartStructureBaker` handles 16-state autotiled walls, auto-doors (`DoorAutomationService`), and `FloorBeneath` underlays. `RoomRoleClassifier` grants bonuses for `Bedroom` (+25% sleep stamina), `Workshop` (+25% craft XP), `Kitchen` (+15% meal restore), and `Storeroom`.
- **No-Roof & Permissions**: `MapRoofToggle` (`0x110B`) toggles open-sky tiles (`ChunkDelta` v7); `MapBuildPermissionUpdate` (`0x110A`) persists guest access.
- **Sync**: `MapConstructionChanged` (`0x1133`) pushes stage changes and 10% progress steps to client `ConstructionMarkerBook`. Deconstruction progress is in-memory only.
