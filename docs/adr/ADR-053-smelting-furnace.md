# ADR-053: Smelting Furnace (Timed Smelting with Fuel, Metal Ore Ladder)

- **Date**: 2026-12-01
- **Status**: Accepted
- **Amends**: [ADR-008](ADR-008-standardized-nine-slice-ui-ranged-combat-and-station-forging.md) (the `forge` station is the anvil only), [ADR-017](ADR-017-tick-queued-world-commands.md) (a second command queue, drained on the same tick)
- **Scope**: `engine/Carbon.Items/Smelting/`, `engine/Carbon.Items/Crafting/`, `engine/Carbon.Maps/Building/Furnaces/`, `engine/Carbon.Maps/Streaming/ChunkDelta*.cs`, `engine/Carbon.Maps/Props/`, `server/Carbon.Application/World/Smelting/`, `server/Carbon.Handlers/Items/ItemHandlers.Furnace.cs`, `contracts/Carbon.Contracts.Items/`, `desktop/` (furnace window, lit glow), `resources/config/`, `resources/art/`, `resources/localization/`

## Context

Ore was smelted by an instant recipe at the combined `forge` station (`copper_ingot`, `iron_ingot` and
`smelt_crude_iron`: ore + coal). There was no furnace, no smelt time and no fuel. Only copper and iron existed, so
gear of tier 3 and 4 was made from iron ingots and monster parts. Two veins also dropped the wrong things: the silver
vein dropped iron ore and the gold vein dropped rough gems. The owner asked that ore be smelted before weapons can be
made.

## Decision

- **D1 — Separate furnace.** `CraftingStation.Furnace = 5` is appended (append-only enum). `Forge` now means the anvil
  only. All ore-to-ingot recipes move to `furnace`. A furnace recipe is never an instant craft:
  `InventoryService.IsCraftingStationAvailable(Furnace)` is `false`, and the crafting book hides furnace recipes. A
  placed `StructureType.Furnace = 26` (1 × 1 station, stone bricks and stone, tool tier 1) runs them.
- **D2 — Timed smelt with fuel (data).** A furnace recipe in `recipes.json` smelts exactly one unit of one ingredient into one unit of one output (1 ore → 1 ingot; coal is fuel, not an ingredient),
  plus `smeltSeconds` and an optional `fuelSmelts` (default 1). The top-level
  `fuels` table gives the smelts one unit burns: plank 1, log 2, charcoal 6, coal 8. Higher-tier ore costs more fuel units and more time per ingot (copper 1 unit / 5 s up to starfall 4 units / 32 s), all in data. A furnace has an input, a fuel and
  an output slot. When a smelt starts, the furnace burns whole fuel units until its charge covers `fuelSmelts`. The
  smelt completes after `smeltSeconds`, and then spends the input and the charge. Every fuel, coal included, is only
  fuel: no recipe takes it as an ingredient. Taking the input out stops the smelt and keeps the burned charge. A full or foreign output pauses the
  furnace and loses nothing. The rules are pure and allocation-free: `FurnaceSmelter.Advance` advances one tick,
  compiled from `SmeltingTable`.
- **D3 — Server-authoritative ticking.** `BurningFurnaces` keeps the set of *active* furnaces: those that can make
  progress. The world tick advances only those (`FurnaceRound`, zero allocation). A furnace leaves the set when it runs
  out of input, fuel or room, and rejoins when a transfer lets it progress again. Players open a furnace and move items
  through their own `WorldCommandQueue`, drained on the world tick under the world lock, as trading does (ADR-017).
- **D4 — Offline behaviour.** The tick does not depend on a player being near, online, or on the chunk being loaded. A
  furnace keeps smelting after its owner walks away or logs off, until it runs out. Progress continues across a
  restart: the active set is rebuilt from the loaded deltas. Time the server is down is not simulated: a furnace
  resumes where it was saved, with no catch-up for the downtime.
- **D5 — Persistence.** The contents (`FurnaceState`: three item/count pairs, the fuel charge, the full-charge value,
  the progress ticks, and the smelting flag) live in the furnace tile's `ChunkDelta.Furnaces`. They are saved with the
  chunk (chunk delta format 8) and never replicated in chunk packets. Changing them does not bump the delta revision.
  The chunk is marked dirty when a smelt starts, completes or stops, and on every transfer. A torn down furnace spills
  its contents as ground loot in the same tick; a sweep every second catches one that went without a removal notice. Progress ticks are written into the delta every tick but saved only
  with those events, so a crash loses at most the progress of the current smelt, never items or fuel.
- **D6 — Lit state on the existing wire.** "Lit" is the furnace structure's `DoorState.Open`. The existing
  `MapStructureChanged` and chunk structure columns carry it, and the structure art draws its `openShapes` (a glowing
  firebox mouth). The client adds a glow and a `PointLight` (`FurnaceGlowRenderer`). (amended by prompt 184: the flame and the light come from `StationFires` and `StationLights`.)
- **D7 — Window packets (wire impact).** Three packets are added in the Items band at `0x40B0–0x40B7`:
  `FurnaceOpenRequest` (`0x40B0`, open or close), `FurnaceTransferRequest` (`0x40B1`, put a bag stack into a slot, or
  take a slot into the bag) and `FurnaceStatus` (`0x40B4`, S2C). `FurnaceStatus` is pushed to the players watching that
  furnace when it opens, after a transfer, and when a smelt starts, completes or stops. Between pushes the client
  advances the progress on its own clock. Outbound packets are pooled (`PacketFactory<FurnaceStatus>.Acquire()`,
  ADR-043). Requests answer with a `MutationResult` only on failure. `WireProtocol.Version` becomes **13**. This change
  merges before prompt #16 (enchanting) and keeps 13; enchanting takes the next free number in its own ADR.
- **D8 — Metal ore ladder.** One metal per gear tier: copper (1), iron (2), steel (3, smelted from an iron ingot,
  fuel only, 2 units and 14 s), silverthorn (4), emberite (5), starfall (6), and gold beside the ladder for jewellery. The silver
  vein drops silverthorn ore (tier 3 vein). The gold vein drops gold ore, with a 15 % rough gem bonus (`GameplayDomain.VeinBonus`).
  `EmberiteVein = 27` (tier 4 vein; Volcanic Ashland, Red Mesa) and `StarfallVein = 28` (tier 5 vein; any land vein
  node 2500+ tiles from the origin, one in 24) are appended to `MapPropType`. New veins change generated output, so
  `GeneratorVersion` becomes 30. Two pickaxes (silverthorn, harvest tier 4; emberite, harvest tier 5) close the ladder.
  Ore base prices sit just under their ingot's, so buying ore from a trader, smelting it and selling the ingot always
  loses gold, while an ingot never sells for less than its ore (`SmeltingArbitrageTests`).
- **D9 — Every metal gear recipe uses ingots of its tier.** Tier 3 metal gear (orc war helm, crystal pickaxe, crystal
  hammer, crystal bow, crystal staff, crystal crown) moves from iron to steel ingots. Tier 4 (ember blade, demon
  cleaver) moves to silverthorn ingots. The blood amulet uses a gold ingot. The forge anvil structure costs iron ingots
  instead of iron ore. `Recipes_EveryMetalGear_UsesIngotsNotOre` guards it.

## Consequences

- A new progression step: players must build a furnace and feed it fuel before they can forge metal gear. Charcoal
  gives wood a use as fuel.
- Saves: chunk deltas move to format 8. Format 7 rows are dropped on load (ADR-039: no save compatibility before
  release). Generator version 30 migrates old deltas and drops natural prop states.
- Clients on protocol 12 cannot connect to a protocol 13 server.
- The economy simulator's player model now forges gear instead of smelting ingots, because smelting charges no gold fee.

## Alternatives considered

- **Instant smelt with fuel as an ingredient** (the old recipes). Rejected: the owner asked for a real smelting step,
  and an instant recipe cannot keep working while the player is away.
- **Replicate furnace contents in chunk deltas.** Rejected: every smelt would bump the chunk revision and resend the
  chunk to everyone near. Only the lit flag is public. The contents go to the players who open the furnace.
- **A separate furnace persistence table.** Rejected: the chunk delta already saves everything a player builds, with
  its own dirty tracking and atomic batches.
