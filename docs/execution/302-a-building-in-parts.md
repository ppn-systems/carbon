# 302 — A building, in parts

> **Type:** refactor
> **Scope:** engine, server; small caller edits in desktop
> **Depends on:** part 1: none, but not at the same time as pull request 1 of 303; part 2: part 1, 165 part 2, 273
> **ADR:** none (ADR-046, ADR-096, ADR-111, ADR-130 and ADR-136 keep their rules)
> **Declared paths:**
> - `engine/Carbon.Maps/Building/*.cs`, `engine/Carbon.Maps/Building/{Construction,Placement,Rooms,Structures}/**`
> - `engine/Carbon.Maps/Streaming/{ChunkWorld2D,WorldCollision,ChunkWorldWaterQueries}.cs` and one new file beside them for the collision with pieces
> - `server/Carbon.Application/World/Construction/**`
> - `tests/engine/Carbon.Maps.Tests/**`, `tests/server/Carbon.Host.Tests/**`
> - `docs/building.md` (names that moved, and one sentence for D5)
> - Caller edits only, part 1: `engine/Carbon.Maps/{Navigation,Settlements,Caverns,Worlds,Networking}/**`, `engine/Carbon.Maps/Streaming/{Stored,Changes}/**`, `engine/Carbon.Creatures/Spawning/**`, `engine/Carbon.Economy/Vendor/CraftingVenueRule.cs`, `server/Carbon.Application/World/{Farming,Fishing,Needs,Weather,Smelting,Storage,FastTravel,Replication,Defence}/**`, `desktop/Carbon.Desktop.Networking/World/{ConstructionSession,StationSession,MapMutationApplier}.cs`, the files under `desktop/` that ask the grid about roofs, light and the walls of a room or name `ConstructionEngine`, `tests/desktop/Carbon.Desktop.Tests/**`
> - Caller edits only, part 2: `server/Carbon.Application/World/AuthoritativeWorld*.cs`, the files under `server/Carbon.Application/World/` that name `ConstructionService` or `BuildingService`, `tests/architecture/Carbon.Architecture.Tests/WorldCompositionTests.cs` and `docs/adr/ADR-130*.md` (only to lower a number)

## Context

**`BuildingGrid` (981 lines)** holds the pieces, and beside them everything somebody ever wanted to know about them:

- the pieces by tile, their count and three kinds of revision; the shape of walls; the import of a chunk;
- roofs: the marks that forbid one, the cells with a support, a cache of 16,384 answers, the search;
- lights, camp fires and spike traps, each with its own index; the bridges beneath other pieces;
- the push of a circle or a box out of a piece, 140 lines that need nothing but `IsSolidAt`.

Placing, removing, breaking, a door, a furnace and an import each keep these indexes by hand, with a different list of calls. "An intact wall or door closes a room" is written twice here, again in `StationReach`, and in two places on the client. `IReadOnlyBuildingGrid` has one implementation; its `IsInLight` is never asked through it. The `ApplyDamage` with a tool tier is called by tests only: the tier of a blow is judged in `StructureBlowService`.

**`ConstructionEngine` (567 lines)** is the life of a site, the finishing of a piece, the ruin of a raid, three judgments, and six members that only pass on to `StructureMaintenance` and `PlacementValidator`.

- To put a piece up is to place a tile and to write its record, for each tile of the footprint, with the floor beneath; to take it away is the reverse. This stands in `CompleteSite`, `TryRestoreRuin` and `StructureMaintenance.RemoveStructure`. What a piece gives back at a fraction stands twice.
- "Which piece or site covers this tile, and may this actor reach and change it" is in `PlacementValidator`. `Confinement` and `StructureMaintenance` take the validator only for that.
- A footprint is four loose integers, walked with two nested loops in nearly twenty places in the engine and on the server.
- The client builds a whole engine with a permission table that stays empty, to call `ValidatePlacement`.

**`ConstructionService` (857 lines, 11 parameters)** is the only way to anything built. Fifteen classes take it. Three read only `Catalog`, two only `Permissions`, two only `IsOwnedBy`, and nine files call `ConstructionService.OwnerIdOf`, which passes on to `StructureOwners.OwnerIdOf`.

- It places, tears down, repairs, packs up, steps the jobs, builds and clears in creative mode, takes blows from players and monsters, rebuilds ruins, steps the doors, marks roofs and looks up items.
- What follows when a piece comes, changes or goes (chunk dirty, plots follow, tiles sent, bar cleared, chests and furnaces told) is written out about ten times, each a little different. `DamageStructure` and `DamageStructureFromMonster` are the same thirty lines behind different judgments.
- Four hooks (`Grounds`, `PlotGate`, `FootprintChanged`, `SetStructureLifecycleCallbacks`) are set after construction. A world that forgets one builds without a word.

**`BuildingService` (494 lines, 17 parameters)** answers the requests. One order, a drag of many and a kit from the hand each run the same checks in their own order. `PlaceFromHand` ignores two of its parameters. The uninstalled kind travels out through three methods and is thrown away. `CurrentBuilder` is a field set around a call so that a callback can read who built. `TryToggleDoor` fills by hand the message that `ConstructionFeed.Tile` fills.

One small fault belongs here. `StructureMaintenance` keeps the work done on taking a piece down by its tile, and forgets it only when that piece is removed. A wood wall that is nearly down and then upgraded to stone leaves its work to the stone wall, which falls after a moment.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, two pull requests** from two branches, `[exec/302]` part 1 the engine with its callers, part 2 the server. Each is complete by itself and the work of one session, whose first message names the part; without one, do the first that is not on master.
- **D2, the grid keeps the pieces and their changes.** `BuildingGrid` stays the one way to change a piece and the one place that tells its parts of a change, in one step that all changes and the import use. The parts are classes with one duty: the roofs (marks, supports, cache, search), the lights, and the index of fires and traps. The grid hands out a part; it does not repeat the part's questions. A caller writes `Buildings.Roofs.IsRoofedAt(x, y)`. The push out of a piece goes beside `WorldCollision`, its only production caller. `IReadOnlyBuildingGrid` and the `ApplyDamage` with a tool tier go; the assertion about the tier moves to a test of `StructureBlowService`.
- **D3, a footprint is a value.** Anchor, width and height, with its tiles, whether it covers one, and the distance to an actor. A readonly struct that is walked without allocating. Site, resolved piece, outcome and ruin carry it; the nested loops in the declared folders go. "Closes a room" is a member of `StructureTile`, asked by all who write it out today.
- **D4, the engine's parts**: what covers a tile and who may change it; whether a piece may be placed; the life of a site; putting a piece up and taking it away (tile, record, floor beneath and refund, one time each); taking down, repair and packing up; damage and the ruin of a raid. `ConstructionEngine` is gone or only composes them for a world and hands them out. The client takes the placement rule and nothing else.
- **D5, work on taking down belongs to the piece.** It ends when another piece stands on the tile. This is the one change of behaviour, in its own commit, with its test. Walking away does not end it, as today.
- **D6, the server's parts** in `World/Construction`: who builds (owner, tile, tool); placing an order; clearing and repairing on request; the step of the jobs; creative building; blows by players and monsters, with one way through the raid's grounds; the rebuilding of a ruin; the no-roof mark; the doors, including their step; **what follows a change of a piece**, one method for each event (came, changed, damaged, gone). The requests stay thin: lock, player, checks, one call, outcome. The three ways to place share their checks and keep the order in which each refuses. Names say the subject; none is called service unless it is one.
- **D7, who needs little takes little.** Who reads the catalog, the permission table or the records takes those, not the building. `OwnerIdOf` is asked of `StructureOwners`. With that the building is composed after the grounds, the plots and the chests, and its partners are constructor parameters, not hooks. No new cycle is needed for that: the blow on a piece, the strikes at props that use it, and the doors are needed only later and are composed after the building. The count of `Late<T>` does not grow (ADR-130 D2). The builder of a finished piece is an argument of the event, so `CurrentBuilder` goes.
- **D8, narrow constructors**: at most seven parameters, and no parameter object made only to get under the number.
- **D9, nothing else a player sees or a store holds changes**: the order of refusals, the order and content of messages in a tick, chunk revisions, entity ids of what drops, and rows. Where two of today's sequences differ in what is sent, the difference stays and is a named argument of the event.

## Tasks

1. Before any split, on the old code, add scenes to the scripted run (`tests/server/Carbon.Host.Tests/ScriptedRun/`, `WorldMessageStreamTests`), which already builds a little. Written down are messages, bags, ground stacks, plots, chunk revisions and the chunk rows of the tiles used.
   - Building: every refusal a request can give, for one order, for a drag and from the hand; a drag of 33 and a full queue; a frame left and taken up again; a frame whose piece changed its cost; work held by missing material, by a weak tool, by distance and by a body; an upgrade by a guest; a kit put up and packed up; a multi-tile piece over the corner of four chunks; a floor beneath a piece that is taken away.
   - The rest: a stocked chest and a lit furnace torn down; a sprinkler and a plot; a trap; a blow by the owner, a stranger, a walled-in player and a monster, up to the break; a raid with a chest, a locked ruin and its rebuilding; creative building and clearing of a piece and of a site; doors that open, stay open and are closed by hand; a restart with an open frame.
   Keep the text of the old code (`CARBON_TRANSCRIPT_OUT`) and compare after each commit. No scene upgrades a piece that is partly down: D5 has its own test.
2. In the engine, a recorded run over a grid with a fixed seed: some thousand changes of all kinds and imports, and after each hundred the answers for roof, light, solid, bridge, connectivity and revisions over the whole area.
3. Figures of the old code, three runs each: `WorldCollisionBenchmarks`; roof questions on a settlement with a full and with an empty cache; the import of a built-up chunk; time and bytes of a tick with 20 players at work on frames, repairs and taking down, and of one with 100 doors in reach. Allocation goes through `AllocationProbe`; the tick with builders at work stays as a test with the budget found. Code written only to take a time is not committed.
4. Part 1: D2, D3 and D4, one class per commit; then D5.
5. Part 2: D7 for those who need little, then D6 one class per commit, then the hooks of D7 and D8.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation.
- No packet, stored form, configuration or text changes. The recorder of chunk deltas hears of a change last, when the grid is finished, as today.
- A part of the grid that other threads read today stays safe to read from them; name the readers you found in the pull request.
- No allocation on the tick, in a roof question or in the collision in steady state.
- The world's lock is held where it is held today; say so where a class expects it.
- Neighbours: 278 draws roofs, and changes files that ask the grid about them: touch only the line with the question, and do not move the client's own search for rooms (`RoomFinder`). 165 part 2 owns the composition of `AuthoritativeWorld`: move and change only the lines that build the building, its partners and what takes it. 303 pull request 1 divides `WorldCollision` and takes the same push out of `BuildingGrid`: when it is on master first, the push is already gone and D2 asks nothing more of it. 286 split the raid and the furnace: use its rules (`SiegeRules`, `DefenceGrounds`), do not reopen them.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

Part 1 answers for the lines about the engine, part 2 for all.

- [ ] The scripted run and the grid run of tasks 1 and 2 are the same text before and after both parts; the pull requests show how that was compared.
- [ ] `git grep -nE "IReadOnlyBuildingGrid|ConstructionService\.OwnerIdOf|CurrentBuilder|SetStructureLifecycleCallbacks"` finds nothing in `engine/`, `server/`, `desktop/` and `tests/`.
- [ ] No class outside `World/Construction` takes a type of that folder only to read the catalog, the permission table or a record.
- [ ] No type touched under `engine/Carbon.Maps/Building` or `World/Construction` has more than 300 lines or a constructor with more than seven parameters; the exceptions are named with a reason (`ConstructionLedger` and enumerations may stay).
- [ ] A placed or removed piece writes its tile and record in one class; a refund is worked out in one method.
- [ ] The test of D5 fails on the old code: a wall partly taken down, upgraded, then taken down needs the whole work of the new wall.
- [ ] The figures of task 3 before and after are in the pull request; bytes are equal or lower and no time is more than 5% worse than the spread of the old runs.
- [ ] The numbers of ADR-130 are equal or lower, and the guard holds the new ones.
- [ ] Types and lines before and after, and what was not run, are in the pull request. No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New pieces, costs, reach or rights; who may press a door open; how roofs, walls and frames are drawn; the client's list of wall-like kinds; `ConstructionLedger` beyond the footprints of D3; `RoomDetector` and `BuildAuthority` beyond their callers; `ChestService`; the ports of `AuthoritativeWorld`. Faults you find: list them in the pull request, do not repair them.
