# 292 — A treasure and a catch, in parts

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 164 part 2 (merged)
> **ADR:** none (ADR-083, ADR-088, ADR-111 and ADR-130 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/Treasure/**`, `server/Carbon.Application/World/Fishing/**`
> - `server/Carbon.Application/World/Hosting/IFishedMaps.cs`, `IGuardedMonsters.cs`
> - `engine/Carbon.Economy/Treasure/**`, `engine/Carbon.Economy/Fishing/**`
> - `engine/Carbon.Maps/Treasure/**` (new), `engine/Carbon.Simulation/**` (one new file for D2 only)
> - `tests/engine/Carbon.Economy.Tests/**`, `tests/engine/Carbon.Maps.Tests/**`, `tests/engine/Carbon.Simulation.Tests/**` (new files)
> - `tests/server/Carbon.Host.Tests/**` (new files, and `TreasureSiteSearchTests.cs`, which moves to the engine)
> - Caller edits only: `AuthoritativeWorld*.cs` (composition and calls of these two features), `Weather/WeatherService.cs`, `Needs/SurvivalService.cs`, `Inventory/InventoryCommandService.cs`, `Players/PlayerState.cs`, `Combat/KillClaims.cs`, `Combat/KillSpoils.cs`, `Monsters/SpawnedMonsterRules.cs`, `Pets/TameSearch.cs`, the field's reader of water depth under `World/Farming`; the tests that name `World.Treasure` or build a `FishingLine` (`DuelWorldTests`); `tests/architecture/Carbon.Architecture.Tests/WorldCompositionTests.cs` with ADR-130 D4 (only to lower a number); `docs/architecture.md`

## Context

`TreasureService` (797 lines, 26 constructor parameters) is all of ADR-088 on the server:

- the two requests of a player (dig, give up);
- using a map: the checks, the study time, the search for a site off the tick (again when a building is near), taking the map, rolling the circle's offset;
- the running hunts: reading the stored row on entry, showing it, forgetting it on leave;
- the dig: what breaks it, how long it takes, which answer a distance gets;
- the guards: raising, watching, sending off, telling others whether a monster is one, taking a killed one out of the normal rewards;
- the win: the ledger, the achievement, the flush, and the drop once the delete is stored;
- where maps come from: a kill, a landed fish, a crypt chest;
- filling the status for the client.

Six draws share one counter (`_treasureNonce`), so their order is part of the behaviour.

`FishingService` (383 lines, 21 constructor parameters) casts (checks, reach, water, line of sight, the wait with rain), watches every line each tick (broken, bite, too late), reels, lands the fish (draft of the bag, drop when full, codex, deeds, map, rod wear, slot changes) and tells the client. Its `TierAt` is public only because the field asks it how deep a tile is, which the chunk world already answers.

Rules that stand twice or in the wrong place:

- "The one at it stands still" is written twice with the same numbers: the dig and the cast both break on a move of more than 2 world units or on any loss of health (each with its own drift constant). The shrine's prayer has another distance and is not part of this.
- The reel window is read twice: a reel is refused when the elapsed ticks are **over** it, the tick ends the line when they are **at or over** it. Commands run before the step, so both edges are intended and pinned by `Reel_AtTheEdgeOfTheWindow_IsJudgedInServerTicks`.
- `TreasureSiteSearch` is a pure rule over map tiles that lives in the server, and its tests with it.
- `IFishedMaps` has one consumer and one implementation and closes no cycle; neither does `IGuardedMonsters`, which only `TameSearch` asks for while the kills, the spawned rules and the weather take the class. ADR-130 D2 allows neither.

`WorldMessageStreamTests` already plays a catch and a won and a given-up hunt. It holds no stored recording: it compares two runs of one build, and writes its text to the file named in `CARBON_TRANSCRIPT_OUT`, so that two commits can be compared. It does not cover leaving, dying, a failed store, rain or a full bag.

Verified, and not a fault: Dig and Give up work in singleplayer (`TreasureCard_DigAndTheQuestionBeforeGivingUp_WorkInEveryWorld`). Do not touch the desktop.

Other work changes single lines in these two services (how a guard is spawned, the namespace of `PlayerDeed`, the claim of a dropped map) and moves the field's code. Whoever merges later takes the newer line.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, the engine says what the numbers mean.** Beside their tables: the answer a dig's distance gets; where the circle's centre falls; whether a kill, a catch or a crypt chest yields a map; how long a cast waits, rain included; whether a tile is in reach; when a bite is too late to reel and when the tick ends it (both edges as today, said in one place). The site search moves to `engine/Carbon.Maps/Treasure` with its tests. Random values come in as the generator the caller made; only the site search keeps taking a seed.
- **D2, standing still is one rule**, in `Carbon.Simulation`, asked by the dig and the cast: where it began, the health last seen, and whether it is broken now. Held in a struct, no allocation.
- **D3, the treasure in parts**: the requests; studying a map until there is a hunt; the running hunts (load, show, leave); the dig; the guards (whoever asks about a guard takes this class, and `IGuardedMonsters` goes); the prize (ledger, flush, drop); the sources of maps; the rolls (the one owner of the counter); telling the client. `TreasureHuntLedger` stays as it is.
- **D4, fishing in parts**: casting; watching the lines; reeling; landing the fish; line of sight for a cast; the rolls; telling the client. Ending a line has one method. The catch takes the source of maps directly and `IFishedMaps` goes.
- **D5, names and constructors**: each class is named for its subject, none is called service, at most seven parameters each, none takes the world or `AuthoritativeWorldDependencies`. `TreasureService` and `FishingService` are gone; the world and the other features call the part that owns the state. No new class only passes calls on, and no record exists only to carry parameters: when a class needs more than seven, it has a second duty.
- **D6, nothing a player sees or a store holds changes**: the same packets in the same order, the same order of draws and of the steps in a tick (searches, hunts, prizes), the same rows, no wire or config change.
- **D7, one pull request**, fishing first: it is smaller and shares D2.

## Tasks

1. **Record first, on the old code**, as a new test with its own recording (a file in `Recordings/` as in `TradingRecordingTests`; leave the existing test files as they are in this step): a cast in rain under open sky and under a roof; a catch into a full bag; a cast broken by each cause; a map used, the player leaving during the study; a dig broken by leaving and by death; guards raised, then the owner dies, then leaves and returns; a win while a trade holds the bag; a win whose store fails once; a crypt chest's roll. Written down after each step: the packets in their order, the hunt row, bag and ground loot. It must pass before and after. Keep the text `WorldMessageStreamTests` writes on this base.
2. D1 and D2 with table tests in the engine, the edges included (at the radius, one tick before and after the window, drift of exactly 2).
3. D4, then D3, one part per commit, each deleting what it replaces.
4. D5: composition, callers, `docs/architecture.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No allocation on the tick in steady state (`StepFixedTick_WithWaitingFishers_StaysWithinTheTickAllocationBudget` stays; running hunts allocate nothing either).
- The world's lock is held where it is held today, and the site search and the store stay outside it; say so where a class expects it.
- Zero warnings, no suppression except the one the ledger has today, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue. In a caller, change only the lines that name what moved.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The recording of task 1 did not change, and the text of `WorldMessageStreamTests` (`CARBON_TRANSCRIPT_OUT`) is the same on the base and on the branch.
- [ ] `git grep -n -E "\b(TreasureService|FishingService|IFishedMaps|IGuardedMonsters)\b" -- server tests docs/architecture.md` finds nothing.
- [ ] `git grep -n "DriftTolerance" -- server/Carbon.Application/World/Treasure server/Carbon.Application/World/Fishing` finds nothing.
- [ ] No class under `World/Treasure` or `World/Fishing` has more than 200 lines or seven constructor parameters.
- [ ] No test of the site search is left in `Carbon.Host.Tests`, and each one runs in `Carbon.Maps.Tests`.
- [ ] `WorldCompositionTests` numbers are equal or lower.
- [ ] No existing assertion got weaker; the pull request shows types and lines before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New maps, fish, rods, odds or times; `treasure.json`, `fishing.json`, the locale files.
- The desktop client, the look of the float or the tracker, the wire.
- The crypt chest itself, the shrine's prayer, the save of the world.
- Faults you find: list them in the pull request, do not repair them.
