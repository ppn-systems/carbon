# ADR-212: An inn in the wild

- **Date**: 2026-12-29
- **Status**: Accepted (the owner approved the decisions on 2026-12-28)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amends**: [ADR-152](ADR-152-villages-you-can-name.md) (a board may speak of a village nobody has seen, without its name)

## Context

Volcanic ashland and alpine peaks have no villages, and parts of the red mesa lie far from one. A traveller there has
no roof, no bed and nobody who knows the way.

## Decision

- **D1 Where.** The land is cut into cells (`InnSites.Cell`), at most one inn each, from the public seed alone. An inn
  stands in volcanic ashland, on alpine peaks or in the red mesa; a cell with ashland gives it the inn, for it is the
  smallest of the three. It stands on level dry ground with ways out on foot (the rule of the outposts),
  `InnSites.VillageClearance` tiles from every village, `InnSites.SpawnClearance` from the first spawn, and
  `InnSites.SiteClearance` from shrines, balloons, cave mouths and outposts.
- **D2 The house.** A stone house with a wooden floor, in the style of the desert villages in the mesa and of the snow
  villages elsewhere, with one thing in one place: the beds along the back wall with a free tile between them,
  one rug and one wall light (a wall torch turned to a side wall is drawn against that wall; players cannot turn
  theirs); behind a low wall the kitchen, with a shelf, a stove and the innkeeper behind one
  long counter; and two chairs facing each other at the hearth. A guest walks from the door to the
  counter and to every bed. Two variants have two beds and two have three, each also mirrored. Outside, one porch before
  the door with a torch on each side, the sign, the board, and seats about a campfire. The ways from the step to the
  door, each bed, the counter and the hearth are free. Against the front hangs what the land calls for, each thing once:
  split wood, a water barrel, a snow shovel, storage jars or drying strings. Its pieces are owned by the world: anyone
  opens the door and uses what is in it, and nobody takes them down.
- **D3 The beds.** Sleeping there is free and is sleep under a roof (ADR-206). A world's bed never becomes home
  (ADR-139), so the recall scroll still goes where it did.
- **D4 The innkeeper.** One villager (`WorldActorCatalog.Innkeeper`) who cannot be harmed (like every villager, he
  is on a layer that no blow, shot, skill, pet or monster looks for), and who trades both ways by the trader profile
  `innkeeper`, over the counter (the owner's wish). He sells warm food, bread, torches, bandages and small healing
  potions at village prices. Bread, stew, bandages and small potions are sold in villages too; apart from the
  wandering trader, no other stock overlaps, and his only in these four. He buys what a traveller gathers in the wild
  (food, plants, crops, seeds, wood, stone, fuel, cloth, hides and rope), never weapons, armour, gems, tomes or boss
  trophies, at 25 % of the base price: less than any village trader who buys the same, so the way to a village still
  pays.
- **D5 The board.** It tells the way to the nearest village and the nearest cave mouth: a compass direction and a
  distance rounded to `Waymark.DistanceStep` tiles. A village is named only when the player has seen it. It puts
  nothing on the map. The client works the answer out from the seed, off the frame, and keeps it; nothing is sent.
- **D6 The night.** The campfire is a light like any other, so monsters do not appear about it. One that chases a
  traveller follows them in.
- **D7 On the map.** An inn is marked once seen, is listed in the legend and is found by `/locate inn`.
- **D8 On the wire.** `StructureKind.InnBoard` (82), `InnSign` (83) and `InnCounter` (87), one piece three
  tiles long and not for players to build, and `TraderKind.Innkeeper`. By
  the owner's choice no version rises, and worlds saved and clients built before this change are not supported.

A lone place is one kind of `PlaceSites` (where it fits and what it is built of) with one `PlaceKind` entry. The
placing, the streaming into a world, the map mark and `/locate` work from that list, so another kind of place adds its
own entry and its sign. Its legend row, name and pieces are its own.

## Alternatives

- **Count an inn as a village** (a `PointOfInterestKind`): no wandering monster near it, the war horn refused and
  treasure hidden elsewhere would all follow. ADR-205 refused the same for outposts.
- **Store the inns in the world**: they follow from the seed, so there is nothing to keep.
- **Have the server answer the board**: the client has the seed and the same code; an exchange would tell it nothing
  new.
- **Let an inn's bed become home**: recall would then carry a traveller to a place they only passed.

## Consequences

- Ashland is small and broken, so inns there are far fewer than on the peaks. The counts over several seeds are in the
  tests (`InnSiteTests`).
- Finding where inns stand costs time for each cell; the worlds prewarm the cells off the tick and the frame.
- The values of `StructureKind` between `OldChest` and `InnBoard` are free.
