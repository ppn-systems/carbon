# Villages, Traders & Blacksmith

Generated tile-built settlements, deterministic restocking traders, and village blacksmiths ([ADR-025](../adr/ADR-025-villages-from-real-structures-and-trader-npcs.md), [ADR-027](../adr/ADR-027-organic-village-layout-and-generated-buildings.md)).

## 1. Village Generation & Materialization

- **Styles (`village_buildings.json:styles`)**: the wall, door, floor and porch of each land's village (the swamp stands on a `PlankDeck`). Validated by `VillageBuildingCatalog.Parse`. Editing requires bumping `ProceduralWorldGenerator.GeneratorVersion` and a new build ([server settings](../technical/server-settings.md)).
- **Shared footprint sizing**: Server and client (`ZoneGenerators.CreateWorldGenerator`) both pass their loaded/synced `structures.json` (`StructureCatalog`) to `ProceduralWorldGenerator`.
- **Buildings (`VillageBuildingGenerator`)**: Rectangle/L-shape buildings (rooms with interior doors, south entrance, porch/yard apron, reachable furniture) for `House`, `Smithy` and `Store`; the stall, plaza, ore exchange, food market and shrine are prefabs (`VillagePrefabTemplates`).
- **Streets & Paving (`VillagePlanner`)**: Main street + side lanes branching from the square with its fire (no road leads from one village to another), paved with yard masonry (`LandmarkLayout.PavedTiles`) and door paths (`Paths`).
- **Materialization (`VillageMaterializer`)**: Idempotently places walls/doors/floors then furniture on `BuildingGrid` with owner `StructureOwners.Village` before chunk population or `FetchMapChunkReply` dispatch.
- **Protection (`BuildAuthority` / `StructureOwners`)**: Faction-owned tiles (`>= StructureOwners.FactionRangeStart`) reject player deconstruction, tool damage, and blueprint placement (`ProtectedSettlement`); doors open for everyone.
- **Art & Roofs**: Multi-tile structures (`size: [w, h]`) stamp at anchor. `RoofRenderer` draws wall-matched roofs; `RoofOpacity` keeps a roof whole from the street, shows it see-through (`RoofOpacity.OverHero`) over a hero who stands behind it and takes it away for the building he stands in, with a short fade; what stands on the floor of a closed house is drawn under it (`RoofCover`).
- **House fronts (`FacadeRenderer`)**: the roof stops short of a south wall that faces the open, and the freed strip shows its front: plaster with timber under shingle and thatch, stone under slate and metal, clay under a flat roof, with a plinth, the door, windows (never over the door or sign) and the trade sign. Windows light at night, a house gives only so many window lights (`HouseLights.MaxWindowLights`); some windows stay dark. A house throws a shadow that follows the sun (`HouseShadowPainter`; a fixed strip on Low) and costs at most `QuadBudget.PerHouse` quads, shared by its rooms; shingle joints give way to larger shingles on big roofs, and Low draws rows only.
- **Paving, ledges and standing things (baked)**: stone floors are slabs of one, two or four half-tile cells that cross tile borders, curbed where they end and tufted against grass. A ledge is rock in columns with tufts over its lip and stones at its foot (`CliffBaker`). Furniture, pillars and stations throw a contact shade.
- **NPCs (`SettlementCast`, placed by `VillagePopulation`)**: a guard by the square's fire, a blacksmith at the smithy forge, traders at `store`, `stall`, the ore exchange and the food market, a scroll merchant and a fortune teller.
- **Standing about**: a villager rests a while at each waypoint (`PatrolPause`; a monster on watch keeps `PatrolPause.BriefTicks`). It chooses a resting place that holds nothing but floor and has no station or furniture just north of it, so it hides no fire or stall (`ITileWalkabilityGrid.IsClearToStandOn`). While it stands, the client decides whom it looks at (`VillagerAttention`): the hero near enough to talk, else a standing villager close by (`VillagerAttention.NeighbourPx`) for a few seconds, else south. Nothing of it goes over the wire.
- **Work and lamps**: each villager has a lamp and a loop of its own trade. After dark the guard carries its lantern in the hand (`afterDark` in its rig).

### Names and signs ([ADR-152](../adr/ADR-152-a-village-has-a-name.md))

- **What a village is**: `PointOfInterestKinds.IsVillage` says which points of interest are villages.
- **Name**: `VillageNaming` gives a number below `VillageNaming.Count` from the public seed and the tile of the centre; the [village_name] section of the language files holds that many names for each land, so every language shows the same line. Two villages with one number are more than 2,000 tiles apart. The client works it out; nothing is sent or stored.
- **Where it is said**: the World Map, a banner on entering (not again within `VillageArrival.QuietMinutes`), the sign, the wandering trader's notices, waystone destinations, quest goals, the bounty board and the frame of a guard or trader. A village nobody has seen has no name.
- **Signs**: `village_sign` (`StructureKind.VillageSign`) stands beside the outer end of each main street that ends far enough from the centre (`VillageSigns.EntranceTiles`), off every path, paving and plot. The village owns it; no player builds or removes it. The name shows over it within `NearbyVillageSign.CaptionTiles` when nothing interactable is nearer.
- **Your own places**: after a waystone was used, the World Map shows the waystones and the home bed of the last list that lie in this world. One whose tile is loaded and holds no such structure is not shown.

## 2. Traders & Blacksmith

- **Profiles (`traders.json:profiles`)**: Server-only, hot-reloaded. Each says what one trader stocks and buys back: regional goods at the stall, building and travel basics at the store, ore, food, weapons, armor and tools at the blacksmith, skill scrolls, and the wandering trader's wares.
- **Deterministic Epochs**: `epoch = floor((unixSeconds + jitter(trader)) / period)`. Stock is rolled deterministically from `(secretKey, traderKey, epoch, profile, style)` via `TraderStockRoller` (ADR-026); only sold quantities (`TraderBook`) persist in `trader_stock`.
- **Server & Wire**: `TradeService` drains commands on world tick to `TraderCounter` (reach `InteractionReach.TalkPx`, with no rock, wall, door or step in height between; [ADR-174](../adr/ADR-174-what-the-hand-reaches.md)).
  - C2S: `OpenTrader` (`0x50C0`), `SellItemsToTrader` (`0x50C2`), `BuyItemsFromTrader` (`0x50C4`) — atomic batch validation with `PricesChanged` / `Conflict` guards.
  - S2C: `OpenTraderReply` (`0x58C0`), `TradeWithTraderReply` (`0x58C1`).
- **Blacksmith Repair & Forge**: Repairs use `RepairItem` (`0x50A2`, [ADR-028](../adr/ADR-028-material-repair-per-item.md)); **Enhance…** opens the forge window (`GameAction.Forge`, [ADR-024](../adr/ADR-024-forge-enhancement-outcomes.md)).
- **Desktop**: `TradeModalWidget` + `TradeBasket` (its `SaleBasket` and `PurchaseCart`) + `TraderSession`.

## 3. Wandering Trader ([ADR-089](../adr/ADR-089-wandering-trader.md))

- **Schedule (`WanderingSchedule`)**: in every window of wall-clock time (the restock period of its profile) each village may be visited (`WanderingSchedule.ChancePercent`) for `WanderingSchedule.VisitSeconds`, rolled from a secret server key and the village key, so it survives restarts. Skyhaven and the other worlds are never visited.
- **Server (`WanderingTraderService`)**: once a second, tells each player within `WanderingTraderService.NoticeRadiusTiles` that the trader has arrived, and again shortly before departure (`WanderingSchedule.WarningSeconds`) with the minutes left (`SystemNoticeKind.WanderingTraderArrived`, `SystemNoticeKind.WanderingTraderLeaving`). Whoever first comes in those last minutes hears only that it is leaving. The server also adds the `wandering_trader` NPC beside the square's fire of a loaded village. A purchase after departure is refused.
- **Wares (the `wanderer` profile, `traders.json:profiles`)**: a few rare things (a treasure map comes singly), gold only, at a multiple of the list price (`priceMarkupPercent`, `priceVariancePercent`), no buyback. The stock restocks once per window, so one visit has one stock, shared by every player; what it sold is kept in `trader_stock`.
- **Desktop**: the arrival and leaving lines, a minimap icon of its own, and a trade window without a sell side.
