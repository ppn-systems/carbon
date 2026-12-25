# 231 — The far lands are alive

> **Type:** fix
> **Scope:** engine, tools, data
> **Depends on:** 220 (on master, or its commits below this one)
> **ADR:** a note in ADR-080
> **Declared paths:**
> - `engine/Carbon.Creatures/Definitions/MonsterDefinition.cs`
> - `engine/Carbon.Creatures/Definitions/MonsterCatalog.cs`
> - `engine/Carbon.Creatures/Spawning/SpeciesSpawnTables.cs`
> - `engine/Carbon.Creatures/Spawning/MonsterPlacer.cs`
> - `resources/config/monsters.json`
> - `resources/config/loot.json` (only `minLevel`/`maxLevel` of tables)
> - `resources/config/spawning.json` (only `spawnTables`)
> - `server/Carbon.Application/Bounties/BountyBoardPolicy.cs` (only the reads of the level cap)
> - `tools/balance-sim/**`
> - `docs/balance/**`
> - `docs/adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md`
> - `tests/engine/**`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/tools/**`

## Context

Read in master at b49c71c9 with the shipped data; check each statement before you act on it.

- **From level 101 on nothing lives anywhere.** `SpeciesSpawnTables.Table.IsEligible` asks `level <= maxLevel`. `MonsterDefinition.IsSpawnableAt` says that a `maxLevel` of 100 or more has no upper end (ADR-080), and the level grows to 65,535 with the distance. No species has a `maxLevel` above 100, so every table is empty beyond it: about 200,000 units from the origin the world stands still. Guards of buried treasure use the same pick and fail there too.
- **Six lands are empty much earlier.** The highest `maxLevel` in the table of LushPlains and BeachSand is 35, of BlossomWoods 42, of AncientForest and Savanna 45, of MistySwamp 46. One level further on, no monster appears there, in the land a new player starts in as well.
- **The document says otherwise.** `docs/balance/README.md` tells that fourteen species are open-ended since ADR-080. Seven of them never were: rock_golem 70, ash_wraith 60, moss_warden 42, bog_lurker 46, dune_scorpion 44, tundra_yeti 60, crypt_spider 42.
- **The simulator does not see it.** `tools/balance-sim` asks `IsSpawnableAt`, so its hero hunts at levels where the game has nothing.
- **Species that name a land they do not live in.** `preferredBiomes` of death_knight, bog_lurker, bloom_moth, sand_crawler_hatchling and sand_wyrm lists `Cavern`, whose table holds none of them. The Codex sends players there, and the bounty board takes them for cave dwellers. The existing test checks only the other direction.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one rule for the level.** `MonsterDefinition` alone knows what "no upper end" is, with the number in one named constant and a property that says whether a species has a cap. The spawn tables keep the definitions and ask `IsSpawnableAt`; the bounty policy and the simulator ask the property instead of comparing with 100. (The Codex page does the same later: prompt 178 owns it.)
- **D2, who goes on into the far lands.** Open-ended, that is `maxLevel` 100, become: rock_golem, ash_wraith, moss_warden, bog_lurker, dune_scorpion, tundra_yeti, crypt_spider (the document's word), and skeleton_archer, death_knight, orc_shaman with its elite orc_warlord, gnoll_raider, gnoll_trapper, bloom_moth, tide_reaver. Their loot tables get the same upper level. The starters keep their caps: wild_slime, slime_king, sand_crawler_hatchling, plains_stalker_hound, thornback_boar, frost_wolf, blood_bat.
- **D3, new neighbours.** LushPlains gets gnoll_raider (weight 25, night 30) and gnoll_trapper (15, 20); BeachSand dune_scorpion (25, 20); BlossomWoods shade_panther (35, 45). Weights may move by up to a third when a test or the report asks for it; say so.
- **D4, a guard for the world.** For every land and water table, by day, by night and under a blood moon, at every level from 1 to 100 and at 101, 150, 1,000 and the configured maximum, the pick finds a species. From level 36 on every land table offers at least three.
- **D5, where a species says it lives.** For every species that is neither boss nor elite, `preferredBiomes` equals the set of lands whose table lists it, in both directions; an elite names the lands of its base species. Correct the data, not the test.
- **D6, the balance stays.** Regenerate the reports; no new critical and no new warning without a reason written beside it. Prices, experience and drop chances are not touched. `docs/balance/README.md` says what is true and points to the data instead of listing names.

## Tasks

1. Tests first, red on the old code and data: D4 over all tables, D5 in both directions, a treasure guard at level 150, a spawner run at a level above 100 that produces monsters.
2. D1, then the data of D2, D3 and D5, each in its own commit with the counts before and after.
3. The golden log of `MonsterSpawnerGoldenTests` is recorded again once, in the commit that changes the data; the message says why.
4. The reports of `tools/balance-sim`, the README paragraph and the note in ADR-080.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). No compatibility with older versions.
- Rolls stay deterministic and never use the public seed (ADR-026). The pick allocates nothing; the existing allocation tests of the spawner stay green.
- No new package, no new packet, no new level field.
- Beside this prompt may run 211, 215, 226, 229 and 230; none of them owns a path above.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, an allowlist, a fixture) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The tests of task 1 were red before; the pull request shows their messages.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] A table in the pull request: per land the species that can appear at levels 10, 36, 60, 100 and 150, before and after.
- [ ] A dedicated server runs with a hero placed at level 150 and at level 45 in LushPlains, and monsters stand around them; the counts are in the pull request.
- [ ] The balance report has no new critical; what moved by more than 5 % is listed.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/server/Carbon.Host.Tests/Carbon.Host.Tests.csproj -c Release --filter "FullyQualifiedName~Bounty|FullyQualifiedName~Treasure|FullyQualifiedName~Spawn|FullyQualifiedName~Balance"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The pools of the bounty board by species (a later prompt), new species, new art, the Codex page.
- Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
