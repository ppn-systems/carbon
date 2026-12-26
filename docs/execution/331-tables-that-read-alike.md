# 331 — Tables that read alike

> **Type:** refactor, with one fault repaired (what an operator is told about a broken `monsters.json` or `spawning.json`)
> **Scope:** engine, server, tools
> **Depends on:** 318 (it edits `AttackProfileDefinition` and `monsters.json`), 321 (its offers use `ArenaTicks`), 206 (it takes the world boss apart), 323 part 1 (it names the file of a refused configuration: say the name once); pull request 2 also: 329 part 1 (it decides which pack is on and which dependency is missing, in the same files)
> **ADR:** ADR-170 (one way to read a rule table), written here, Accepted by delegation of the owner; it builds on ADR-111
> **Declared paths, pull request 1 (the tables):**
> - `engine/Carbon.Primitives/Validation/**`
> - `engine/Carbon.Items/{Repair,Enhancement}/**`, `engine/Carbon.Items/Enchanting/EnchantmentCompiler.cs`, `engine/Carbon.Items/Serialization/ItemsJsonContext.cs`
> - `engine/Carbon.Creatures/{Definitions,Spawning/Config,Scaling,Serialization}/**`, `engine/Carbon.Creatures/CreatureContent.cs`
> - `engine/Carbon.Progression/Races/**`, `engine/Carbon.Progression/Serialization/ProgressionJsonContext.cs`
> - The other `engine/**` files that catch a `JsonException` and throw an `InvalidDataException` (D2; that block, its check of a lower-snake code and its `using` only), and `engine/Carbon.Configuration/Modding/ModId.cs`
> - `tests/engine/**`, `docs/adr/ADR-170-*.md`
>
> **Declared paths, pull request 2 (the economy, the mods, the seconds):**
> - `engine/Carbon.Economy/GameEconomy.cs` and new files beside it, `engine/Carbon.Economy/Loot/**`, `engine/Carbon.Economy/Simulation/EconomySimulator.cs`, `engine/Carbon.Economy/Config/Modeling/PlayerModel.cs`, `engine/Carbon.Items/Catalog/ItemRules.cs` and one new file beside it
> - `desktop/Carbon.Desktop.Abstractions/Configuration/Synced/SyncedItemCatalog.cs`
> - `engine/Carbon.Configuration/Modding/*.cs`, `tools/mod-tool/**`
> - `engine/Carbon.Primitives/Time/**` (new), and the `engine/**` files that multiply seconds by a tick rate (D9)
> - `server/Carbon.Application/World/{War,Arenas,Duels,PlayerTrade}/**`, one new file in `server/Carbon.Application/World/Hosting/`
> - `tests/engine/**`, `tests/shared/**`, `tests/tools/**`, `docs/economy.md`
>
> **Caller edits only, both:** `server/Carbon.Application/**`, `server/Carbon.Host/Configuration/ServerGameConfig.cs`, `desktop/**`, `tools/{balance-sim,screenshots,benchmarks}/**`, `tests/server/**`, `tests/desktop/**`

## Context

The rules of the game stand in JSON documents. `EnchantmentCompiler` and `EnchantmentCatalog` (since 203) show how such a table is read well: a document that is only data, a compiler that reads and judges it, a catalog that only answers. The large tables do not do so:

- `RepairTable` (467 lines) reads, judges (21 refusals), and answers four different questions: what wears how fast, when a bar turns yellow, what a repair costs, how much of it a bag can pay. Its constructor has 10 parameters.
- `EnhancementTable` (449) judges with 24 refusals, and holds the roll of an attempt as four static methods (`Roll`, `Resolve`, `GetOdds`, `Guard`) which read nothing of the table, only the step and the scroll.
- `RaceCatalog` (373) is its own document: a public list with a setter, which is no catalog until somebody calls `Validate()`; that call fills the lookup and writes `Rgb` into the definitions. The rule for a reload (`RequireCompatibleWith`) stands in it too.
- `SpawningConfig` (376) is document, judge and three derived settings (`ForArena`, `ForDungeon`, `WithSafeZoneRadius`). Everything can be set at any time, so `MonsterScaling` judges it again in its constructor.
- `MonsterCatalog` (376) judges in its constructor while it fills four arrays that run side by side.
- `GameEconomy` (395) names 20 documents three times over: in a `Load` with 20 strings, in one from a config snapshot, in one from a folder. Its constructor has 19 parameters. The eight tables of `ItemRules` are put together in three places: here, in `ItemRules.LoadShippedDefaults` and in the client's `SyncedItemCatalog`. `EstimateBandKillGoldPerHour`, the income of a hunter, has nothing to do with loading.
- `ModDiscovery` (379) is no rule table. It scans the disk, sorts packs into on and off, finds which can load together, and lists them for the settings. `Discover` (the server, which refuses) and `DiscoverAll` (the client, which leaves out) repeat how the packs are read and sorted; `leftOut is null` means "refuse" all through the scan.

What stands twice in the judges:

- The same `try`, `catch (JsonException)`, throw `InvalidDataException` stands **34 times** in the engine, in 27 of them with `"<file> is malformed: …"`, in four tables with `"is not valid"`, and in three (`ModManifest`, `ModToggleStore`, `ScriptCompiler`) with a sentence of their own.
- "This code is an item of `items.json`" is written again in each table; "lower snake" in `RaceCatalog.IsCode`, `EnchantmentCompiler.IsLowerSnake`, `AchievementCatalog.IsId` and `ModId.IsValid`, each with its own length and first letter.

**A real fault.** `monsters.json` and `spawning.json` alone refuse with a bare `JsonException` or `ArgumentException`. `ServerGameConfig` wraps it, and the operator reads `Server config is invalid: Elite chances must lie in [0, 1].`, without the file. A monster that is listed twice throws an `InvalidOperationException`, which passes that wrapper. On the client `SyncedMonsterCatalog` catches only the first of the three kinds. And `null` inside a list (`"families": [null]`) gives a `NullReferenceException` in several judges, though `RespectNullableAnnotations` refuses it for every single key.

**Seconds in ticks.** About 60 places in `engine/` and `server/` multiply seconds by a tick rate. `WarTicks` and `ArenaTicks` are one class under two names; `ActiveDuel` writes the product five times. Four ways to round are in use, and which one is meant can only be seen from the cast: whole seconds, cut off, up, and to the nearest, sometimes with at least one tick.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

Pull request 1:

- **D1, one form (ADR-170).** `<Subject>Document` is data with `init` and no rule. `<Subject>Compiler` reads the text, judges the document, names file, key and reason, and builds the table. The table is made only by its compiler, is complete from its first moment, never changes, and holds no message. A document that is its own settings (`SpawningConfig`) needs no third type: the compiler gives it back judged. No base class and no interface for compilers.
- **D2, one reader** in `Carbon.Primitives/Validation`: text, `JsonTypeInfo<T>` and file name in; a document or an `InvalidDataException` out, for malformed and for empty. It replaces the 31 blocks of the documents with a fixed name; "is not valid" becomes "is malformed" there, and a table that calls an empty document something else than "is empty" keeps its word. The three of mods and scripts name a pack or a script and stay. The check of a lower-snake code gets one method beside it, with length and first letter as arguments; each caller keeps its limits.
- **D3, repair and enhancement.** `RepairTable` keeps the families and the quote. How a strike wears, the band of a durability bar and the smith's fee are small values with their numbers and their one rule. Whether a bag holds the materials is asked of `RepairQuote`. The roll, the odds and the weight total of an attempt go to `EnhancementStep`, what a scroll turns an outcome into to `EnhancementProtection`; `EnhancementTable` finds the step. The random draws stay as they are.
- **D4, races, monsters, spawning.** `RaceDocument` is read, `RaceCatalog` answers; the reload rule is a class that takes both catalogs. The four arrays of `MonsterCatalog` become one row per monster, and what the client starts with is a named empty catalog. The behaviour of a monster is judged apart from its body. `SpawningConfig` and its parts are records that a copy changes with `with`; the second judgement in `MonsterScaling` goes. A test that set a property makes a copy.
- **D5, every refusal is an `InvalidDataException` that begins with the file.** For monsters and spawning that is new: the sentence after the file name stays word for word, also for the ranks. A twice-listed monster and a `null` in a list are refused the same way, with their place. All other messages do not change by a letter, except for the word of D2.

Pull request 2:

- **D6, one way to load the economy**: from a function that gives the text of a file or `null`. The snapshot and the folder are two such functions, and the list of documents stands once, with what is optional and what falls back to the shipped copy. The overloads with 5 and 20 strings go; a helper in `tests/shared` gives the shipped texts with some replaced or left out. A missing file that is needed is refused by its name in one way for both sources. The properties of `GameEconomy` keep their names, and are set by name instead of by 19 parameters.
- **D7, the tables of the items are put together once**, in `Carbon.Items`, with the same kind of function. `GameEconomy`, the shipped defaults and `SyncedItemCatalog` use it. The client still keeps its rules when one of the four needed documents is missing or one is refused. The hunter's income becomes a class of its own beside the loot, and finding the stage of a level is asked of `PlayerModel`, there and in `EconomySimulator`; each keeps what it does when there is none.
- **D8, the mods in parts**: what a pack looks like on disk (names and limits, which `ModArchiveExtractor`, `ModToggleStore` and the mod tool read today from `ModDiscovery`); the scan; on or off and in which order; which packs can load together, beside `ModDependencySorter`. What 329 decided there (whoever chose a pack has it; a dependency is judged once) is moved, not decided again. The scan tells each fault to its caller with cause and place: the server throws the cause at the first one, the client writes it down and goes on. No `null` that means "refuse".
- **D9, seconds become ticks in one place**, `Carbon.Primitives/Time`, with one method per rounding, named after what it does, in the number type of today. All products of seconds and a tick rate in `engine/` go there (a refill per minute and ticks told as milliseconds are none; the tolerance in `EatActionSystem` stays), and those of `World/{War,Arenas,Duels,PlayerTrade}`; `WarTicks` and `ArenaTicks` become one class in `World/Hosting`. In the rest of `server/` change a product where the edit is that expression alone and no open branch holds the file; list the others. **No number may change**: where today cuts off, it still cuts off. The length of a day (`WorldProgression`) and wall-clock times are another subject.
- **D10, nothing else changes**: no document, no price, odd or draw, no packet, no stored form.

## Tasks

1. Before anything else, on the old code: a recorded table for each of `repair.json`, `enhancement.json`, `monsters.json`, `spawning.json` (with its ranks) and `races.json`. Each refusal in the code gets one spoiled copy of the shipped document (about 130 in all), and the recording holds the type of the exception and the whole message. Add a `null` in each list, and a monster listed twice. A refusal that no document can reach is listed, and goes with the code that holds it.
2. On the old code too: the balance report; the odds of each step of each tier with each scroll, and 1,000 rolls of a fixed key; the repair quotes of all items at both venues for three states of wear; for D9 a table of each product × rates 20, 30 and 60 × its shipped seconds.
3. Pull request 1: D2, then one table per commit (repair, enhancement, races, monsters, spawning); each commit deletes the old code. ADR-170 with the last.
4. Pull request 2: the record of task 1 for the economy (each document missing, each malformed, from snapshot and folder) and for mods (each `ModLeftOutReason`, and what the server says to the same folder) first; then D6 to D9, each its own commit.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. A type you add or touch has at most seven constructor parameters; `ItemRules`, which is the bag of the eight item tables, keeps its eight.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation.
- No reflection in the JSON (Native AOT): the reader takes the metadata of the generated contexts.
- What is asked on the tick (wear of a strike, durability band, attack profiles, seconds in ticks) allocates nothing.
- Which of two faults in different documents is told first may change with D6 and D7; within one document the order stays.
- `engine/Carbon.Primitives` references nothing, and no project gets a new reference.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The recordings of task 1 differ only by the file name in front, the exception type of monsters and spawning, and the cases `null` and "listed twice"; the difference stands in the pull request.
- [ ] The recordings of task 2 are equal, and `git status --short docs/balance` is empty after the balance tool ran.
- [ ] `git grep -n "catch (JsonException" -- engine` finds the reader and the blocks that do more, each of them named with its reason.
- [ ] No table or catalog of D3 and D4 contains `JsonSerializer` or `InvalidDataException`; `RaceCatalog` and `SpawningConfig` have no public `set` (`init` is none) and no `Validate`.
- [ ] No type touched in the seven subjects has more than 250 lines of code beside its document properties; the list of types and lines before and after stands in the pull request.
- [ ] `GameEconomy.Load` has two forms, function and snapshot, beside `LoadFromDirectory`, and each file name of the economy stands in one place of the loading.
- [ ] `git grep -nE "WarTicks|ArenaTicks" -- server tests` finds nothing, and the products that D9 left in `server/` are listed.
- [ ] A server with `"dayEliteChance": 2` in `spawning.json` refuses with a sentence that names `spawning.json`, and `SyncedMonsterCatalog` keeps its catalog when a value of the new one is refused; both have a test that was red before.
- [ ] No existing assertion got weaker, except the type of exception that D5 changes, which the pull request lists.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests -c Release
dotnet test tests/tools/Carbon.ModTool.Tests -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The judges of the other tables (`GemCatalog`, `LuckyWheelTable`, `FishingTable`, `ItemCatalog`, `ProgressionConfig` and so on) beyond the block of D2; the checks between documents in `ServerGameConfig`; how a refused start is shown (323); new keys or limits; ticks and seconds on the client. Faults you find: list them in the pull request, do not repair them.
