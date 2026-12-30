# 358 — Mines worth the way down

> **Type:** feat
> **Scope:** maps, creatures, server, desktop, resources
> **Depends on:** nothing. Neighbours at work: 353 part 2 renames packets everywhere, 357 changes placement rules, 347 part 2 houses and traces.
> **ADR:** ADR-194 (new, part 1 writes it, part 2 adds D7 to D10 as decided there); it amends ADR-076 D2, D3 and ADR-077 D2 by pointer lines
> **Parts:** 1 = D1 to D6 (more mines, one for each land, chests and traps by strength). 2 = D7 to D10 (the motherlode). One pull request each, part 2 after part 1 is merged.
> **Declared paths:**
> - `engine/Carbon.Maps/{Caverns,Generators,Props,Biomes}/**`, `engine/Carbon.Maps/Building/**` (only the cache of D5)
> - `engine/Carbon.Creatures/Spawning/**`, `engine/Carbon.Economy/**` (part 2 and D5: the yield and loot tables only)
> - `contracts/**` only if a prop or structure kind needs a number there
> - `server/Carbon.Application/World/{Caverns,Harvest,Building,Hosting,Monsters}/**` and the class that harvests props, wherever it lives
> - `desktop/Carbon.Desktop.{Rendering,VectorArt,Audio,Hud}/**` (caverns, the new props and map icons)
> - `resources/config/{spawning,treasure,props,structures,loot}.json` and a new document for the mines, `resources/art/**`, `resources/audio/**`, `resources/localization/{vi,en}.ini`
> - `tests/**`, `tools/{screenshots,worldgen-preview,balance*}/**`, `tools/ci/test-seconds.json`
> - `docs/world/**`, `docs/gameplay/{monsters,economy}.md`, `docs/adr/**` (the new ADR, its index, the pointer lines), `docs/screenshots/358-mines-worth-the-way-down/**`

## Context

The owner played and wrote: mines are too few, raise how often they appear a little; make a mine a variant of the biome above it and scale its chests and traps; and add a motherlode or a second, deeper level. The coordinator chose the motherlode; the deeper level is a prompt of its own, if the owner wants it.

What the code does today (check each statement before you act on it; where the code differs, keep the intent and say so in the pull request):

- `CaveEntranceResolver` cuts the world into cells of 448 tiles. 58 of 100 cells may hold one entrance, and a cell whose 24 candidates all fail holds none. That is at most one mine in about 346,000 tiles; the nearest one is some 300 tiles away on average.
- A pocket is 160 tiles wide (`CavernPocketPlan.HalfExtent` 80) and has to lie inside its cell: `CellMargin` is 96. Other classes take `CellSize` as the stride of the pockets.
- Every mine looks alike. `SurfaceBiome` changes one crystal; `ZoneTier` picks one of three ore tables.
- The crypt chest rolls 4 to 6 stacks from one table for every strength (`CavernChestLootRoller`). Spikes cost 18 health and spores 12 in the first land as in the last (`CavernHazardService`), and both lie equally thick everywhere.

## Decisions, part 1

- **D1, twice as many mines.** Cells of 320 tiles, and a chance that gives 1.9 to 2.3 times as many entrances on the same land, measured over at least eight seeds and 4,096 x 4,096 tiles each, before and after, with the mean and the 90th percentile of the distance to the nearest one. Every rule of where an entrance may stand stays (110 tiles from the origin, 48 from a village, dry, flat, off the river). Neighbouring pockets never touch. The first hero finds one: from the starting place the nearest entrance is within 350 tiles in every measured seed, or say how often not. Generating a chunk of the surface may cost at most a twentieth more in the mean; caches that were sized for the old cell are sized again.
- **D2, a new generator version.** The overworld's becomes 4 (if master has moved on, the next one). An old world is refused at the start with the reason, as today. No migration.
- **D3, five kinds of mine.** One pure function gives the kind from the biome above: *stone* (plains, forest, blossom, savanna: what there is today), *frost* (tundra, alpine), *sand* (dune, mesa), *bog* (swamp, jungle), *ember* (ash). One table row for each kind, in a config document, not a `switch` in five classes: ore weights for each tier band, decorations, traps, monsters. Painters, spawner and generator ask the kind; nobody else compares biomes.
- **D4, each kind is seen in the first second.** Its own rock and floor tones, its own light in the air and two decorations of its own (frost: icicles, frozen bones; sand: buried pillars, drifts; bog: roots, glowing caps; ember: cracks with embers, basalt), in the look of docs/art/look.md and prompt 333. No land gets an ore that `docs/gameplay/economy.md` keeps for a later one; each kind favours one ore of its band by about half as much again, and the others give way, so the sum stays. The monsters are those there are: each kind weighs three or four of them up. The entrance on the surface shows the kind too.
- **D5, chests by strength.** The crypt chest rolls from a table for each band of tiers (the bands of the ore tables, and one more for the last lands), so that what lies in it is of use to who can reach it. A mine has besides one or two miner's caches in ore alcoves, away from the crypt: 1 to 3 stacks, no guard, filled again after the crypt's refill time once empty and nobody within 30 tiles. The warden's rules stay (ADR-126). Rolls use the gameplay entropy, never the world seed (ADR-026), and no table reaches a client.
- **D6, traps by strength.** A trap takes a share of the victim's full health that grows with the tier (from 8 to 16 of 100 for spikes, two thirds of it for spores) and lies thicker with it (from today's density to 1.8 times). Each kind has its own trap where that needs only a look and a status that exist: frost slows, ember burns, sand bleeds, bog poisons. A trap is told by its look before one steps on it, never lies within 8 tiles of the ladder, and never closes a way: every chamber can be reached without stepping on one.

Income: with D1, D5 and D6 what an hour in mines brings, by the tool or test that measures gear and gold today, grows by at most a quarter in any band. If it is more, thin the caches first.

## Decisions, part 2

- **D7, the motherlode.** Of the mines from tier 1 on, about one in three has one: a mass of ore, as wide as three tiles, in the ore alcove farthest from the ladder on the way. Its ore is the best of its mine's band. The way there tells of it: the walls of the last tunnel show the same seam, and it glows low in the dark.
- **D8, it is work, and it is shared.** It breaks in four stages, each seen in its shape and heard. Each stage takes about four times the blows of a common vein, needs the tool its ore needs, and gives each player who took part in it their own share, so that a group loses nothing by helping. All four together give one player about twelve common veins' worth.
- **D9, the noise wakes them.** When stages two and three break, a pack of the mine's own monsters comes out of the dark from at least 12 tiles away, sized by the players who took part, told half a second before by a sound and falling dust. It uses the spawner's budget and rules; a pack that nobody fights goes home.
- **D10, it grows back slowly**, unseen (prompt 354), 20 hours after the last stage, by the real clock, also over a restart. How far it is broken survives a restart. A mark on the map appears when the hero has seen it, and goes when it is spent.

The income rule of part 1 holds for part 2 with a further quarter at most.

## Tasks

1. Measure first: numbers of D1 on master, and pictures of one mine for each kind.
2. Each decision with its tests, red first where they name a fault. Guards: every biome that may hold an entrance has a kind; every kind has every row; every ore, item and monster named exists; no way is closed by a trap (all kinds, many seeds); two runs of one seed give one world on server and client.
3. Pictures before and after: each kind's entrance, a tunnel, an alcove and the crypt, by the hero's own light; in part 2 the four stages and the pack.
4. ADR-194, the documents of the world, a line for operators: a new world is needed.

## Constraints

- ADR-111: one responsibility per class, at most seven constructor parameters, a partial file is not a split; ADR-170: rule tables are Document, Compiler, Catalog. `CavernPropPopulator` is one long method today: divide it by what it places before you add to it.
- Warm chunk reads and the tick do not allocate. The vertices and lights of a cave stay within the budget of prompt 333.
- No new wire packet unless you prove one is needed; then say so on an issue labelled `blocked` before you go on.

## Definition of done

- The table of D1, the income table and the pictures are in the pull request.
- One who enters a mine knows from the first screen under which land it lies.

## Verification

- `tests/engine/Carbon.Maps.Tests`, `Carbon.Creatures.Tests`, the economy, host and desktop suites, `tests/Carbon.Architecture.Tests.slnx`, `tools/ci/verify.sh --merge-master` once at the end.

## Out of scope

- A second level under the mines, new ores, new monster species, other dungeons.
