# Villages, Traders & Blacksmith

Generated tile-built settlements, deterministic restocking traders, and village blacksmiths ([ADR-025](../adr/ADR-025-villages-from-real-structures-and-trader-npcs.md), [ADR-027](../adr/ADR-027-organic-village-layout-and-generated-buildings.md)).

## 1. Village Generation & Materialization

- **Styles (`resources/config/village_buildings.json`)**: `temperate`, `desert`, `snow`, `swamp` (stilted `PlankDeck`). Validated by `VillageBuildingCatalog.Parse`. Editing requires bumping `ProceduralWorldGenerator.GeneratorVersion`.
- **Shared footprint sizing**: Server and client (`ZoneGenerators.CreateWorldGenerator`) both pass their loaded/synced `structures.json` (`StructureCatalog`) to `ProceduralWorldGenerator`.
- **Buildings (`VillageBuildingGenerator`)**: Rectangle/L-shape buildings (1–3 rooms with interior doors, south entrance, porch/yard apron, reachable furniture) for `House`, `Smithy`, `Store`, `Stall`.
- **Streets & Paving (`VillagePlanner`)**: Main street + side lanes branching from the square with its fire (no road leads from one village to another), paved with yard masonry (`LandmarkLayout.PavedTiles`) and door paths (`Paths`).
- **Materialization (`VillageMaterializer`)**: Idempotently places walls/doors/floors then furniture on `BuildingGrid` with owner `StructureOwners.Village` before chunk population or `FetchMapChunkReply` dispatch.
- **Protection (`BuildAuthority` / `StructureOwners`)**: Faction-owned tiles (`>= StructureOwners.FactionRangeStart`) reject player deconstruction, tool damage, and blueprint placement (`ProtectedSettlement`); doors open for everyone.
- **Art & Roofs**: Multi-tile structures (`size: [w, h]`) stamp at anchor. `RoofRenderer` draws wall-matched roofs; `RoofOpacity` keeps a roof whole from the street, shows it at 35 % over a hero who stands behind it and takes it away for the building he stands in, in 180 ms; what stands on the floor of a closed house is drawn under it (`RoofCover`).
- **House fronts (`FacadeRenderer`)**: the roof stops short of a south wall that faces the open, and the freed strip shows its front: plaster with timber under shingle and thatch, stone under slate and metal, clay under a flat roof, with a plinth, the door, windows (never over the door or sign) and the trade sign. Windows light at night, at most three lights per house (`HouseLights`); one window in five stays dark. A house throws a shadow that follows the sun (`HouseShadowPainter`; a fixed strip on Low) and costs at most 500 quads, shared by its rooms; shingle joints give way to larger shingles on big roofs, and Low draws rows only.
- **Paving, ledges and standing things (baked)**: stone floors are slabs of one, two or four half-tile cells that cross tile borders, curbed where they end and tufted against grass. A ledge is rock in columns with tufts over its lip and stones at its foot (`CliffBaker`). Furniture, pillars and stations throw a contact shade.
- **NPCs (`SettlementCast`, placed by `VillagePopulation`)**: a guard by the square's fire, a blacksmith at the smithy forge, traders at `store`, `stall`, the ore exchange and the food market, a scroll merchant and a fortune teller.
- **Standing about**: a villager rests 5 to 12 seconds at each waypoint (`PatrolPause`; a monster on watch keeps its 20 ticks). It chooses a resting place that holds nothing but floor and has no station or furniture just north of it, so it hides no fire or stall (`ITileWalkabilityGrid.IsClearToStandOn`). While it stands, the client decides whom it looks at (`VillagerAttention`): the hero near enough to talk, else another standing villager within 80 px for 4 to 6 seconds, else south. Nothing of it goes over the wire.
- **Work and lamps**: each of the fifteen has a lamp and a loop of its own trade. After dark the guard carries its lantern in the hand (`afterDark` in its rig).

### Names and signs ([ADR-152](../adr/ADR-152-a-village-has-a-name.md))

- **What a village is**: `PointOfInterestKinds.IsVillage` says which points of interest are villages.
- **Name**: `VillageNaming` gives a number from 0 to 47 from the public seed and the tile of the centre; `[village_name]` holds 48 names for each land, so every language shows the same line. Two villages with one number are more than 2,000 tiles apart. The client works it out; nothing is sent or stored.
- **Where it is said**: the World Map, a banner on entering (3 seconds, not again within 5 minutes), the sign, the wandering trader's notices, waystone destinations, quest goals, the bounty board and the frame of a guard or trader. A village nobody has seen has no name.
- **Signs**: `village_sign` (`StructureKind.VillageSign`, 61) stands beside the outer end of each main street, at least 12 tiles from the centre, off every path, paving and plot. The village owns it; no player builds or removes it. The name shows over it within 3 tiles when nothing interactable is nearer.
- **Your own places**: after a waystone was used, the World Map shows the waystones and the home bed of the last list that lie in this world. One whose tile is loaded and holds no such structure is not shown.

## 2. Traders & Blacksmith

- **Profiles (`resources/config/traders.json`)**: Server-only, hot-reloaded. Defines `Merchant` (stall, regional goods), `General trader` (store, basics/consumables), and `Blacksmith` (smithy + sanctuary, weapons/armor/tools).
- **Deterministic Epochs**: `epoch = floor((unixSeconds + jitter(trader)) / period)`. Stock is rolled deterministically from `(secretKey, traderKey, epoch, profile, style)` via `TraderStockRoller` (ADR-026); only sold quantities (`TraderBook`) persist in `trader_stock`.
- **Server & Wire**: `TradeService` drains commands on world tick to `TraderCounter` (175 px reach, with no rock, wall, door or step in height between; [ADR-174](../adr/ADR-174-what-the-hand-reaches.md)).
  - C2S: `OpenTrader` (`0x50C0`), `SellItemsToTrader` (`0x50C2`), `BuyItemsFromTrader` (`0x50C4`) — atomic batch validation with `PricesChanged` / `Conflict` guards.
  - S2C: `OpenTraderReply` (`0x58C0`), `TradeWithTraderReply` (`0x58C1`).
- **Blacksmith Repair & Forge**: Repairs use `RepairItem` (`0x50A2`, [ADR-028](../adr/ADR-028-material-repair-per-item.md)); **Enhance…** opens the forge window (`U`, [ADR-024](../adr/ADR-024-forge-enhancement-outcomes.md)).
- **Desktop**: `TradeModalWidget` + `TradeBasket` (its `SaleBasket` and `PurchaseCart`) + `TraderSession`.

## 3. Wandering Trader ([ADR-089](../adr/ADR-089-wandering-trader.md))

- **Schedule (`WanderingSchedule`)**: every 2 hours of wall-clock time each village has a 15 % chance of a 30-minute visit, rolled from a secret server key and the village key, so it survives restarts. Skyhaven and the other worlds are never visited.
- **Server (`WanderingTraderService`)**: once a second, tells each player within 400 tiles that the trader has arrived, and again 5 minutes before departure with the minutes left (`SystemNoticeKind` 53, 54). Whoever first comes in those 5 minutes hears only that it is leaving. The server also adds NPC `212` beside the square's fire of a loaded village. A purchase after departure is refused.
- **Wares (the `wanderer` profile, `traders.json:profiles`)**: 5 slots of 1–3 units (a treasure map comes singly), gold only, 2–3 times the list price (`priceMarkupPercent` 150, variance 50), no buyback. The stock restocks once per 2-hour window, so one visit has one stock, shared by every player and kept in `trader_stock`.
- **Desktop**: the arrival and leaving lines, a minimap icon of its own, and a trade window without a sell side.

| Ware | List price | Wandering price |
| :--- | ---: | :--- |
| `enchant_scroll_minor` | 80 | 160–240 |
| `cleansing_scroll` | 120 | 240–360 |
| `steel_ingot` | 28 | 56–84 |
| `silverthorn_ingot` | 32 | 64–96 |
| `gold_ingot` | 55 | 110–165 |
| `emberite_ingot` | 66 | 132–198 |
| `starfall_ingot` | 120 | 240–360 |
| `slime_core` | 60 | 120–180 |
| `stone_core` | 55 | 110–165 |
| `ash_essence` | 70 | 140–210 |
| `rough_gem` | 150 | 300–450 |
| `sapling` | 1 | 2–3 |
| `old_treasure_map` (one at a time) | 40 | 80–120 |

## 4. Verification

Tested by `VillageGenerationTests`, `LandmarkCollisionTests`, `VillageStructureKitTests`, `VillageStreetTests`, `VillagePopulationTests`, `VillagerRestsTests`, `VillagerAttentionTests`, `VillagerArtTests`, `SettlementCastTests`, `VillageNamingTests`, `VillageNamesTests`, `VillagePlacementPinTests`, `VillageSignTests`, `VillageArrivalTests`, `NearbyVillageSignTests`, `VillageTellingTests`, `OwnPlaceMarkTests`, `RoofRendererTests`, `TraderTests`, `WanderingTraderTests`, `WanderingTraderClientTests`, and `TraderWorldTests`.
