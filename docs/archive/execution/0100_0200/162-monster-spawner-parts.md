# 162 — The spawner is a schedule; tables, budgets, monsters and places are classes

> **Type:** refactor
> **Scope:** `engine`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `engine/Carbon.Creatures/Systems/MonsterSpawnerSystem*.cs`
> - `engine/Carbon.Creatures/Systems/AnchorIndex.cs`
> - `engine/Carbon.Creatures/Systems/ScanAnchor.cs`
> - `engine/Carbon.Creatures/Spawning/SpeciesSpawnTables.cs`
> - `engine/Carbon.Creatures/Spawning/SpawnBudgets.cs`
> - `engine/Carbon.Creatures/Spawning/WanderingMonsters.cs`
> - `engine/Carbon.Creatures/Spawning/MonsterPlacer.cs`
> - `engine/Carbon.Creatures/Spawning/TrackedMonster.cs`
> - `engine/Carbon.Creatures/Spawning/DepartedDebt.cs`
> - `engine/Carbon.Creatures/Spawning/PlayerSpawnState.cs`
> - `engine/Carbon.Creatures/Spawning/Surroundings.cs`
> - `tests/engine/Carbon.Creatures.Tests/MonsterSpawnerTests.cs`
> - `tests/engine/Carbon.Creatures.Tests/MonsterSpawnerGoldenTests.cs`
> - `tests/engine/Carbon.Creatures.Tests/SpawnRun.cs`
> - `tests/engine/Carbon.Creatures.Tests/BloodMoonSpawningTests.cs`
> - `tests/architecture/Carbon.Architecture.Tests/GameplayEntropyGuardTests.cs`

## Context

`MonsterSpawnerSystem` is one class in six partial files (1,134 lines) that holds the tables of species, the budgets and debts of players, the list of wandering monsters with rest and wake, the search for a place, and the schedule. Every part can write every field. The algorithm itself is new and right (prompt 116, ADR-118: caps per player, despawn with distance, light and biome); this prompt changes only who owns what.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Golden run first, committed before any change: with SpawnRun, three players (two of them together) go through dusk, Blood Moon and dawn, with kills, and one player leaves and comes back. The test writes every spawn, rest, wake and despawn (tick, species, level, rank, place) and stores the hash of that text.
- SpeciesSpawnTables (engine/Carbon.Creatures/Spawning, read only) holds which species live in which biome and depth, the habitat check and the pick by level.
- SpawnBudgets is the only writer of the players' budgets and of the debt of players who left: share, charge a kill, settle, pay, remember, take over, forget.
- WanderingMonsters is the only writer of the tracked list: refresh, tally, sweep, rest and wake, remove. The sweep stays a backward swap-remove.
- MonsterPlacer finds a place (habitat, room, the players' view), chooses the elite variant and creates the monster.
- MonsterSpawnerSystem (six partial files, 1,134 lines) becomes one file and a schedule: interval, RequestScan, night and Blood Moon, the order collect, index, sweep, populate, and the public answers. Its public members do not change, so CreatureSystems and MonsterFactory, which branch 115 holds, and the server stay untouched.
- The random streams and the number and order of draws stay the same, LeaveStream included. GameplayEntropyGuardTests (lines 39 and 61 name the system) names the class that draws.
- The system creates the parts in its constructor and calls them directly: no interface, no event, and nothing allocated in a scan. TrackedMonster, DepartedDebt, PlayerSpawnState and Surroundings become internal types in files of their own.

## Tasks

1. The golden run on the old code, committed alone.
2. One part per commit, in the order tables, budgets, wandering monsters, placer; the golden hash stays the same after each.
3. The system as one file and a schedule.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. MonsterSpawnerTests (27 tests, among them Update_ScanWithAHundredPlayers_AllocatesNothing and Update_SameKeyAndHistory_GivesTheSameSpawns), BloodMoonSpawningTests, SlimeAndVillageSpawnTests, WaterCreatureTests, CavernSpawningTests, BossLairSystemTests, and the golden run.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: CreatureSystems, MonsterFactory, MonsterBrainSystem, KnockbackSystem, WaterCreatureTests and TestCreatureAttackEffects (115); spawning config and its numbers.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named under Decisions as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/engine/Carbon.Creatures.Tests/Carbon.Creatures.Tests.csproj -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round (prompts 159 to 172). Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
