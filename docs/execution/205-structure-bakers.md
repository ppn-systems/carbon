# 205 — One baker per kind of structure

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** 181
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Structures/SmartStructureBaker*.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/*Baker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/*Palette.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StructureSurface.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StructureNeighbours.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/TileVariation.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/ConstructionOverlayRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/PlacementGhostRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/ConstructionSiteRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/FootprintArt.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/ChunkGeometryBaker*.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`

## Context

`SmartStructureBaker` in `desktop/Carbon.Desktop.Rendering/World/Structures` is one static class in five partial files (1,422 lines). It draws walls, doors, double chests, plank floors, stone slabs and bridges, and it holds the question 'what stands beside this tile' for all of them. Whoever changes a door reads the code of the walls too. Partial files split the text, not the work. `World/Terrain/ChunkGeometryBaker` is split the same way (two files, 427 lines). It still draws a coloured box for a structure that has no picture, although `VectorArtCatalogTests` proves that every kind has one. `ConstructionOverlayRenderer.cs` (421 lines) draws three things that share nothing: the ghost of the structure a player is about to place, the building sites with their bars, and the labels. The plank floor computes a hash that nothing reads (`_ = h`).

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Record first: for each kind, each rotation and each pattern of neighbours, the list of quads (place, size, colour, order) that the old code makes, with `Fakes/GeometryCapture.cs` of the desktop tests.
- `StructureSurface` is where a baker writes its quads: the mesh of a chunk or the batch of a frame. `StructureNeighbours` answers what stands beside a tile (stands there, `IsWallConnectable`, `HasFloorContinuity`, `HasBridgeOrFloor`, the questions of a bridge). `TileVariation` holds `TileHash` and `VaryColor`.
- One static class without state per kind, in the same folder: `WallBaker` (with its three crowns and `WallPalette`), `DoorBaker` (with `DrawDoorPreview` and `DoorPalette`), `DoubleChestBaker`, `PlankFloorBaker`, `PavingBaker` (slabs, curb, tufts), `BridgeBaker` and `ContactShadeBaker`.
- `FloorBaker` draws the shadow at the edge of a floor and chooses its kind. `StructureTileBaker` is the only entry: it does the work of `BakeTileFloors` and `BakeTileStructures` and calls the baker of the kind. `SmartStructureBaker` goes.
- `ChunkGeometryBaker` becomes one file. The coloured box for a kind without a picture goes; `VectorArtCatalogTests` shows a missing picture.
- `ConstructionOverlayRenderer` becomes `PlacementGhostRenderer`, `ConstructionSiteRenderer` and `FootprintArt` (what both draw). `WorldSceneRenderer` changes in five lines: the field and the calls of `BeginFrame`, `TryDrawPlacementGhost`, `DrawMarkers` and `DrawText`.
- Order and colour of every quad stay equal. The bridge keeps its own hash, also where it differs from `TileHash`. The hash of the plank floor that nothing reads goes.
- The bakers have no field and no cache and allocate nothing new. They keep `DeterministicMath.FloorDiv` that prompt 181 puts in.

## Tasks

1. Write the record of the first decision as a test and see it green on the old code.
2. `StructureSurface`, `StructureNeighbours` and `TileVariation`.
3. The bakers, one commit per kind; last `FloorBaker` and `StructureTileBaker`; delete `SmartStructureBaker`.
4. `ChunkGeometryBaker` in one file without the coloured boxes.
5. The ghost and the building sites apart, with a test for the bar and the label of a site.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `SmartStructureBakerTests`, `VillageLookTests`, `MapMutationApplierTests`, `TerrainBakeTests`, `TerrainGroundAndShoreTests`, `StructureRefreshBakeTests`, `PlacementPreviewTests`, `ShorelineFoamTests`, `WorldSceneRendererHeadlessTests`, `VectorArtCatalogTests`. Written first: the record of quads per kind.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Every other line of `WorldSceneRenderer`, roofs and facades (prompt 183), fires and lamps (prompt 184), art files, the look of anything.
- Beside this prompt may run: Every other prompt of this list, 183 to 189 and 164 to 180. With prompt 185 it shares the five lines in `WorldSceneRenderer`: the one that lands second merges them.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
