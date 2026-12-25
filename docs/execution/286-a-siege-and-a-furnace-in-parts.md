# 286 — A siege and a furnace, in parts

> **Type:** refactor
> **Scope:** server, engine; one caller in desktop
> **Depends on:** part 1: 222, 227, 262; part 2: also 266
> **ADR:** none (ADR-053, ADR-096, ADR-111 and ADR-130 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/Smelting/**`, `server/Carbon.Application/World/Defence/**`
> - `server/Carbon.Application/World/Hosting/IBaseDefenders.cs` (deleted)
> - `engine/Carbon.Items/Smelting/**`, `engine/Carbon.Items/Carbon.Items.csproj` (one reference to `Carbon.Contracts.Items`, for `FurnaceSlot`), `engine/Carbon.Maps/Building/Furnaces/**`, `engine/Carbon.Maps/Building/Defence/**`
> - `tests/engine/Carbon.Items.Tests/**`, `tests/engine/Carbon.Maps.Tests/**`, `tests/server/Carbon.Host.Tests/**`
> - `docs/adr/ADR-053*.md`, `docs/adr/ADR-059*.md` (only where they name a class that moved)
> - Caller edits only: `server/Carbon.Application/World/AuthoritativeWorld*.cs`, `World/Construction/ConstructionService.cs`, `World/Construction/MonsterSiegeService.cs`, `World/War/**` (the one consumer of `IBaseDefenders`, which 266 may have moved), `World/Monsters/SpawnedMonsterRules.cs`, `World/Farming/**` (where it asks the grounds or is asked by the raid), `World/Commands/WorldCommand{Kind,Executor}.cs` (comments that name the service), `desktop/Carbon.Desktop/Gameplay/Smelting/FurnaceInteraction.cs`, `tests/architecture/Carbon.Architecture.Tests/WorldCompositionTests.cs` and `docs/adr/ADR-130*.md` (only to lower a number)

## Context

`FurnaceService` (692 lines, 13 constructor parameters) is the port for two requests and its command queue; the hand that moves a stack between bag and furnace; the set of burning furnaces with their lit state; who watches which furnace and what they are sent; the spill of demolished furnaces; the rebuild after boot; and putting contents back after a raid.

- What a furnace is stands in three places: `FurnaceState` (engine, a bag of settable fields), `FurnaceSmelter` (engine, the tick) and, in the service, what may be put and taken. "Which slot holds what" is switched on in three ways there.
- "The furnace standing on this tile, with its delta and contents" is asked in four ways (`Resolve`, `TryGetFurnace`, the sweep, the viewers).
- The client's `FurnaceInteraction.Load` decides again which slot an item belongs in (smeltable to input, else fuel to fuel).
- Every message order comes from a collection: `_active` is walked backwards with swap-removal, `_stocked` decides the order of spills (and so of new entity ids), `_viewers` the order of status messages.
- A furnace smelts while the world ticks, watched or not. Time the server is down is not made up (ADR-053 D4). Progress is written to the delta each tick, but the chunk is marked dirty only when something starts, completes, stops or is moved (D5).

`BaseDefenceService` (742 lines, 26 constructor parameters) is the judgment over a war horn, the clock of waves, spawning, the siege strikes, the end with rebuild and reward, the status messages, the marks mirrored into chunk deltas, the recovery after a restart, and the horns owed.

- There is no stored "base". A plot is what stands within the plot radius of a guard post and belongs to its owner or a mutually granted one (`DefenceGrounds.PlotAt`, `AreLinked`). "Two posts share a plot" (twice the radius) is written twice.
- Waves, absence and outcome are plain counters in `DefenceBattle`, moved by the service, and can only be tested through a whole world.
- "A chest never breaks in a battle" stands in `TryStrikePlotLocked` and in `ConstructionService.TryBeginStrike`.
- `DefenceGrounds.RadiusTiles` is a settable copy of one rule, defaulted from `DefenceRules.Default`.
- `IBaseDefenders` has one implementation and one consumer.
- At boot the service sets `ConstructionService.FootprintChanged` to null and hangs it back (262 changes who gives that hook).
- The random draws of a wave: one stream per post and tick; per monster its kind (not for the elite), then an angle and a distance per spawn attempt, up to 32. A kind missing from the catalogue draws no position.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, two pull requests** from two branches, `[exec/286]` part 1 the furnace, part 2 the raid. Part 2 starts from part 1. Each is complete by itself.
- **D2, a furnace's rules are in `engine/Carbon.Items/Smelting`**, beside `FurnaceSmelter`: what may go into which slot, put, take, empty it out, and which slot an item belongs in. Server code sets no field of a `FurnaceState`, except where the debug furnace of `AuthoritativeWorld` fills a new one; the setters stay for the stored form. The client asks the same rule for the slot of a clicked or dropped item and keeps its own refusal texts.
- **D3, what goes into an empty input starts its own smelt.** Today a take and a put of another ore handled in one tick leave `IsSmelting` and the progress standing, so the new ore inherits fuel paid for the old: one plank smelts an ore that costs four units. A put into an empty input ends any smelt under way; the burned charge stays (ADR-053 D2). This is the one change of behaviour, in its own commit, with its test.
- **D4, the furnace on the server** is: the requests and their queue; the hand; the burning furnaces; the watchers; the spill of the demolished; the rebuild after boot or raid. A furnace that is torn down spills in the same tick, not at the next sweep, so that a new one on its tile starts empty. One lookup of "the furnace on a tile". The raid gives contents back through the class that rebuilds, not through the port.
- **D5, a raid's rules are in `engine/Carbon.Maps/Building/Defence`**: the raid's clock and its verdict each second (next wave, won, abandoned), the life of a `DefenceMark` (running, cooling, horn owed, horn returned), nearness and shared plots, the order in which a post is searched, what a monster may strike and what is never rebuilt, and the ring a spawn is drawn on. The engine counts monsters; it does not hold their entities. Its verdict is a type of its own: `Carbon.Maps` does not reference `Carbon.Contracts.Items`, so the server turns it into a `DefencePhase`. `ConstructionService` asks the same rule for chests, traps and posts. The grounds take the rules, not a copied radius.
- **D6, the raid on the server** is: the judgment over a horn; the wave spawn; the siege strikes; the second-by-second step; the end (monsters gone, ruins rebuilt, mark, status, reward); the marks, sole writer of delta marks; the recovery after boot; the owed horns; the status messages. Each a class named for its subject, none called service unless it is one.
- **D7, narrow constructors**: at most seven parameters, no class takes `AuthoritativeWorldDependencies`, and no parameter object made only to get under the number. A need with several owners follows ADR-130 D1. Delegates that only reach one class become that class.
- **D8**, `IBaseDefenders` goes; its consumer takes the class that answers. The boot no longer unhooks a listener and hangs it back: the rebuild says so in its call, or the composition gives the hook afterwards, whichever fits what 262 left.
- **D9, nothing else a player sees or a store holds changes**: the order of refusals of a horn, the order of messages in a tick, the random draws, entity ids and rows stay as they are.

## Tasks

1. Before any split, on the old code, add scenes under `tests/server/Carbon.Host.Tests/ScriptedRun/` to the scripted run (`WorldMessageStreamTests`), which already plays a little of both. Write the chunk rows of the tiles used as well as messages and bags.
   - Furnace: two viewers; fuel runs out; output fills and is taken; input taken mid-smelt; a stranger; a held bag; a furnace demolished while open and stocked; a restart mid-smelt with time passing while down.
   - Raid: every refusal reachable; a horn to the reward with a chest, a stocked furnace, a door and a trap in the plot; a won raid with the blower gone and a defender near; a restart mid-raid with a full bag at the return of the horn.
   No scene puts another ore in the tick that emptied the input: D3 changes that on purpose and has its own test. Keep the text of the old code (`CARBON_TRANSCRIPT_OUT`) and compare after each commit.
2. Part 1: D2 with table tests in the engine (each slot × empty, same item, other item, full, smelting), then D3, then D4 one class per commit.
3. Part 2: D5 with tests in the engine that build no world, then D6 to D8 one class per commit.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation, no reader for an old stored form.
- No allocation on the tick in steady state (`Furnace_ActiveTick_AllocatesNothing`, `RunningBattle_TicksWithoutAllocatingInSteadyState`).
- The world's lock is held where it is held today; say so where a class expects it.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched under the declared `Smelting`, `Furnaces` and `Defence` folders has more than 250 lines or a constructor with more than seven parameters; `FurnaceService` and `BaseDefenceService` are gone or only answer their port.
- [ ] `git grep -n "IBaseDefenders"` finds nothing; `DefenceGrounds` has no settable copy of the plot radius.
- [ ] The engine tests of the raid cover: a wave on time and early, the last wave won, the grace of absence, a fallen post, each state of a mark.
- [ ] A test of the take-and-put in one tick fails on the old code and passes.
- [ ] The text of the recorded run is the same before and after, in both pull requests.
- [ ] ADR-130's numbers are equal or lower.
- [ ] Each pull request shows types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New recipes, waves, numbers or rewards; chests and other stations; the furnace window and the raid banner; packets and stored forms; catching up offline time. Faults you find: list them in the pull request, do not repair them.
