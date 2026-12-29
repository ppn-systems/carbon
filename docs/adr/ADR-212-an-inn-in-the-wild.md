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
  villages elsewhere, with three corners: the beds behind a low wall, with a table and a light; a kitchen behind a
  counter where the innkeeper stands; and a table with a bench on each side by the hearth. Outside, one porch before
  the door with a torch on each side, the sign, the board, and seats about a campfire. The ways from the step to the
  door, each bed, the counter and the hearth are free. Against the front hangs what the land calls for, each thing once:
  split wood, a water barrel, a snow shovel, storage jars or drying strings. Its pieces are owned by the world: anyone
  opens the door and uses what is in it, and nobody takes them down.
- **D3 The beds.** Sleeping there is free and is sleep under a roof (ADR-206). A world's bed never becomes home
  (ADR-139), so the recall scroll still goes where it did.
- **D4 The innkeeper.** One villager (`WorldActorCatalog.Innkeeper`) who cannot be harmed, sells warm food and torches
  from the trader profile `innkeeper` and buys nothing.
- **D5 The board.** It tells the way to the nearest village and the nearest cave mouth: a compass direction and a
  distance rounded to `Waymark.DistanceStep` tiles. A village is named only when the player has seen it. It puts
  nothing on the map. The client works the answer out from the seed, off the frame, and keeps it; nothing is sent.
- **D6 The night.** The campfire is a light like any other, so monsters do not appear about it. One that chases a
  traveller follows them in.
- **D7 On the map.** An inn is marked once seen, is listed in the legend and is found by `/locate inn`.
- **D8 On the wire.** `StructureKind.InnBoard` (82) and `StructureKind.InnSign` (83), and `TraderKind.Innkeeper`. By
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
