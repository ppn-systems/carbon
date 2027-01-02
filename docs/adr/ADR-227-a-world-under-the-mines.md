# ADR-227: A world under the mines

- **Date**: 2027-01-02
- **Status**: Accepted (by the owner on 2027-01-02)
- **Amended by**: [ADR-231](ADR-231-the-one-that-follows.md) (D10)
- **Amends**: [ADR-076](ADR-076-procedural-cave-entrances-and-underground-caverns.md) (D1, D2), [ADR-194](ADR-194-mines-worth-the-way-down.md) (D1: a mine gains a shaft), [ADR-214](ADR-214-land-made-ahead.md) (D1)
- **Scope**: `contracts/`, `engine/`, `server/`, `app/`, `resources/`, `tools/`

## Context

A mine is a closed pocket of 160 by 160 tiles and the deepest place there is. The owner wants a way further down, at a random place in the mine, to an underworld. The story of ADR-223 already says that the Root Fire was taken from under the ground.

## Decision

### The way down

- **D1 — The deep shaft.** Every mine has one `DeepShaft`. Its place is chosen by the mine's seed from all open floor at least 60 % of the way to the mine's farthest tile, clear of the warden, the chest, the caches and the motherlode. It is the same for everyone and for ever. One can always walk from the ladder to it without digging. A glow and the sound of wind tell of it nearby.
- **D2 — Where it leads.** `E` climbs down to the same tile in the underworld, where a `DeepAscent` stands that leads back up. Every shaft of the world opens into the same underworld, so one can go down in one mine and come up in another.
- **D3 — Passages.** A world lists its passages: tile, kind of structure, target world, landing. The server takes a journey only when the passage at that tile leads to the world asked for. `UsePortal` stays as it is; no opcode is added.
- **D4 — The way home.** The place to return to on the surface is written when one enters from the surface, kept on the way down, and set to the mouth of the mine in which one comes up.

### The underworld

- **D5 — One land.** World `underworld`, kind `Dungeon`, generator `underworld`, with the seed, tile size and frequency of the surface, so that a tile lies under the same tile. It has no edge. Ways several tiles wide join every ascent to its neighbours over the whole world by construction: level, dry, free of rock and of lava. Nobody may build on the landings of a shaft or an ascent. What lies off these ways is shaped by noise, and may hold closed pockets.
- **D6 — Four regions**, spread independently of the land above: **Glowcap Forest** (`GlowcapForest`), **Sunless Shore** (`SunlessShore`, where the largest lakes lie), **Crystal Forest** (`CrystalForest`) and **Sea of Fire** (`SeaOfFire`). They are `BiomeKind` 16 to 19. They count as lands discovered. It is a land of stone: rock and ore stand everywhere, and plants are few but in the Glowcap Forest. Lakes of water lie in every region but the Sea of Fire, whose lakes are lava; small pools of lava may lie in the other three.
- **D7 — The rules of a mine hold**: always dark, no weather, no riding and no flying, death as in a mine, resting and building as in a mine.
- **D8 — Fire burns.** Lava can be walked into and takes a share of full health every second while one stands in it, and sets one on fire. It is bright and is never on a way of D5. Until it can burn it is solid.

### What lives and lies there

- **D9 — Strength.** A monster is ten levels above the surface at the same tile (`spawning.json:underworld.levelOffset`), in the choice of species as in its numbers. There is no blood moon. Before one goes down, the shaft says that what lives below is far stronger.
- **D10 — Eight species, two for each region, and one boss**, the keeper of the last temple of the Root Fire. Archetypes 146 to 154. Its lairs are rare and far from every ascent.
- **D11 — What one brings home.** Veins of the ores known today stand in every region, as many as in a mine. Each region has one material of its own beside them, the Crystal Forest many rough gems, and the boss a signature thing. They go into food, potions, light and accessories. How much one finds follows the strength of the place. No new tier of weapons or armour and no new tier of tools is added.
- **D12 — Ruins.** Homes of those left behind on the Night of the Cut Ropes, camps of miners, and temples of the Root Fire, with chests that fill again. Their strength follows the tile. No table reaches a client.

### Cost

- **D13 — Ahead of the walker.** The underworld prepares its ground on background workers as the surface does; ADR-214 D1 no longer names the surface alone. It has its own, lower number of monsters, and steps nothing where nobody is.
- **D14 — No version is raised.** An old world must be made anew: its changes lie on mines that have changed.

## Alternatives considered

- **A second pocket under each mine.** Cheaper, but a deeper mine and not a world.
- **A shaft in some mines only, or one that moves each day.** Rejected: a mine without one would look broken, and a place that moves cannot be marked or told to a friend.
- **A new `WorldKind`.** Rejected: it travels on the wire, and every rule of `Dungeon` is wanted here.
- **Regions that follow the land above.** Rejected: one could then read the underworld from the surface map.

## Consequences

- One more world steps on the same tick, and every new region needs art, words, sound and spawn tables at once.
- Work goes in five parts, each of which leaves the game playable: prompts 458 to 462.
