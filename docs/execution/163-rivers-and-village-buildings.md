# 163 — Rivers and village buildings in parts with one job each, same world

> **Type:** refactor
> **Scope:** `engine`
> **Depends on:** none
> **ADR:** none (ADR-072 D1 gets the new type name)
> **Declared paths:**
> - `engine/Carbon.Maps/Hydrology/Rivers/**`
> - `engine/Carbon.Maps/Hydrology/AbyssLairs.cs`
> - `engine/Carbon.Maps/Settlements/Buildings/**`
> - `engine/Carbon.Maps/Settlements/VillageMaterializer.cs`
> - `engine/Carbon.Maps/Generators/Stages/LandmarkStage.cs`
> - `engine/Carbon.Maps/Landmarks/PointOfInterestResolver.cs`
> - `engine/Carbon.Maps/Caverns/CaveEntranceResolver.cs`
> - `engine/Carbon.Primitives/Math/DeterministicMath.cs`
> - `docs/adr/ADR-072*`
> - `tests/engine/Carbon.Maps.Tests/RiverNetworkFingerprintTests.cs`
> - `tests/engine/Carbon.Maps.Tests/VillageBuildingFingerprintTests.cs`
> - `tests/engine/Carbon.Maps.Tests/HydrologyCacheTests.cs`
> - `tests/engine/Carbon.Primitives.Tests/DeterministicMathTests.cs`

## Context

`RiverNetwork` (839 lines in three partial files) traces rivers, stamps lakes, caches regions, builds them in the background and answers questions; its thread rules and its geometry are mixed. `VillageBuildingBuilder` (841 lines in three partial files) draws walls, divides rooms and places furniture on the same cells. `FloorDiv` is written six times, once through `double`. The world must not change by a single tile: old worlds need not load, but the golden fingerprints protect what was balanced and looked at.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Two fingerprint tests first, in new files. Rivers: distance, depth and coast distance on a lattice for three seeds, asked once in order, once in reverse and once after Prewarm. Buildings: house, smithy and store, normal and compact, for 300 seeds, with rotation, place of the NPC and number of rooms.
- RiverNetwork (three partial files, 839 lines) stays the type that answers, with its public members unchanged, and becomes one file.
- RiverRegionCache owns the regions, pins, trimming, background builds and the stop. Lazy with ExecutionAndPublication, the three checks for a stop, and StartBuild apart from Prewarm stay as they are; helpers are never waited for.
- RiverRegionBuilder is pure: sources, tracing, lakes and stamping, from seed, relief and region to a RiverRegion (today the nested RegionData). RoutingReliefBlocks owns the cache of relief blocks.
- VillageBuildingBuilder (three partial files, 841 lines) becomes VillageBuildingShell, the only writer of the cells, VillageRoomPlan, which divides the rooms, and VillageFurniturePlacer. VillageBuildingGenerator and VillageBuildingFurnisher call them directly, and the `ref` random keeps the same order of draws.
- DeterministicMath.FloorDiv replaces six private copies (LandmarkStage, RiverNetworkRouting, PointOfInterestResolver, CaveEntranceResolver, VillageMaterializer, and AbyssLairs, which goes through double). A test covers negative multiples and the values next to them.
- RiverNetworkRouting, RiverNetworkStamper and VillageBuildingFurnisher keep their rules. GeneratorVersion is not raised, because the world is the same; when a fingerprint changes, the change is wrong.
- ADR-072 D1 names VillageBuildingBuilder.TryPlaceChest and gets the new name. Generation allocates no more than before.

## Tasks

1. The two fingerprint tests on the old code, committed alone.
2. `FloorDiv`: the test, then the six copies go.
3. Rivers: builder and relief blocks, then the cache of regions, then the network as one file.
4. Buildings: shell, room plan, furniture placer.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. GenerationPipelineTests.Generate_WorldFingerprint_IsStable, ChunkDeltaAndDeterminismTests.GenerateChunk_GoldenHash_IsStable, VillageGenerationTests.Plan_GoldenFingerprint_IsStable, HydrologyCacheTests, SitePrewarmTests, LakeRimRiverTests, WaterDepthGenerationTests, VillageBuildingGeneratorTests, GenerationAllocationTests, ChunkStreamingAllocationTests.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: ProceduralWorldGenerator (131), VillageGenerationTests and TestStructures (157), GameplayDomain (135), and the numbers of generation.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named under Decisions as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/engine/Carbon.Maps.Tests/Carbon.Maps.Tests.csproj -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round (prompts 159 to 172). Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
