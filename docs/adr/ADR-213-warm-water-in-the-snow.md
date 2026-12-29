# ADR-213: Warm water in the snow

- **Date**: 2026-12-29
- **Status**: Accepted (the owner approved the decisions on 2026-12-28)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`

## Context

Frozen tundra and alpine peaks give a traveller nothing to stop for. A steaming pool is a place to rest before going on.

## Decision

- **D1 The place.** A hot spring is a pool with a rim of stones lying in the snow, one stone lantern beside it and one
  bench with a towel and a bucket. The pool is one piece of 7 by 5 tiles whose water is a union of ellipses
  (`SpringPool`), shared by the server, the client and the art; its south side is open. It is walked into like floor. The
  water is warm, shallow and **not water of the terrain**: no system that asks for water (fishing, swimming, boats,
  oxygen, wading sounds) finds it, and the ground under it is not changed. The pieces are owned by the world.
- **D2 Where.** The land is cut into cells (`SpringSites.Cell`, 700 tiles), at most one spring each, from the public seed
  alone, in frozen tundra and on alpine peaks, with snow still 12 tiles out each way, on level dry ground with ways out
  on foot (the rule of the outposts), 14 tiles from a river, `VillageClearance` (150) tiles from every village,
  `SpawnClearance` (200) from the first spawn and `SiteClearance` (48) from shrines, balloons, cave mouths, outposts, inns
  and lighthouses. It is one more `PlaceKind` (ADR-212).
- **D3 The soak.** The server counts ten seconds for a player on foot who stands in the water without moving. A step, a
  push or a blow starts the count anew. Then rest is filled, `frostbite` is taken away and `thermal_ease` (status effect
  32, from `StatusSource.Spring`) is given: stamina recovers 1.2 times as fast for 900 seconds, kept through signing out.
  Any number bathe at once, any number of times; a new count needs a step or a blow first. Nobody soaks while dead, in a
  duel, flying, aboard or riding. The client is told when a count starts and ends (`SoakChangedEvent`) and shows a slim
  bar; nothing about the count is decided on the client.
- **D4 One blessing for stamina.** `thermal_ease` and the shrine's `shrine_vigor` are in one effect group
  (`stamina_blessing`), so whichever comes later replaces the other. The effect's text says so.
- **D5 The look.** A bather stands in the water to the waist with ripples, holding nothing. A low veil of steam lies along
  the back of the pool and over its rim, drawn **under** the figures so that no bather is lost in it, with a few faint
  wisps over them. The steam is soft like the fog, a smooth layer of [the look](../art/look.md), not square art pixels.
  The lantern is the brightest thing at night; the light on the water is low and warm. Low quality and Reduce Motion keep
  a still pool without steam.
- **D6 The night and the map.** The lantern's light keeps monsters from appearing, no more; one that chases follows in. A
  spring is marked once seen, is listed in the legend and is found by `/locate hotspring`.
- **D7 On the wire.** `StructureKind.HotSpring` (84), `SpringLantern` (85) and `SpringBench` (86), none for players to
  build; `SoakChangedEvent`; `StatusSource.Spring` (7). No version rises.

Structure art may now be up to 7 tiles on a side (`StructureArtCompiler`), for the pool, and
the terrain renderer draws what stands on a chunk up to six tiles past it
when that chunk holds so wide a piece (`ChunkRange.OverhangTiles`); other chunks are drawn from two tiles off, as before.

## Alternatives

- **Dig real water into the terrain**: every system that knows water (fishing, swimming, boats, oxygen, the way
  finder) would then have to know this water is different.
- **Let the client time the soak**: the server gives the rest and the blessing, so it counts.
- **Stack the spring's warmth with the shrine's blessing**: two stamina blessings at once were not wanted.

## Consequences

- A soak fills rest in ten seconds, where a bed takes about ten minutes from empty (under seven under a roof). A bed is
  still where one gets `rested`, makes a home and sleeps to dawn, and springs stand only in the two snow lands.
  `thermal_ease` and `rested` work together.
- `frostbite` lasts six seconds, so it usually ends by itself before a soak does.
- Moving `shrine_vigor` into a group means praying again replaces it where it refreshed it; a player sees no difference.
- How many springs a world holds is printed by `SpringSiteTests`: between 33 and 47 in a square of 5600 tiles for the
  seeds tested, in both lands.
