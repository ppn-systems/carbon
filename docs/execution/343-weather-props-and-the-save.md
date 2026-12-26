# 343 — Weather, props and the save

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** the three pull requests do not wait for each other. 1: 327 pull request 1 (the token's drop) and 339 pull request 1 (needs, operator). 2: 332 parts 2 and 3 (the parts of the ground). 3: 336 part 2 (a reward and its board in one commit), which itself waits for 328
> **ADR:** none (ADR-085, ADR-088, ADR-091, ADR-103, ADR-109, ADR-111, ADR-126 and ADR-130 keep their rules)
> **Declared paths, pull request 1 (sky and season):**
> - `server/Carbon.Application/World/{Weather,Seasons}/**`, `server/Carbon.Application/World/Hosting/IRain.cs`
> - `engine/Carbon.Maps/Weather/WeatherRules.cs`, `engine/Carbon.Economy/Seasons/**`
> - Caller edits only: `server/Carbon.Application/World/Fishing/BiteWait.cs`, `server/Carbon.Application/World/Players/PlayerInputs.cs`, `server/Carbon.Application/World/Combat/KillSpoils.cs`, `server/Carbon.Application/World/Admin/WorldAdminEnvironmentService.cs`, `docs/technical/architecture.md` (the row of `IRain`)
>
> **Declared paths, pull request 2 (what comes back):**
> - `server/Carbon.Application/World/{Props,Caverns}/**` (not `CavernHazard*`), `server/Carbon.Application/World/Hosting/{WorldTables,WorldReload}.cs`
> - Caller edits only: `server/Carbon.Application/World/Construction/HandPlacement.cs`
>
> **Declared paths, pull request 3 (the save):**
> - `server/Carbon.Application/World/Persistence/**` (`HeldCharacterSettlement` and `HeldCommitQueue` only as callers of D10), `server/Carbon.Application/World/Farming/HarvestSavePace.cs`, `server/Carbon.Application/World/Treasure/{TreasureHuntLedger,HuntFlush}.cs`, `server/Carbon.Application/World/Commerce/TraderSalesLedger.cs`
>
> **All, caller edits only:** `server/Carbon.Application/World/Hosting/**`, `server/Carbon.Application/World/AuthoritativeWorld.cs`. **Tests:** `tests/server/Carbon.Host.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/**`, `tests/engine/{Carbon.Maps.Tests,Carbon.Economy.Tests}/**`

## Context

Read on a master where the prompts named above had landed only in part; look again at what they left.

- **`WeatherService`** (332 lines, 19 constructor parameters) is four things: which weather this period has, whether it rains on a spot, rain that puts out fire, and lightning (when, where, the warning, the blow on a player and on a monster). It is built long after the monsters that ask it how far they see, so `Late<WeatherService>` closes a cycle. That question needs only the rules, the environment and the roofs. `IRain` has one implementation and no double. "Tell everybody the environment" stands three times: here, in `EnvironmentBroadcast` and in the operator's service.
- **`SeasonService`** (314, 16): which season runs, who was told, the keeper, the trade of tokens, the token from a kill, and whether a hand holds a firework, which is no matter of seasons and stands again in `HeldItemKinds.IsFirework`. Its table of codes repeats `SeasonCodes`.
- **`PropRegrowthService`** (261, 14): what is due comes back; it plants; it holds the rules of regrowth, though every other table that a reload swaps is in `WorldTables`, so three lambdas and `WorldReload` ask a service for a table; two debug scenes. `SaplingPlanting` is half of the planting and passes the rest on. `TryPlantSapling` by connection is called by tests alone; a player plants with the hand (`HandPlacement`).
- **`PropHarvestCommandService`** (156, 12): the queue, may this hand swing, the swing. "Strike, send the worn slot and the news of the prop" is written again in `PropSwing`. Its synchronous entry with the lock is called from outside by tests alone.
- **`CavernCryptCoordinator`** (177, 13): what goes into a crypt chest, which chests a dead warden fills again, and who near them is told.
- **`WorldSaveService`** (359, 15) is above all one order, and that is right. But the collecting, the hunts that failed and the owed leavers stand in the same method, `EnterAsync`/`Exit` of the hunts' ledger is the lock of **all** saves of a world and is taken by hand at five places, and a save that must happen soon exists twice, word for word: `RunExchangeSaveAsync` here and `SaveAsync` in `HarvestSavePace`.
- **A batch that is not brought to its end.** `SaveRowsGatedAsync` collects rows under the lock and gives them back in `CompleteLocked`. Stores that fail are caught. An exception between the two is not: `BuildRights.SaveAsync` waits for its turn behind the save of another world with the caller's token, and throws when a stop cancels the save of every ten seconds. Then the chunks are no longer marked as changed, the characters stay in flight, so the last save does not write them, and `PlotsSaving` stays set. `WorldTickRunner` says so of its own save: "a cancelled save could drop rows it had already collected".

**Looked at, and they stay.** `WorldReload` (13): its content is the order of a reload; it loses one parameter through D6. `WanderingTraderService` (249, 10): one round over the villages near the players, with its state in one small class. `ChunkDeltaServer` (152, 12): one answer with its refusal; prompt 330 works in its folder. `ShrineService` (245, 11) belongs to prompt 335; the list of used shrines, a text that is taken apart at three places, is worth a prompt after it. For these the number of parameters alone is no reason. `HeldCharacterSettlement` and the steps of auction, mail and guild vault around a commit are taken apart by prompt 344.

Recorded runs that exist: `WorldMessageStreamTests` (writes to the file named in `CARBON_TRANSCRIPT_OUT`: weather, lightning, seasons, planting, harvest, saves), `GatheringRecordedRunTests`, `FarmingWorldTests.RecordedRun`.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Names may change where the code has a better word; duties may not. In brackets stands what a part needs; a part that needs less takes less. Who is given the ground reads the tile size there.

**Pull request 1**

- **D1, the weather in parts**, in `World/Weather`:
  - `Rain` (rules, environment, ground, whether this is the Overworld): does it rain, is a spot under the open sky, how far a monster sees there. It is built with the ground and given to the monsters, the fishing and the parts below. `Late<WeatherService>` and `IRain` go, and `WorldLateCycles` is one lower.
  - `WeatherSchedule`: a new period sets the weather. `EnvironmentBroadcast` is the one way to tell everybody, the operator's included.
  - `RainOnFire` (rain, players, simulation, status effects). `Storm`: when the next strike comes near whom, and what is due. `StrikeWarning`: the place, never a roof or a village, and who sees it. `LightningStrike`: who stands in the ring, with the blow on a player and the blow on a monster as two classes. It is built where the reactions to a blow exist, so the tick step hands nothing in.
  - `WeatherRules` in the engine says from given draws how long until the next strike and how far from the player it lands, and what a strike takes from a maximum of health.
- **D2, the seasons in parts**, in `World/Seasons`: `SeasonNow` (tables, switch, time); `SeasonNews`, who is told what and when; `FestivalKeeper`, only in the world that has one, who comes and goes and whether somebody stands beside; `FestivalExchange`; `TokenDrop`. Whether a kill counts and drops for a given draw is a rule of `SeasonCalendar`; tokens against goods on a copy of a bag, all or nothing, is a rule beside `Festival`. The codes come from `SeasonCodes`. `PlayerInputs` asks `HeldItemKinds` about the firework.

**Pull request 2**

- **D3, the props in parts**, in `World/Props`: `PropRegrowth`, the step of every second; who stands on a tile or near it, a class of its own (players, simulation); a changed prop is marked for the save and told in one call; the two debug scenes, one class that neither marks nor tells, as today.
- **D4, planting is one class**: reach, arrival ground, the held sapling, the ground's answer, one unit less, the save. The entry by connection goes. Tests that used it plant with the hand or through a seam of their own, with their assertions.
- **D5, one blow on a prop** for the tick and the key: the strike, the worn slot, the news. The key also tells a prop that resisted, the tick only one that the tool was too weak for: this difference stays. The key itself is: the request with its queue; may this hand swing and does it pay (riding, wait, lock of a cast, stamina); the swing. The order of refusals stays, and the hand is read by `HandSlot.Read`.
- **D6, the rules of regrowth are a table** of `WorldTables`, swapped like the others. The lambdas that ask for them go.
- **D7, the crypt in three**: what goes into a chest; which chests are filled again after a warden's death; who near them hears of it.

**Pull request 3**

- **D8, the order of a save is written once and readable in one method.** Its steps, and what each holds:
  1. Under one lock everything is collected: sales of the traders, hunts, characters, chunks, plots, and what 336 added.
  2. Sales of the traders, then what a rift paid, then the hunts, each before the bags.
  3. If the hunts fail, the bags they belong to stay behind, with their plots; if one of them exchanged something, or an owed traveller is among them, all bags and chunks do.
  4. The owed leavers are added; bags, chunks and plots are one commit. Then the owed are settled and the batch is ended.

  Collecting, "hunts before bags" and "bags with the owed" are a class each; the sales take back their own rows when their store fails. The tower's best before it, and codex and war results after it, are the flush of a world, a class that calls the save.
- **D9, one turn.** The lock of all saves of a world is a `FlushTurns` that the save and the flush of the hunts run in. `EnterAsync` and `Exit` go, and nobody outside takes a turn by hand.
- **D10, one save soon.** "Queued once, takes later callers with it, never fails, one warning" is a class that the harvest and the exchange ask. When a harvest asks (at once, then at most once a second) stays in `HarvestSavePace`. If both ask before the collecting, one save does for both; that is the only change.
- **D11, what was collected comes to its end**, on every way out of the save, a cancelled one too: written rows are released, all others are as unsaved as before, and `PlotsSaving` is off.

**All**

- **D12, narrow constructors**: at most seven parameters in every class a decision makes or splits. No parameter object made to get under the number.
- **D13, nothing else changes**: packets and their order in a tick, random draws and their order, the order of floating-point operations, answers and their order, rows, the schema, the config files.

## Tasks

1. Pull request 1, on the old code: keep a transcript of `WorldMessageStreamTests`. Add what `WeatherWorldTests` and `SeasonWorldTests` lack: a storm that ends with strikes on their way, a strike that is due in the tick a new one is warned, a guard of a treasure left with one health, a move between two worlds while a season runs. Then D1 and D2, each part a commit that deletes the old code, with table tests of the rules in the engine.
2. Pull request 2, on the old code: the transcript; the refusals of the key as a table (each reason, and two at once); a reload that changes regrowth while a stump waits. Then D6, D3 to D5, D7.
3. Pull request 3, on the old code, before anything else:
   - a list of all store calls, in order, of one flush in which everything has changed, and the same with each store failing in turn: what was written, what is still unsaved, what the next flush writes. `SaveAtomicityFixture` has the stores that die after a number of writes;
   - red on the old code: a save that is cancelled while another world writes its build rights, then a save that works: chunk, bag and plot must be stored. Compare what a store that ends with its token has written, not what a store in memory took before the stop.

   Then D11 alone, then D9, D10, D8. After each of these commits the tests that prove the order pass unchanged: `SaveAtomicityTests` (all), `TreasureWorldTests.Flush_WhenTheHuntIsNotSaved_HoldsBackTheBagUntilItIs`, `TraderWorldTests.Transfer_WithUnsavedFarmPlots_SavesTraderSalesBeforeTheBag`, `FarmingWorldTests.OwedTraveller_WhoseHuntIsNotSaved_KeepsTheChunksBackToo` and its `Harvest_…` tests, `WorldPersistenceFlushTests`, `ShutdownSaveTests`, `AuctionTests`, `MailTests`, `GuildVaultTests`.
4. Measure 1 and 2 before and after, on the same machine: `TickTimingReport` and the allocation tests.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, and finished prompts lie in `docs/archive/execution/`.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it. No new `Late<T>`; the counts of ADR-130 only shrink.
- No allocation on the tick in steady state, and no step gets slower. The world's lock is held where it is held today, and no store is called under it; a method that expects it says so. What is collected together stays under **one** lock: two would let a bag hold a purchase whose sale was drained before it.
- Neighbours: 330 part 2 works in `World/Replication`, 335 in `World/Shrines`, `TileReach` and the engine's planting question, 338 in the client's weather. 342 splits `World/Combat` and asks "does anything hurt this player" and "is this a blood moon" in one place each; 344 pull request 1 takes `HeldCharacterSettlement`, `HeldCommitQueue` and the steps of auction, mail and vault. Where one has landed, start from it; where not, change only your lines.
- Zero warnings, no suppression, no new package or project. Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

Each pull request answers for its own decisions.

- [ ] No type a decision makes or splits has more than 250 lines or more than seven constructor parameters.
- [ ] 1: `git grep -nwE "WeatherService|SeasonService|IRain" -- 'server/*.cs'` finds nothing, and `WorldLateCycles` is one lower than before.
- [ ] 2: the same search for `PropRegrowthService|PropHarvestCommandService|CavernCryptCoordinator|TryPlantSapling` finds nothing.
- [ ] 3: the same search for `SaveRowsGatedAsync` finds nothing, and `git grep -n "\.EnterAsync(" -- 'server/Carbon.Application/World/*.cs'` finds no save.
- [ ] 3: the list of store calls is the same before and after for each failing store, apart from D10; the cancelled save of task 3 was red and is green, and is red again when D11 is taken back.
- [ ] 1 and 2: the transcript is the same before and after, with the commit it was recorded on; the figures of task 4 are in the pull request; no time is worse by more than the spread of the old runs, and bytes are equal or lower.
- [ ] The pull request shows types, lines and parameters before and after, and what was not run. No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
CARBON_TRANSCRIPT_OUT=/tmp/after.txt dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~WorldMessageStreamTests"
CARBON_TICK_TIMING=1 dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~TickTimingReport"
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The classes listed as staying, `HeldCharacterSettlement` and what goes with it (344), `WorldPersistenceFlusher` and `OwedCharacters` beyond their calls, the order in which a journey saves (336), the final save and its budget, other weather, seasons, odds or times, what a player sees. Faults you find: list them in the pull request, do not repair them.
