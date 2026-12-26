# 339 — The last large classes

> **Type:** refactor
> **Scope:** server, graphics, desktop
> **Depends on:** none. The three pull requests do not wait for each other. Neighbours are named under Constraints
> **ADR:** none (ADR-111 and ADR-130 keep their rules)
> **Declared paths, pull request 1 (a body's needs, an operator's hand):**
> - `server/Carbon.Application/World/{Needs,Admin}/**`
> - `server/Carbon.Application/World/Death/{SurvivalRequests,PlayerRevival}.cs`, `server/Carbon.Application/World/Players/{PlayerRecovery,LingerDetach,PlayerMovementStep}.cs`
> - `docs/survival-needs.md` (the class it names)
> - Caller edits only: `server/Carbon.Application/World/Hosting/**`, `server/Carbon.Application/World/AuthoritativeWorld.cs`, and the other users of `SurvivalService` (consumables, rousing, bouts, hazards, blow reactions, death, departure)
>
> **Declared paths, pull request 2 (what is saved, where one may travel):**
> - `server/Carbon.Application/World/{Persistence,FastTravel}/**`
> - `server/Carbon.Application/World/Players/{PlayerState,BagLocks}.cs`
> - Caller edits only: `server/Carbon.Application/World/Hosting/**`, `server/Carbon.Application/World/{AuthoritativeWorld,WorldDirectory}.cs`, and the other users of `CharacterPersistenceService` and `FastTravelService`
>
> **Declared paths, pull request 3 (what a shader was last told):**
> - `graphics/Carbon.Graphics.OpenGL/{Shaders,Abstractions}/**`
> - `graphics/Carbon.Graphics.Batching/Sprites/SpriteBatch.cs`, `graphics/Carbon.Graphics.Batching/Geometry/GeometryBatch.cs`, `graphics/Carbon.Graphics.Batching/Shaders/BuiltinShaders.cs`
> - `desktop/Carbon.Desktop.Rendering/PostProcessing/{WorldPostPipeline,ColorGrade}.cs` and new files beside them
> - Caller edits only: `desktop/Carbon.Desktop.Rendering/World/Terrain/TerrainPass.cs` (its remembered matrix)
>
> **Tests:** 1 and 2: `tests/server/Carbon.Host.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/**`; 3: `tests/graphics/**`, `tests/desktop/Carbon.Desktop.Tests/**`

## Context

About 90 C# files of `server/`, `engine/`, `desktop/`, `graphics/` and `tools/` have more than 350 lines. Most belong to an open branch or to another prompt. Of the rest, five hold several duties:

- **`World/Needs/SurvivalService.cs`** (421 lines, 21 constructor parameters): rest (sit, sleep, wake, a bed that is gone), meals (start, the reserved slot, finished, stopped), food that spoils, the damage and the death of the starving, the preparation of the needs step, and what a blow interrupts. `LingerDetach` repeats how a meal is stopped.
- **`World/Admin/WorldAdminCombatService.cs`** (491, 18 parameters): summon, kill, heal, feed, status effects, god mode, game mode, revoke. Killing one monster stands twice word for word, killing one player three times, "find the target, refuse a war fighter" six times. "Where the actor stands, or the spawn" stands here twice, in `WorldSelectorEvaluator` and in `WorldAdminService`. `WorldAdminService` (229, 15 parameters) is a queue, a search for landmarks, a reader of the world and one `switch` over all kinds. `WorldAdminInventoryService` (347, 10 parameters) serves the bag and also gold, diamonds, power and level. `IAdminTargets` has one implementation and no double.
- **`World/Persistence/CharacterPersistenceService.cs`** (441, about 20 users): reads a stored record back, builds a record, queues the changed and the travelling ones, keeps who is held or owed, and keeps who traded. "Held here or owed elsewhere" is put together again by `PlayerDeathService`, `TravelRules` and `BagLocks`. `HasTraded` has no caller.
- **`World/FastTravel/FastTravelService.cs`** (366, 13 parameters): recalls home, names of waystones, the places of a world, who may use a station. `AuthoritativeWorld` passes eight members on to it: five to be an `IWaystoneWorldEndpoint`, and three more (`TryGetOwnerId`, `HomeOf`, `TryValidateStructureAccess`).
- **`PostProcessing/WorldPostPipeline.cs`** (422): the shader's text, 12 uniform locations with 12 remembered values and 12 copies of "send only what changed", the render targets, the order of the pass. The same rule stands again in `SpriteBatch`, `GeometryBatch` and `TerrainPass`. GL keeps a uniform per program, so the program is the one to remember it.

**Looked at, and they stay.** One duty, however long: `VillageChestLootRoller` (405; most of it is pools, and drop rates never leave the server), `ConstructionLedger`, `BuildingGrid`, `CropArt`, `PavingBaker`, `DyingMonsterPresenter`, `CombatEventSink`, `WorldSaveService`, the catalogs, `Bot` of the load bots. `SpriteBatch` (362) and `GeometryBatch` (521) lose the remembered matrix and nothing else. Below the measure: `GuildVaultWorldService` (280, one held commit), `CaptureWindowSamples` (286), every file of the balance simulation. Owned by other prompts: `CachedRememberTokenStore` (prompt 328), `ActionSession` and `ZoneWorldSession` (326), `CombatFeedbackTracker` and `PixelShapes` (317, 325).

Recorded runs that exist: `WorldMessageStreamTests` writes everything a world sends and stores to the file named in `CARBON_TRANSCRIPT_OUT`; it holds meals, rest, spoilage, starvation and most kinds of admin action, but not the revoking of privileges. `RecordedFrameTests` holds the vertices and draws of both batches; `RecordingGl` records GL calls.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Names may change where the code has a better word; duties may not. Parameters in brackets are what a part needs; a part that needs less takes less.

**Pull request 1**

- **D1, the needs in parts**, in `World/Needs`:
  - `PlayerRest` (simulation, needs, status effects, vehicles, home, deeds, whether this is an arena): lie down, sit, wake, a bed that is gone. The fresh start after a death (meal stopped, awake, needs reset) is asked of meals, rest and needs by `PlayerRevival`. The world's lock and the search for the player move to `SurvivalRequests`.
  - `PlayerMeals` (simulation, needs): start, stop with a reason, stop when the reserved food left its slot. `LingerDetach` asks it.
  - `EatenMeal`: what a finished meal gives. The bonus of a kitchen is a class of its own (chunk world, simulation, tile size), and the poisoning by a bad meal stays a step of `SurvivalEvents`: with either of them it has more than seven parameters.
  - `FoodSpoilage` (players, needs, replicator, characters).
  - `Starvation`: the damage and the end of the starving, a defeat in a bout or a death. It is built where death and bouts exist, so the tick step no longer hands them in.
  - `NeedsActivity`: what a player does now, told to the needs step. `PlayerRecovery` calls rest, activity, poison, comfort and meal in today's order, and only for an entity that has needs.
  - `BlowInterruption`: a blow stops the meal and the fishing line and wakes the sleeper.
- **D2, one reader of the needs' events.** `SurvivalEvents` reads the five buffers in today's order (meals, interruptions, changes, damage, kills), hands each to its part and **clears all five after the last one**. A kill can publish an interruption while the buffers are read; cleared earlier, it would stop a meal begun in the next tick. A test holds this.
- **D3, the operator's acts in parts**, in `World/Admin`: `AdminSummons`; `AdminKills` over one `AdminSlayer` that knows how one monster and one player are killed; `AdminVitals` (heal, feed); `AdminStatusEffects`; `AdminPrivileges` (god mode, game mode, revoke); `AdminBag` (give, clear); `AdminGear` (repair, enchant; with the bag it would need eight parameters); `AdminGrants` (gold, diamonds, power, level). `AdminTargets` answers who is meant, where the act starts, and whether a war fighter refuses it. `IAdminTargets` goes.
- **D4, each part names the kinds it runs**, as `IWorldCommandHandler` does with `Kinds` and `Run`. A table built in the composition replaces the `switch`, and a kind with no owner or with two fails there, with a test. `WorldAdminService` keeps the queue; the search for landmarks, still outside the lock and the owner of its kind in the table, and the reads of a player's context and the environment are two classes.
- **D5, differences that look like copies stay.** Feeding does not end a bout. A status effect refuses the dead and an unknown effect before it ends a bout. Revoking refuses nobody and ends no duel (ADR-137). The limit and the order of a selector stay.

**Pull request 2**

- **D6, the saves in parts**, in `World/Persistence`:
  - `StoredCharacter`: from a stored record to a bag and a progression; no state.
  - `CharacterRecords`: from a player to a record.
  - `CharacterSaveHolds` (the ledger of writes): hold, release, owe, settle, and the one answer "held here or owed elsewhere" for the three places that build it. The ledger knows an owner by its object, so there is exactly one per world and it is the object the ledger is given everywhere.
  - `CharacterExchanges`: who traded, with whom, and which of them are being saved.
  - `CharacterSaveQueue` (records, holds, exchanges, simulation, writes, time): leaving, collecting a batch, releasing, putting back, patching and discarding what waits.
- **D7, being changed is the player's own state.** `MarkDirty` only sets flags of `PlayerState` and becomes its method; who marks a player no longer knows the queue. `HasTraded` goes.
- **D8, what the queue promises stays**: a failed batch puts its exchanges back, a discarded record does not return, a release compares the object and not its value, a patched record gets a later stamp, and both sides of a trade are in one batch. Each has a test before the split; write the ones that are missing.
- **D9, travel in parts**, in `World/FastTravel`: `HomeRecalls` (queue, change, send after the lock, the scroll given back), `WaystoneNames` (rename and its rules, the name at a place), `TravelPlaces` (a player's home, home bed, waystones, arrival, biome), `StationAccess` (who may use a station, and whose it is). `TravelPlaces` is the `IWaystoneWorldEndpoint` and asks `WaystoneNames` for the name; `AuthoritativeWorld` drops the interface and the eight members, their callers (`WorldFastTravelRouter`, `WaystoneLists`, `WorldTransfers`) take the parts from the world's `Features`, and `WorldInterfaces` in `WorldCompositionTests` goes from 11 to 10.

**Pull request 3**

- **D10, the program remembers.** `Shader.SetUniform` skips a value equal to the last one it sent to that location; the first is always sent, a zero too. One small class in `Shaders/` keeps the values, without boxing and without allocation after the first send. `WorldPostPipeline`, both batches and `TerrainPass` drop their fields and their comparisons. Nobody else may send a uniform past `Shader`; if someone does, send through it.
- **D11, the pass in parts**, in `PostProcessing`: `CompositeShader` (text, locations, inputs), `PostTargets` (scene, graded picture, light map; made and resized), `WorldPostPipeline` (the order, ADR-041 and ADR-051). The three luma weights stand once for `ColorGrade` and the pipeline.
- **D12, `IShader` goes**: it has one implementation.

**All**

- **D13, nothing a player sees, an operator reads or a store holds changes**: packets, their order in a tick, random draws, rows, answers and pixels.

## Tasks

1. Pull request 1, on the old code: fill what the recorded run lacks. An operator revokes privileges in a duel; kills by name, by selector and all monsters; summons with and without a body in the world; gives an effect to a dead player and one that does not exist; acts on a fighter of a guild war. A meal ends in a kitchen and outside, stops because its food was moved, by a blow, and by a lost connection; a bed breaks under a sleeper; a player starves in a bout and outside. Keep the transcript. Then D1 and D2, then D3 to D5, each part its own commit that deletes the old code.
2. Pull request 2, on the old code: the tests of D8, and a transcript with a trade during a failed save, a guild vault hold during a death, a recall home with a full bag, a refused name of a waystone, and a stranger at a station. Then D6 and D7, then D9.
3. Pull request 3, on the old code: a recorded list of the GL calls of the post pass (uniforms with values, targets bound and their sizes, viewport, clears, draws, blits) over frames with the same and with another viewport, pixel scale 1 and above, with and without lights, and a resize. Then D10 with table tests of `Shader` (each type: first, same, other, back again; two locations; two programs), then D11 and D12. `FireLightTests` reads the shader's text, once from the source file by path: let both places ask the property.
4. Measure before and after, on the same machine and in one session: `TickTimingReport` for 1 and 2, and the allocation tests of the layer for all. No benchmark covers a frame: for 3 count the GL calls of the recorded frames and time `Shader.SetUniform` for a changed and an unchanged matrix, with a throwaway loop that is not committed.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- At most seven constructor parameters, and no bag of dependencies to get below it. No new `Late<T>`; the counts of ADR-130 only shrink.
- No allocation on the tick or in a frame in steady state, and neither gets slower.
- The world's lock is held where it is held today and there is no new one; a method that expects it ends in `Locked` or says so.
- Neighbours: 202, 321 and 323 change the composition and `AuthoritativeWorld`; 328 and 336 change `WorldPersistenceFlusher` and its neighbours in `World/Persistence`; 335 gives `FastTravelService` the common rule of reach, which belongs in `StationAccess`; 338 changes `TerrainPass`. Where one has landed, start from it; where not, change only your lines. Merge master before the last commit and search again for the old names.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

Each pull request answers for its own decisions.

- [ ] No type that was split, and none it was split into, has more than 250 lines or more than seven constructor parameters.
- [ ] The recorded run of its task is the same before and after; the pull request names the commit it was recorded on. For 3 the only allowed difference is a uniform that is not sent again with the same value.
- [ ] 1: `git grep -nwE "SurvivalService|WorldAdminCombatService|WorldAdminInventoryService|IAdminTargets" -- '*.cs'` finds nothing, and a kind of admin action without an owner fails a test.
- [ ] 2: `git grep -nwE "CharacterPersistenceService|FastTravelService|HasTraded" -- '*.cs'` finds nothing, and `WorldInterfaces` is 10.
- [ ] 3: `git grep -nE "_lastViewProj|_lastUploadedViewProj|\bIShader\b" -- '*.cs'` finds nothing, and `RecordedFrameTests` passes with unchanged files.
- [ ] The figures of task 4 are in the pull request; no time is worse by more than the spread of the old runs, and bytes are equal or lower.
- [ ] The pull request shows types and lines before and after, and what was not run. No existing assertion got weaker.

## Verification

```bash
# 1 and 2
CARBON_TRANSCRIPT_OUT=/tmp/after.txt dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~WorldMessageStreamTests"
CARBON_TICK_TIMING=1 dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~TickTimingReport"
dotnet test tests/Carbon.Host.Tests.slnx -c Release
# 3
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
# all
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The classes listed as staying or owned elsewhere, `PlayerDeathService` beyond its calls, new admin commands, other rules of hunger, rest, saving or travel, the look of the picture. Faults you find: list them in the pull request, do not repair them.
