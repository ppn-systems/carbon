# 332 — The ground, in parts

> **Type:** refactor
> **Scope:** engine; caller edits in server, desktop and tools
> **Depends on:** part 1: none; part 2: part 1 and 327 pull request 1 (both change `World/Construction`); part 3: part 2. 202 parts 3 and 4 may run at the same time
> **ADR:** none (ADR-001, ADR-049, ADR-111, ADR-133 and ADR-144 keep their rules)
> **Declared paths:**
> - Part 1: `engine/Carbon.Maps/Caverns/{CavernFloor,CavernChamber,CavernTunnel,CavernPocketPlan}.cs` and new files beside them, `engine/Carbon.Maps/Landmarks/Planners/VillagePlanner.cs`, `engine/Carbon.Maps/Landmarks/Villages/**`, `engine/Carbon.Maps/Data/**`, `engine/Carbon.Maps/Streaming/ChunkStreamer.cs`
> - Part 2: `engine/Carbon.Maps/Building/*.cs`, `engine/Carbon.Maps/Building/{Construction,Structures}/**`, `engine/Carbon.Maps/Streaming/{ChunkWorld2D,ChunkDeltaRecorder}.cs`, `engine/Carbon.Maps/Streaming/Changes/BuildingChanges.cs`, `engine/Carbon.Maps/Data/MapTile.cs`
> - Part 3: `engine/Carbon.Maps/Streaming/*.cs`, `engine/Carbon.Maps/Streaming/PropEditing/**`, `engine/Carbon.Maps/Navigation/TileWalkabilityGrid.cs`
> - All: `tests/engine/Carbon.Maps.Tests/**`, one new file in `tools/benchmarks/Carbon.Benchmarks/` and its row in `tools/benchmarks/README.md`, `docs/building.md`, `docs/villages-and-traders.md`, `docs/adr/ADR-011*.md` (names that moved; an ADR gets one dated line)
> - Caller edits only: the files under `engine/`, `server/`, `desktop/`, `tools/` and `tests/` that name a member D3 to D8 move

## Context

**`ChunkWorld2D` (540 lines)** is the world the server owns and the client predicts on. 302 and 303 took the pieces, the push and the ray out of it. What is left is a wall of names: 31 of its public members only pass a call on, to the streamer, the props, the water, the collision and the ray. Its own work is small: reading a tile, streaming around a place, importing a delta, and a list of chunks the server has told of, which only the client writes and reads.

- **The parts know the whole that makes them.** `GroundCollision`, `CliffLipCollision`, `TrunkCollision`, `CliffSurface`, `WorldRaycast`, both barriers, `DeckRule`, `ChunkWorldWaterQueries` and `TileWalkabilityGrid` each take the world, and the world makes them in its constructor. Each needs a tile, a deck, a solid prop or a piece. A test of the walkability needs a generator, a streamer and a delta store.
- **Five classes edit or read props** (`PropLookup`, `PropStrikes`, `PropStateReceiver`, `TreeTending`, `PropRegrowth`). "Under the lock, get the chunk of the tile and find its prop", with the same comment about recycling, stands five times.

**`Chunk2D` (361 lines)** is ground, points of interest, the arithmetic of coordinates, and an index over its props: a list, a second list of the solid ones, their circles, two masks and a table by tile.

- The index is kept by three methods with rules of their own: `AddProp`, `RebuildSolidPropMask`, and the clearing that stands in `Reset` and in `ClearProps`.
- `SolidProps` copies every solid prop whole, on each load and each blow. Nothing but one test reads it. `ClearProps` is called by tests only.
- `KeeperHint` is a field of `ChunkStreamer` that lies in the chunk.

**`BuildingGrid` (415 lines)** keeps the pieces, changes them and imports a chunk. Its parts take the grid that makes them, only to read a piece. The second constructor calls the first and makes the wall joints twice. A door and a furnace are opened by the same twenty lines.

**`ConstructionLedger` (395 lines)** is two books, the sites with the tiles they reserve and the records of finished pieces with an index by owner. They share a count per chunk. Putting a site and reserving its tiles stands three times, the search among an owner's anchors twice. `QuestHeadStart`, `PlotReaping` and `StructureCompletion` need only the records, `FrameLimit` only the sites.

**`CavernFloor` (444 lines)** is the grid of a pocket and the four steps that make it; carving alone has 160 lines. **`VillagePlanner` (367 lines)** chooses among layouts, lists places along streets (once for horizontal and once for vertical streets, the same code turned) and judges a place.

**Rules that stand twice:**

- A piece takes the prop beneath it: `ChunkDeltaRecorder.OnStructureChanged` and `BuildingChanges.ApplyTo`.
- A piece or a site holds a tree back: `TreeTending` and `PropRegrowth`.
- Rock is solid and not water: `SightBarrier`, `Confinement` and, on the server, `TileReach`.
- Whether a chunk holds pieces, asked as four cells: `BuildingGrid.ApplyChunkStructures` and, on the client, `ChunkGeometryBaker`.
- Chunk and local tile of a world tile, four lines each time: 15 times in `Streaming`.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, three pull requests** from three branches, `[exec/332]` part 1 (D3, D4), part 2 (D5, D6) and part 3 (D7, D8). Each is complete by itself and the work of one session, whose first message names the part; without one, do the first that is not on master. D9 holds for all.
- **D2, nothing changes**: no generated tile, prop, piece or name, no answer, no order of callbacks, no delta, revision, packet or `GeneratorVersion`. The numbers in the tests are the judge. Do not reorder a floating-point expression, a draw or a hash.
- **D3, a chunk is ground, places and props.** The props with their index are a class of their own, `chunk.Props`, which reads as a list as today and is changed by its own methods. One rule says what a prop adds to the index, whether it is added or the index is built again; readers without a lock never see a mask emptied for a moment. `SolidProps` and `ClearProps` go, and the hint goes to the streamer. The coordinate arithmetic stays with `Chunk2D`, because the size is its. It is written as a shift and a mask, with a table test around zero and on far negative tiles. Chunk and local tile become one small value.
- **D4, the makers of a pocket and of a village.** `CavernFloor` keeps the grids, their return to the pool and the questions about them. A chamber and a tunnel each say whether they open a tile. Carving, smoothing the walls with closing what cannot be reached, and the heights are separate steps, called in one place in today's order. For the village: the planner keeps the choice among layouts and the order of buildings; the places along streets with their score are one class, written once for both directions; the judgment of a place is another. Candidates keep their index, which breaks ties and feeds the noise.
- **D5, the pieces and their changes.** The store of pieces (by tile, count, cells) is a class that `BuildingGrid`, the joints, the roofs and the decks read; no part takes the grid. The grid stays the one way to change a piece, with one constructor and one step for every change. What a repair or an opening makes of a piece is said by `StructureTile`, as damage is today. Taking over a chunk's pieces, marks, sites and records from a delta is one class, which only `ImportDelta` calls. Whether a chunk holds pieces is one question, asked by engine and client.
- **D6, two books.** Sites with their reservations, and records with the owner's anchors, each with its own count per chunk. The world hands out both, `Construction` and `ConstructionLedger` go, and who needs one takes one. The rule about the prop beneath a piece and the rule of rock (on `MapTile`, beside `IsDryGround`) stand once.
- **D7, the parts of the world take what they read.** A class for the ground reads a tile, from the loaded chunk or else the generator, without loading anything. The water, the surface, the walkability, the collision and the ray take it with the pieces, the decks and the solid props, never the world. A ray's barrier stays a value type; if it grows, let it hold one reference to its class rather than five.
- **D8, the world hands out its parts and does not repeat their questions**, as `Buildings.Roofs` does since 302: ground, chunks, props, water, physics, walkability. The class for physics implements `IWorldPhysics2D` and is what the simulation and the fights are given; the world implements it no longer. A member stays on `ChunkWorld2D` only if it needs two parts: streaming around a place, releasing a stream, importing a delta, the spawn. `Deltas` and `TryGetDelta` stay too, because 202 changes chests and furnaces through them. Asking whether a tile is a bridge goes to the decks. The two ways to read a tile get names that say which one loads a chunk. The list of chunks the server has told of becomes a small class with its own lock. The edits of props share one way to the prop of a tile under the chunk lock, and one rule for what holds a tree back.
- **D9, narrow constructors**: at most seven parameters, none of them made only to get under the number, and no optional hook that a world could forget.

## Tasks

1. Before each part, run what holds it on the old code, and add what is missing. What exists:
   - generation: `GenerationPipelineTests.Generate_WorldFingerprint_IsStable`, `VillageGenerationTests.Plan_GoldenFingerprint_IsStable`, `VillagePlacementPinTests`, `PlacedStructureFingerprintTests`, `CavernFingerprintTests`, `VillageBuildingFingerprintTests`, `VillageFurniturePlacerFingerprintTests`;
   - pieces: `BuildingGridTests.SeededRun_AnswersAndCallbacks_AreStable`, `GridAnswerRunTests`;
   - bodies and rays: `WorldCollisionRecordedRunTests`, `DeckStepTests`;
   - threads and allocation: `ChunkEditRaceTests`, `ChunkStreamingAllocationTests`.
2. Part 1, on the old code: a fingerprint of whole village plans (streets, plots with turns, door paths) for seeds 1, 2, 777 and 1337, with all four styles and at least one site whose first layout was not kept; and one of the index of a chunk after a seeded run of adding, changing, removing and reusing the chunk. Then D3, D4, one class per commit.
3. Part 2, on the old code: a seeded run over sites and records (put, change, remove, import over a chunk border, owners that change), with callbacks and all answers after each step. Then D5, D6.
4. Part 3, on the old code:
   - a fingerprint of `TileWalkabilityGrid` over the five worlds of `WorldCollisionRecordedRunTests`: walkability, cost, height, the way to all eight neighbours, for the four masks there, and 200 paths of `GridPathfinder`. `GridPathfinderFingerprintTests` uses grids of its own and does not hold this;
   - a seeded run over props: struck, felled, planted, grown, held back by a piece, a site and a watcher, told by the server, a piece put on a prop, the chunk evicted and loaded again; written down are answers, order and the stored bytes of the deltas.
   Then D7, D8: first the parts, then one commit per part handed out, each with all its callers.
5. Figures on the old and the new code, three runs each, by part: `*ChunkGeneration*` and `*ChunkStreaming*` (1 and 3), `*WorldCollision*` and `*WorldTick*` (2 and 3), and a new benchmark, committed with the first part, that finds a path in the open, through a village and to a goal that cannot be reached.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation.
- The chunk lock is taken where it is taken today, and a chunk is looked up under it before an edit. Reads of loaded chunks stay without a lock. Background builds never take it (ADR-045 D9). Say where a class expects a lock.
- `GetTileAtWorld` loads a chunk and `PeekTileAtWorld` does not. `WorldBossService` (206 moves the call into a class of its own) and `ArrivalSpot` call the first only for that effect: a mix-up compiles and changes the world.
- 0 bytes on a push, a ray, a path and a tick in steady state. No call through an interface or a delegate is added per tile.
- Neighbours: leave `Building/{Storage,Furnaces}`, `Streaming/Stored` and the bodies of `World/{Storage,Smelting}` to 202. Open branches change callers such as `AuthoritativeWorld.cs`, `CharacterParts.cs`, `MonsterSpawnService.cs`, `PropHarvestCommandService.cs` and `WorldBossService.cs`: change only the line with the question. Merge master before the last commit and search again for old names.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

Each part answers for its decisions.

- [ ] Every number named in task 1 and recorded in tasks 2 to 4 is the same before and after; the pull request says on which commit it was recorded.
- [ ] No type that was split, and none it was split into, has more than 250 lines or more than seven constructor parameters.
- [ ] Part 1: `git grep -nE "\bSolidProps\b|ClearProps|KeeperHint" -- '*.cs'` finds nothing.
- [ ] Part 2: `git grep -nw ConstructionLedger -- '*.cs'` finds nothing, and no class under `engine/Carbon.Maps/Building` is made by the grid and takes the grid.
- [ ] Part 3: in `engine/Carbon.Maps/{Streaming,Navigation}` no class made by `ChunkWorld2D` takes it, and apart from `Deltas` and `TryGetDelta` no public method of `ChunkWorld2D` only passes a call on.
- [ ] Each rule of "Rules that stand twice" is found in one place; the pull request names it.
- [ ] The figures of task 5 are in the pull request; no time is worse than before by more than the spread of the old runs, and bytes are equal or lower.
- [ ] The pull request shows types and lines before and after, and what was not run. No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run -c Release --project tools/benchmarks/Carbon.Benchmarks -- --filter '*WorldCollision*' '*WorldTick*' '*Chunk*' '*Path*'
tools/ci/verify.sh --merge-master
```

## Out of scope

- `ChunkDelta` and its stored form, `GridPathfinder`, `PointOfInterestResolver`, `RoomDetector`, the look of anything. A sweep over the many places that turn a position into a tile.
- Three known doubts. `StationReach` asks for walls and doors, not for rock, cliffs or props. A body whose centre lies in a closed tile is pushed north; the recorded run holds it. A step off a deck ignores the height of the bank, two steps and diagonals included: that is the rule (`DeckStepTests`), not a fault. Leave all three. Other faults you find: list them in the pull request, do not repair them.
