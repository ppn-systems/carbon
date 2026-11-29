# ADR-047: Builder's Hammer Tool Gate & Smart Architectural Tile Baking

- **Status:** Accepted
- **Date:** 2026-11-28
- **Supersedes:** Legacy non-consumed structure kit items for placeable architecture

## Context

1. After adopting RimWorld-style blueprints and construction sites (ADR-011, ADR-046), structure kits (`wood_wall`, `stone_wall`, `workbench_kit`, etc.) were no longer consumed when placing blueprints — real materials came from `structures.json` via `DeliverMaterials`. Holding 22 non-consumed kit items consumed over half of the 36-slot bag, caused double crafting costs, and left catalog entries (`MetalWall`, `MetalDoor`, `Campfire`, bridge/defense kits) disconnected.
2. Meanwhile, placed architectural structures rendered identically per tile regardless of neighbors: walls always drew bottom facades and drop shadows vertically, doors only rendered front-facing even inside North–South walls, and floors left gaps or vanished underneath placed doors and furniture (`CoveredFloor`).

## Decision

### 1. Tiered Builder's Hammer (`ToolCapabilities.Build`)
- Add `ToolCapabilities.Build = 1 << 5`.
- Replace all 23 non-consumed structure kit items (keeping `sapling` as a consumable `Placeable` plant) with 3 progressive Builder's Hammer tools:
  - `wood_hammer` (Tier 1): wood structures, doors, floors, campfires, basic stations/furniture.
  - `iron_hammer` (Tier 2): stone walls/doors, sandstone walls, forge anvils.
  - `crystal_hammer` (Tier 3): metal walls/doors and all lower tiers.
- Both server gating (`HasBuildToolForLocked`, active in `WorldCommandExecutor` `requireBuildTool: true`) and `ConstructionService.TryCreateActor` evaluate `ItemRules.GetBestBuildToolTier(inventory)` against `Math.Max(1, def.ToolTier)`.
- Client `[B]` Architect Build Palette displays structures grouped by category with build-hammer tier readiness; holding a Builder's Hammer lets primary/secondary clicks open the Build Palette directly.

### 2. Smart Architectural Rendering (`SmartStructureBaker`)
- **Walls (`WoodWall`, `StoneWall`, `SandstoneWall`, `MetalWall`):** Seamless 16-state cardinal autotiling (`WallAutotiler`). Top caps flow continuously across connected tiles; South facades and ground cast shadows appear only on exposed southern borders (`!hasS`); outer edge bevels and rims appear only on exposed perimeter edges.
- **Doors (`WoodDoor`, `StoneDoor`, `MetalDoor`):** Mark doors `"rotatable": true` in `structures.json`; `BuildingService.PlaceBlueprint` auto-aligns door orientation to N–S or E–W enclosing walls when placed inside a one-axis corridor. `SmartStructureBaker` renders distinct horizontal and vertical 2.5D doorways (both closed, open, and in the live ghost preview).
- **Floors (`WoodFloor`, `StoneFloor`, `PlankDeck`, `WoodBridge`) & `FloorBeneath`:** Fill the full 32×32 tile without grass gaps, draw perimeter curbs/trim only along unfloored/unwalled edges, vary seams deterministically by world tile hash, and bake `StructureRecord.FloorBeneath` underneath doors, pillars, stations, and furniture, with cross-chunk invalidation on chunk boundaries.
