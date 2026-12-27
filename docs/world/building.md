# Building: Blueprint, Construction & Deconstruction

Tile-based construction (`engine/Carbon.Maps/Building/`), configured by `resources/config/structures.json` (synced per ADR-014, persisted per [ADR-011](../adr/ADR-011-construction-sites-in-chunk-delta.md)).

## 1. Lifecycle & Rules

```
PlaceBlueprint ──► Blueprint ──DeliverMaterials──► Frame ──ApplyConstructionWork──► Complete
                       └──── CancelBlueprint (100% refund) ─────────────────────────┘
Complete ──ApplyDeconstructionWork──► Removed (75% refund)  |  0 HP ──► Removed (25% drop)
```

All mutations validate server-side (`engine/Carbon.Maps/Building/` → `OpStatus`). `ConstructionEngine` puts the parts of one world together: `PlacementRule` (whether a piece may be placed, and what the client previews with), `StructureRights` (what covers a tile and who may change it), `ConstructionSites`, `StructureMaintenance` (taking down, repair, packing up) and `RaidDamage`.
- **Terrain & Overlap**: Rejects water (`BlockedByWater`), cliffs (`BlockedByCliff`), ground too soft for the piece (`InsufficientAffordance`; a finished floor carries anything, so lay one first), natural props, other sites/structures (see Floors below), live entities on solid footprints (`BlockedByEntity`), missing floor (`RequiresFloor`), or doors without opposite walls (`RequiresWallsOnSides`).
- **Reach & Permissions**: `placementReachTiles` (4) for place/cancel, `builderReachTiles` (3) for deliver/work/deconstruct. Who may change what is below.
- **What the hand reaches** ([ADR-174](../adr/ADR-174-what-the-hand-reaches.md)): using a thing, a door included, asks more than distance. Rock, a wall, a door or a step in height between keeps the hand off; furniture, stations, trunks, boulders and water do not. Orders to build and blows at pieces keep their own rule.
- **Floors** ([ADR-192](../adr/ADR-192-a-floor-under-what-stands.md)): a piece stands on a finished floor of any ground, and a floor may be ordered under a station, furniture, a pillar or a door that already stands. It takes work like any floor; the piece keeps everything, and a different floor replaces the one there with the upgrade's share back. It needs the right to change the piece and the floor there. The floor laid is the piece owner's (a floor replaced stays its owner's; under a piece of nobody, the layer's). Walls, farm plots, sprinklers, bridges, what stands on a bridge and the world's own pieces take none. A floor still ordered is no floor yet: nothing is placed on it until it is finished.
- **Bridges**: a tile is bridged when its piece or its floor below is a bridge. Over water only a bridge replaces a bridge.

### Orders and frames

- A builder works one order at a time. A new order goes to the front; the frame it replaces heads the queue (32 long, `BuilderBacklog`). Cancelling the frame at work goes on with the next. An order with no room is refused.
- Placing the same piece on an open frame you may build on takes up the work there: the way back after a death, a break or a restart.
- A frame may be cleared by its builder, the builder's guests, the owner of the floor below and an operator in creative mode.
- A character may have at most 64 open frames without any material; one more is refused. Frames with material have no limit.
- A frame whose whole cost is its own kit (the decorations) asks for no tool.
- A job that pauses for material or a better tool tells the builder once.
- A site keeps what was delivered of which item. When a builder works on it, deliveries the cost no longer names are laid beside the site; the rest counts. Cancelling gives everything back.

### Who may change what

[ADR-136](../adr/ADR-136-what-a-player-builds-stays-theirs.md); the rule is `BuildAuthority`. It covers a blow, taking down, repair, packing up, replacing, cancelling a site and the no-roof mark. The first line that fits decides:

| Piece | Who may change it |
| :--- | :--- |
| A faction's (generated villages, Skyhaven, its balloon) | Nobody else (`ProtectedSettlement`) |
| Nobody's | Everybody |
| A player's | The owner and those they trust (`build_permissions`), the owner of the floor it stands on (not that owner's guests), an operator in creative mode |

- A swing needs a line of sight to the piece. A refused blow leaves it as it was and tells the striker "Not your building", at most once in 3 seconds. Monsters, traps and base defence damage pieces as before.
- Using is not changing: doors, chests, furnaces and farm plots have their own access rules.
- On another player's floor only who may change the floor can build. The floor stays its owner's when a piece on it is taken away.
- A wall or floor upgrade by a guest stays the host's; the guest pays the materials.
- A **walled-in** player may break a solid piece that holds them and stores nothing, even a stranger's. Walled in: walking or swimming from their tile, with every door open, they stay inside at most 300 tiles and reach no ladder, cave mouth or balloon. Rock, cliffs and what others built close the area; water, trees and boulders do not, and pieces the player may change themselves count as open, so walling oneself in gives no right.
- A world without building refuses every building order, placing a kit or sapling from the hand included.

Work on taking a piece down belongs to that piece: walking away keeps it, and another piece on the tile starts from nothing.

## 2. Server & Advanced Features

`BuildJobSteps` (`server/Carbon.Application/World/Construction/BuildJobSteps.cs`) drives build jobs on the fixed tick:
- **Architect Palette (`[B]`) & Builder's Hammer**: Placement requires carrying a `ToolCapabilities.Build` hammer matching `def.ToolTier` ([ADR-047](../adr/ADR-047-builders-hammer-and-smart-architectural-tiles.md)), except that a kit in the active slot places its own piece without one and needs only reach, not sight; supports `[R]` rotation and drag-batch placement (`MapStructurePlaceBatch`, `0x3024`).
- **Hints**: a structure with a `structure.<id>.hint` text shows it under its name in the palette's inspection strip: the two sprinklers ([farming.md](farming.md)) and the standing and wall torches.
- **Materials from chests ([ADR-123](../adr/ADR-123-craft-from-nearby-chests.md))**: building takes from the bag first, then from the chests in reach of the builder (8 tiles; a Storeroom chest 16 tiles from the site), under the rules of [economy.md](../gameplay/economy.md). A build job takes nothing while the bag is locked (trade, vault commit). The build palette shows `bag + storage`, counted around the player, so a Storeroom chest far from the player but near the site pays without being shown.
- **Upgrades, Repairs, Uninstall ([ADR-046](../adr/ADR-046-construction-upgrades.md))**: Replace-in-place wall/floor upgrades swap atomically with 75% old refund; `MapStructureRepair` (`0x3026`) repairs over ticks; `MapStructureUninstall` (`0x3028`) packs `minifiable` furniture with 100% refund.
- **Smart Tiles & Rooms**: On the client `StructureTileBaker` draws a tile with the baker of its kind, with 16-state autotiled walls and `FloorBeneath` underlays; doors open by themselves (`AutoDoors`). `RoomRoleClassifier` gives a closed room one role, the first that fits: `Workshop` (a workbench, forge anvil, furnace or alchemy bench; hand crafting there grants +25% of its craft Power), `Kitchen` (a stove or cooking pot; a meal finished there restores +15% HP, mana and stamina, not more food), `Bedroom` (a wooden bed; sleeping in it adds `bedroomRestBonus` of `needs.json` to the room's rest bonus, [ADR-125](../adr/ADR-125-sprinklers-and-bedroom-rest.md)) and `Storeroom` (two chests or shelves; no bonus).
- **Decoration ([ADR-092](../adr/ADR-092-home-decoration.md))**: twelve `minifiable`, rotatable furniture pieces that never collide. Each definition's `cosiness` (1–5; table, shelf and torches 1) is summed per closed room by `RoomCosinessIndex`: a second piece of the same kind counts half, later ones nothing. `cosiness.thresholds` 8 / 16 / 28 give *warm*, *cosy*, *luxurious* ([survival-needs.md](survival-needs.md)). Blueprints and pieces outside a closed room count nothing; scores are never stored or sent, and a room is rescanned only after a structure in or around it is placed or removed. The client scores its own copy of the room and shows a badge above the rest gauge, unless the walls belong to another owner. A category with more cards than the palette holds pages through them.

  | Piece | Points | Size | Materials |
  | :--- | :---: | :---: | :--- |
  | `rug_small` | 2 | 1x1 | 3 cloth |
  | `rug_large` | 3 | 2x2 | 6 cloth, 2 silk thread |
  | `chair` | 1 | 1x1 | 3 wood plank |
  | `bench` | 2 | 2x1 | 5 wood plank |
  | `painting` | 3 | 1x1 | 2 wood plank, 3 cloth, 1 rough gem |
  | `banner` | 2 | 1x1 | 1 wood plank, 4 cloth |
  | `potted_plant` | 1 | 1x1 | 2 stone chunk, 3 berries |
  | `flower_vase` | 2 | 1x1 | 3 stone chunk, 1 amber sap |
  | `fireplace` | 4 | 1x1 | 12 stone chunk, 2 steel ingot |
  | `chandelier` | 5 | 1x1 | 2 gold ingot, 2 pearl |
  | `weapon_rack` | 3 | 1x1 | 4 wood plank, 1 steel ingot |
  | `fish_tank` | 5 | 1x1 | 3 pearl, 2 iron ingot, 2 cloth |

- **No-Roof & Permissions**: `MapRoofToggle` (`0x302C`) toggles open-sky tiles (kept in the chunk's `ChunkDelta`), and everybody near is told (`MapStructureChanged.NoRoof`); on a bare tile in a closed room the right is asked of the owners of its walls, more than half of the owned wall being enough; `MapBuildPermissionUpdate` (`0x302A`) persists guest access. In chat `/trust <name>` grants it and `/untrust <name>` takes it back; the named character must be online, in any world, and the change counts at once in every world.
- **Arrival ground**: on a server nobody can place anything within 10 tiles of the Overworld's spawn tile, or within 3 tiles of the arrival tile at a cave mouth or under a cave ladder, so nobody can be walled in. The answer is the one around the event boss's spot. What already stands there stays and can be taken down. A local world for one player has no closed ground.
- **Sync**: `MapConstructionChanged` (`0x3821`) pushes stage changes and 10% progress steps to client `ConstructionMarkerBook`. Deconstruction progress is in-memory only; a builder who dies, loses the link or leaves the world ends the bar of a piece half taken down, unless another builder is at it, and what was worked off stays.

## 3. Base defence

A Guard Post lets its owner start a battle for the structures around it. While a battle runs, the tiles of structures it has broken are locked, and those structures are rebuilt when it ends; see [base-defence.md](base-defence.md).

![The inspection strip with the hint of the steel sprinkler](../screenshots/world/build-palette.png)
