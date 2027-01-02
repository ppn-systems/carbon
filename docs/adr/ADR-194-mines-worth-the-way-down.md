# ADR-194: Mines worth the way down

- **Date**: 2026-12-27
- **Status**: Accepted (by delegation of the owner, prompt 358)
- **Amends**: [ADR-076](ADR-076-procedural-cave-entrances-and-underground-caverns.md) (D2, D3), [ADR-077](ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md) (D2)
- **Scope**: `engine/Carbon.Maps`, `engine/Carbon.Creatures`, `engine/Carbon.Economy`, `server/Carbon.Application`, `server/Carbon.Host`, `desktop/`, `resources/`
- **Amended by**: [ADR-227](ADR-227-a-world-under-the-mines.md) (2027-01-02: every mine has a deep shaft), [ADR-228](ADR-228-rocks-that-keep-a-secret-and-charges-that-open-them.md) (2027-01-02: great rocks, charges and cracked walls)

## Context

Mines were few, every one looked alike whatever land lay above it, and the crypt chest and the floor traps were the same in the first land as in the last.

## Decision

### Part 1

- **D1 — Twice as many mines.** `CaveEntranceResolver.CellSize` is 320 tiles and `CaveEntranceResolver.SpawnChancePercent` is 66; `CaveEntranceResolver.CellMargin` stays 96, so neighbouring pockets still never touch. The rules of where an entrance may stand are unchanged. Caches sized for the old cell are sized for the new one.
- **D2 — Generator version 4.** `ProceduralWorldGenerator.GeneratorVersion` rises. A stored world of an older version is refused at start; there is no migration.
- **D3 — Five kinds of mine**, from the biome above: stone (plains, forest, blossom woods, savanna), frost (tundra, alpine), sand (dune desert, mesa), bog (swamp, jungle), ember (volcanic ashland). One row each in `resources/config/mines.json` (Document, Compiler, Catalog of [ADR-170](ADR-170-gameplay-rule-tables.md)): ore shares for each tier band, what lies about the floor, traps, and the monsters it weighs up. Generator, spawner and painters ask `MineCatalog`; nobody else compares biomes. Server and client read the copy built into them, so an edit needs a new build. The ore shares are therefore in the client too: it generates the same ground as the server.
- **D4 — Told at first sight.** Each kind has its own rock and floor tones, its own light and air, two props of its own (stone keeps what caverns had), and dresses its surface entrance. A kind favours one ore of its band by `favourFactor` and the others give way, so the shares still sum to one. No band gains an ore of a later land.
- **D5 — Chests by strength.** `treasure.json:mineBands` holds one band for each ore band and one more for the last lands; each has a pool for the crypt chest and one for the miner's caches. A mine has one or two caches (`StructureKind.MinerCache`) in ore alcoves at least `MinerCacheSites.CryptClearTiles` from the warden and the chest: one to three stacks, no guard, filled again `cryptRefillHours` after the last fill once empty and nobody within `MinerCacheRefill.NobodyWithinTiles`. Rolls use the gameplay entropy ([ADR-026](ADR-026-server-secret-gameplay-entropy.md)); no table reaches a client. The warden's rules of [ADR-126](ADR-126-waystone-choice-crypt-refill-and-shrines.md) stay.
- **D6 — Traps by strength.** A trap takes a share of full health that grows with the tier (`trapDamageFirstLand` to `trapDamageLastLand`) and lies thicker with it (`trapDensityLastLand`). Frost rime slows, ember vents burn, sand blades bleed, spore vents poison; spikes make bleed. No trap lies within `CavernTrapPlacer.LadderClearTiles` of the ladder, and traps are lifted from the cheapest way to every chamber, the chest and each cache. Only traps are cleared from those ways: a vein may stand in one, and is dug.

### Part 2

- **D7 — The motherlode.** From tier 1, a mine has one by `motherlodeChancePercent` of `resources/config/mines.json` (34, about one in three): a mass three tiles wide (`MapPropKind.Motherlode`) in the ore alcove farthest from the ladder on the way, of the ore its band names (`motherlode`). Veins in the rock of the last tunnel show the same seam and glow low. The pocket plan places it (`ICavernPocketSites.MotherlodeOf`), so server and client agree without a packet. `GeneratorVersion` is 5; an older world is refused.
- **D8 — Work that is shared.** The mass has four stages (`MotherlodeStages`), read from its durability alone, each `MotherlodeMass.VeinsPerStage` common veins of work with the tool its ore needs. Every player whose blow did damage joins the crew; each player of the crew gets `treasure.json:motherlode:shareVeins` (3) veins' worth of ore and experience of their own at each stage, into the bag or, when it is full, at their feet. Whoever has left the game when a stage breaks gets no share of it. All four give one player twelve veins' worth.
- **D9 — The noise wakes them.** When stages two and three break, a pack of the mine's monsters comes out of dark places of the lode that no player is within `MotherlodePackRules.QuietTiles` of, `spawning.json:motherlodePack` sizing it by the crew, half a second after the sound and the falling dust, within the spawner's world budget. It goes home as any monster does. A blow that destroys the mass calls no pack.
- **D10 — Slow regrowth.** A spent mass grows back `regrowHours` (20) after its last stage by the real clock and only unseen ([prompt 354](../execution/354-nothing-appears-from-nowhere.md)). The time it is due is kept in the chunk delta (format 8), so it holds over a restart, as does the durability left. The crew is kept in memory only: after a restart a player strikes once to join again. The client marks the mass on the map when the hero comes within `MotherlodeSightings.SightTiles` of it and takes the mark off when it is found spent.

**Income.** A visit to a mine with a mass yields about twelve vein values more, one mine in three: four on average. See the economy document for the figure against part 1.

No packet, opcode or wire field was added: the mass is a prop, and its durability already travels.

## Alternatives considered

- A second, deeper level: left for a decision of its own; it needs a new world kind of travel and doubles what a pocket plans.
- Kinds as a switch in each system: five places would have to agree; one table cannot disagree with itself.

## Consequences

- A new world is needed.
- The new scenes stay within the frame budget of [prompt 333](../execution/333-dark-places-worth-entering.md) as measured at High: no managed bytes in a quiet frame and at most 11 lights in view.
- A crypt or cache roll reads the band of its tier and distance, so a late mine pays what a late player can use.
