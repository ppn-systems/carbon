# ADR-211: What the sea took

- **Date**: 2026-12-29
- **Status**: Accepted (the owner approved the decisions on 2026-12-28)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`, `tools/balance-sim/`, `tools/worldgen-preview/`
- **Amends**: [ADR-032](ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md) D11,
  [ADR-094](ADR-094-boats.md) D3

## Context

A boat carries its sailor across the open sea, and nothing lies under it to stop for.

## Decision

- **D1 Where.** Wrecks and drowned temples are kinds of `PlaceSites` (ADR-212) with cells of `SeaSites.WreckCell` and
  `SeaSites.TempleCell` tiles, at most one each, from the public seed alone. Every tile within `SeaSites.DeepRadius`
  of the anchor, farther than a guard is leashed to, is Deep water of the open sea: never a river or a lake, and never
  Medium or Abyss water. A place keeps `SeaSites.LairClearance` tiles from the Abyss, where the lairs are, and
  `SeaSites.SiteClearance` from the other kind.
- **D2 What lies there.** A wooden wreck on its side or a sunken temple, each with `SeaPlacePlan.Layouts` layouts and a
  mirrored form. The structures are owned by the world and do not stand in the way of a swimmer or a boat.
- **D3 Guards.** Three to five of `reef_siren` and `abyss_eel`, one of them a champion, raised when a player comes near
  and taken away unseen when all are far. They are not the spawner's: they count for no budget and pay like others of
  their rank. Each is weaker than a wild one of its ground (`treasure.json:seaPlaces`: a quarter of the health, two
  fifths of the damage), notices a player only close by and keeps a short leash, so a diver can draw them off one at a
  time. At their full strength a group killed a hero of the stage within one breath.
- **D4 The chest.** `StructureKind.SeaChest` is shut while a guard of the place lives, and says so. When the last falls
  it is open to anyone, first come. Two hours after it was filled the guards return, and their fall fills an empty chest
  again. A chest with something left in it is let alone. What it holds and when it was filled are saved; who is left of
  a watch is not, so a restart before the chest is open brings the whole watch back.
- **D5 Loot.** The table `sea_chest` of `loot.json`, rolled for the stage of the ground: gold, materials, pearls and
  rough gems, and with a chance of 0.15 a treasure map of that stage. The gold bursts out, shared among those at the
  place. The balance simulation holds one chest to twenty minutes of hunting (check `sea-chest`).
- **D6 Breath on board.** A sailor above Deep or Abyss water takes back 2 seconds of breath each second
  (`water.json:oxygen.aboardDeepRefillPerSecond`); elsewhere the old rate holds. A sailor still spends none. This amends
  ADR-032 D11 and ADR-094 D3, so that diving from a boat is a dive and then a rest, not a tap on the hull.
- **D7 Seeing it.** From a boat a place is a soft dark shape under the moving water, to a diver it is clear, and bubbles
  rise over it either way. It is marked on the map once seen, is in the legend and is found by `/locate`.
- **D8 On the wire.** `StructureKind.SeaChest` (77), `Shipwreck` (78) and `SunkenTemple` (79); 80 and 81 stay reserved.
  No new packet. No version rises, and worlds saved and clients built before this change are not supported.

## Alternatives considered

- **Guards at the strength of the ground**: the fight could not be won on one or two breaths.
- **A chest that fills by the clock alone**: it would pay without a fight.
- **Fighting from the boat**: ADR-094 D3 keeps a boat for travel.
- **Longer breath from items**: a system of its own.

## Consequences

- A place is a reason to sail and to dive, and costs a fight in the water.
- A bow is the easier weapon there. A blade has to close on each guard, and the swimming spends the strength that the
  blows need.
- The guards attack a boat over them like any monster does, and wear it.
- The sites are searched cheaply first, by the land about them, so a cell costs less than an inn's.
