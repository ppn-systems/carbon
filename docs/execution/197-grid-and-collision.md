# 197 — One way into the building grid, and collision for circles only

> **Type:** refactor
> **Scope:** engine, server, tools
> **Depends on:** 157, 181, 192, 193. Pull request 2 changes one line in six files of the world of the server, so it lands before the second pull request of 164 starts, or after 168.
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `engine/Carbon.Maps/Building/**`
> - `engine/Carbon.Maps/Streaming/**`
> - `engine/Carbon.Maps/Settlements/**`
> - `engine/Carbon.Maps/Caverns/CavePortalMaterializer.cs`
> - `engine/Carbon.Maps/Caverns/CavernCryptChestMaterializer.cs`
> - `engine/Carbon.Maps/Caverns/CavernPocketPlan.cs`
> - `engine/Carbon.Maps/Caverns/CavernTileVariant.cs`
> - `engine/Carbon.Maps/Generators/CavernWorldGenerator.cs`
> - `engine/Carbon.Maps/Worlds/SkyhavenLayout.cs`
> - `engine/Carbon.Physics/**`
> - `engine/Carbon.Simulation/**`
> - `server/Carbon.Application/World/**`
> - `tools/benchmarks/**`
> - `tests/**`

## Context

Two classes of `engine/Carbon.Maps` do the same work several times. `Building/BuildingGrid.cs` (1,078 lines) has three methods that put a structure down: `TryPlaceStructure`, `ForcePlaceStructure` and `PlaceStructure`. They hold the same twenty lines. No program calls `TryPlaceStructure` or `ToggleDoor`, and `BuildingFoundation.ValidatePlacement` lives only for them. When the `structures.json` of the server does not know a kind, `BuildingGrid.CreateBlueprint` builds it from the file that was shipped with the program, so a village can hold a house with other numbers than the server says. The refund of a removed structure is counted in two loops (`ConstructionEngine.CompleteSite`, `StructureMaintenance.RemoveStructure`). `Streaming/WorldCollision.cs` (877 lines) answers for ground, cliffs, trees, walls and rays. It walks over the trunks near a point in three places and pushes a circle out of a shape in five. It also has a second path for boxes, and so have `MovementSystem`, `EntityCollisionSystem`, `EntitySeparation`, `CollisionDetector` and `IWorldPhysics2D`. No program makes a box collider: every collider in `server/`, `engine/` and `tools/` is a circle. The same push can be asked for with a terrain mask, without one, and with `canSwim`.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Delivery.** Every pull request named below is the work of one session on one branch. The first message of your session names your part; the other parts are out of scope for you, and so are their paths. The coordinator starts the next part when the one before is merged. Without a named part do the first one that is not on master yet.
- Two pull requests in a row: (1) the building grid and the generated structures, (2) the collision.
- One private method puts a structure down; `PlaceStructure(tile)` and `ForcePlaceStructure(kind)` call it. Its order is: wall mask, add and count (or replace), `_structureCells`, `_roofSupportCells`, `TrackSpecialStructures`, clear `_roofCache`, `TouchLayout`, `_revision`, `UpdateNeighborConnectivity`, and `_onStructureChanged` last.
- Deleted, because no program calls them: `TryPlaceStructure`, `ToggleDoor`, `BuildingFoundation.GetRequiredAffordance`, both `BuildingFoundation.ValidatePlacement`, `PlacementValidationOutcome`, and the overloads that only tests use: `TryDamagePropAt` with 4 and 5 arguments, `TrySetPropStateAt` with 6, `ProcessPropRespawns(ulong)`, `ChunkDelta.SetPropState` with 3 and 4. `GetAffordance` and `IsFarmland` stay. About 59 test lines change to the member the game calls. Take what prompt 181 has already removed as done.
- A generated structure comes only from the catalog of its world. `CreateBlueprint`, `s_embeddedCatalog`, the constructor of `BuildingGrid` without arguments and the nullable catalog go. `VillageMaterializer`, `CavePortalMaterializer`, `CavernCryptChestMaterializer`, `SkyhavenLayout` and `VillageBuildingCatalog.Parse` get the catalog handed in. Prompt 192 already refuses a catalog without a kind that the generators need.
- The picture of a cavern tile is chosen by one formula, `SpatialHash.Hash32(seed, x, y, 0xCA7E41UL) & 0xFF`, that stands three times in `CavernWorldGenerator` and once in `CavernPocketPlan`. Pull request 1 moves it into `CavernTileVariant.Of(seed, x, y)` (new, in `Caverns`), which all four places call; `CavernFingerprintTests` of prompt 208 stays green.
- `MaterialCost.Refund(float share)` gives `(int)MathF.Floor(Quantity * share)`. Both loops use it and hand out only an amount above zero. `ChunkWorldPropMutator` always gets regrowth rules; its branches for missing rules go.
- The path for boxes goes: `ColliderKind.Aabb`, `Collider2D.Box` and `CreateAabb`, `Collider2DMath`, `ResolveAabbCollision` of `IWorldPhysics2D` and of every class that has it, the box branches of `MovementSystem`, `EntityCollisionSystem` and `WorldSimulation`, `EntitySeparation.ResolveAabbOverlap`, `ResolveCircleAabbOverlap`, `ResolveStaticAabb`, `ResolveStaticAabbVsCircle`, and `CollisionDetector.TestAabbAabb` and `TestCircleAabb`. `Aabb2D` stays, 16 product files use it. `ColliderKind.None` stays.
- `Collider2D` loses its third parameter. The six server files that make a collider (`SettlementNpcSpawner`, `AuthoritativeWorld`, `CreativeModeService`, `GroundLootService`, `PetService`, `ProjectileService`) and `WorldTickBenchmarks` change one line each.
- One way to ask for a push: `ResolveCircleCollision` with the terrain mask. The forms without a mask or with `canSwim`, the default body in `IWorldPhysics2D`, and `ResolveEntityCollision` (35 test lines) go.
- `WorldCollision` keeps only the order: ground, cliffs, trees, buildings, clean-up of the result. The work goes to `GroundCollision` (water and solid ground), `CliffCollision` (cut corners, lips, height of the surface), `PropCollision` (one walk over the trunks near a point, margin 48) and `WorldRay` (up to 512 steps, then trees), all in `engine/Carbon.Maps/Streaming`.
- One method in `engine/Carbon.Physics/Separation` pushes a circle out of a shape: along the difference, or along a given direction when the squared distance is 0.0001 or less. The caller gives the direction it uses today: (0,-1) for a tile and for the band in the south, (1,0) for a trunk, the diagonal for a cut corner, and the one of the lip. No new project reference is needed.
- Results are equal to the last bit, because the client predicts with the code the server runs. Same loops (row, then column), same order, the position changes in place, nothing is allocated.
- The stored format, `GeneratorVersion` and every packet stay. The two faults of stored chunks (an emptied crypt chest, the maximum of a prop) are repaired by prompt 181; keep its tests green.

## Tasks

1. Pull request 1, tests first on the old code: `BuildingGridTests` (a run from a seed that places, replaces, damages and removes structures and records every answer and every callback), `PlacedStructureFingerprintTests` (one number over the structures of villages, cave entrances and Skyhaven), and one stored chunk with every section in `StoredFormatTests`.
2. One way to place, then the deletions, then the catalog of the world, then the refund, one commit each.
3. Pull request 2, record first on the old code: `WorldCollisionTests` with positions, radii, masks and rays from a seed over a generated world with buildings, compared bit by bit; an allocation test; the numbers of `WorldCollisionBenchmarks`.
4. Delete the path for boxes and the forms without a mask.
5. Split `WorldCollision` into the four classes and write the push once. Show the numbers of the benchmark before and after.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Grid: `BuildingSystemTests`, `StructureCatalogTests`, `StoredStructureTests`, `StoredFormatTests`, `ChunkDeltaAndDeterminismTests`, `ChunkDeltaLoadTests`, `DeltaSyncAndDeterminismTests`, `ConstructionPhase1BuildTests` to `ConstructionPhase3BuildTests`, `ConstructionLifecycleTests`, `PropRegrowthTests`, `VillageGenerationTests`, `VillageBuildingFingerprintTests`, `CavernGenerationTests`, `CavernFingerprintTests`, `SkyhavenWorldTests`, `CryptChestRefillTests`, `GenerationPipelineTests.Generate_WorldFingerprint_IsStable`, `GenerationAllocationTests`. Collision: `CliffCollisionAlignmentTests`, `WorldSimulationTests`, `SeparationAgainstWallsTests`, `EntitySeparationTests`, `TileObstacleGridTests`, `PredictionModuleTests`, `BoatPredictionTests`, `TileWalkabilityGridTests`, `LandmarkCollisionTests`, `WaterHabitatTests`, `MmorpgWorldGenV12Tests`, `PropDomainTests`, `SwimmingTests`, `ProjectileServiceTests`, `CombatServiceTests`. `BuildingGridTests`, `PlacedStructureFingerprintTests` and `WorldCollisionTests` do not exist today and are written first.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: The version of the stored format, `GeneratorVersion`, packets, the cavern classes of prompt 208 (`CavernLayout`, `CavernFloor`, `GrandHallSites`), `ChunkDeltaCodec` and `ChunkDeltaPacketMapper`. In `server/` only the one line per file that makes a collider.
- Beside this prompt may run: All others of this list and 165 to 180, but not 181 and 193. Pull request 2 not beside the second and third pull request of 164, nor 165 and 168.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/engine/Carbon.Maps.Tests/Carbon.Maps.Tests.csproj -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
