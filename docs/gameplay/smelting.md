# Smelting

How ore becomes ingots, and ingots become gear ([ADR-053](../adr/ADR-053-smelting-furnace.md)).

1. **Mine** a vein with a pickaxe of its harvest tier or higher. The vein drops ore.
2. **Smelt** the ore in a **Furnace**: a placed structure with an ore slot, a fuel slot and an ingot slot. It works over
   time and keeps working while you are away, even after you log off.
3. **Forge** gear from the ingots at the **Anvil** (the `forge` station: a forge anvil or a village blacksmith).

Every metal weapon, armour piece and tool takes ingots of its own tier, never raw ore (`OreLadderTests`).

## Stations

| Station | Recipes | How it runs |
| :--- | :--- | :--- |
| Furnace (`furnace`) | ore → ingot, iron → steel, log → charcoal | Over time, burning fuel. Open it with `GameAction.Interact`. |
| Anvil (`forge`) | ingots → weapons, armour and tools | Instant craft from the crafting book, near an anvil or blacksmith. |

Build a furnace and a forge anvil from the build palette (`structures.json:structures`). The anvil takes ingots, not
raw ore.

## The furnace

- **Ore slot**: one stack of a smeltable item. The furnace smelts it one ingot at a time.
- **Fuel slot**: one stack of fuel. When a smelt starts, the furnace burns whole fuel units until it has enough
  charge. The flame meter shows the charge that is burned but not yet spent, and drains over each smelt. What lies in the
  fuel slot only burns: no smelt, steel included, needs coal as an ingredient.
- **Ingot slot**: the furnace adds each finished ingot here. When the slot holds another item, or one more ingot would
  pass the stack size, the furnace pauses. It loses nothing and resumes when you take the ingots.
- **Lit**: a furnace is lit while it smelts. It glows and lights its surroundings for everyone nearby. It goes out when
  the ore or fuel runs out or the ingot slot is full.
- Only furnaces that can make progress are advanced on the world tick, and that tick allocates nothing
  (`Furnace_ActiveTick_AllocatesNothing`). The contents are saved with the chunk the furnace stands in. A demolished
  furnace spills its contents on the ground.

A furnace belongs to whoever built it, like a storage chest: the owner and whoever may build for them (`/trust`) open
and use it, and anybody else is refused. A village furnace, or one nobody owns, is open to all.

In the window, click a bag item to load it into the slot it belongs in (ore on top, fuel below), drag it onto a slot,
or click a furnace slot to take the stack back into the bag.

An empty ore or fuel slot says what it takes when the pointer is on it. When a cold furnace cannot work it says why (nothing to smelt, out of fuel, ingot
slot full or holding other ingots), and a transfer that cannot happen says why instead of doing nothing.

## Fuel

Fuel is counted in **fuel units**. Each ingot burns a number of units that grows with the ore's tier, so one coal lasts
for many copper ingots but only a few starfall ingots. The flame meter drains by that amount over each smelt. Wood and
coal are fuel, and charcoal, smelted from a log, is better than the log it came from
(`recipes.json:fuels`).

## Ore ladder

One metal per gear tier: copper, iron, steel (a furnace alloy of iron), silverthorn, emberite and starfall. Every smelt
turns one ore into one ingot. Higher tiers take longer and burn more fuel (`smeltSeconds` and `fuelSmelts` in
`recipes.json`), and their veins need a better pickaxe. Later metals grow in harsher lands, and starfall only far from
the origin. Gold ore smelts into gold ingots for jewellery and accessories, which sell well. Crude iron from monsters
smelts into iron.

| Tier | Ore → Ingot | Vein | Where it spawns | Pickaxe tier |
| :---: | :--- | :--- | :--- | :---: |
| 1 | copper ore → copper ingot | Copper Vein | Lush Plains, Red Mesa, Jungle, Savanna, Blossom Woods | 1 (wood pickaxe) |
| 2 | iron ore → iron ingot | Iron Vein | Ancient Forest, Misty Swamp, Red Mesa, Savanna | 2 (stone pickaxe) |
| 3 | iron ingot → steel ingot | — (furnace alloy) | — | — |
| 4 | silverthorn ore → silverthorn ingot | Silverthorn Vein | Frozen Tundra, Alpine Peaks | 3 (crystal pickaxe) |
| 5 | emberite ore → emberite ingot | Emberite Vein | Volcanic Ashland, Red Mesa | 4 (silverthorn pickaxe) |
| 6 | starfall ore → starfall ingot | Starfall Vein | Any land biome, beyond `BiomePropResolver.StarfallBandTiles` from the origin, rare | 5 (emberite pickaxe) |
| — | gold ore → gold ingot | Gold Vein (sometimes a rough gem too, `props.json`) | Dune Desert, Red Mesa, Volcanic Ashland | 3 (crystal pickaxe) |

Caves hold veins too, picked by the danger tier of the cave rather than by biome (`CavernPropPopulator`).

## Data

- Furnace recipes: `resources/config/recipes.json`, `"station": "furnace"`, with `smeltSeconds`, optional `fuelSmelts`
  (default 1). A furnace recipe has exactly one ingredient and one output, one unit each.
- Fuels: `resources/config/recipes.json:fuels`.
- Veins and their harvest tiers: `engine/Carbon.Maps/Data/MapProp.cs`, and `BiomePropTables.cs` and `BiomePropResolver.cs` in `engine/Carbon.Maps/Props/` (starfall band).
- Drops: `engine/Carbon.Items/Catalog/Tools/PropHarvestDropResolver.cs` and `engine/Carbon.Maps/Props/PropHarvestTable.cs`.
- Rules: `engine/Carbon.Items/Smelting/` (`FurnaceSmelter`) and `engine/Carbon.Items/Crafting/` (`SmeltingTable`). Server: `server/Carbon.Application/World/Smelting/` (`FurnaceService` is the port).
- Prices: no smelting arbitrage, and an ingot always sells for at least its ore. See [economy.md § 4](economy.md#4-crafting--smelting-carbonitemscrafting).
