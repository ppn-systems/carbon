# 401 — Bake terrain with less work, and survey houses only when their land changed

> **Type:** perf
> **Scope:** `desktop/rendering/terrain`
> **Depends on:** none; 402 runs in parallel in `Effects/`
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/`
> - `engine/Carbon.Maps/Building/`
> - `graphics/Carbon.Graphics.OpenGL/`
> - `graphics/Carbon.Graphics.Batching/Procedural/`
> - `tests/desktop/Carbon.Desktop.Tests/`
> - `tests/graphics/`
> - `tests/engine/Carbon.Maps.Tests/`
> - `tools/benchmarks/`
> - `docs/technical/performance.md`
> - `docs/execution/401-a-bake-that-costs-less.md`
> - `docs/archive/execution/0400_0500/`

## Context

The terrain pass alone has worst frames of 8.5 to 60 ms (`docs/technical/performance.md`, "Chunks baked ahead of the view"), and no benchmark says what a bake costs.

## Findings

- Verified: `ChunkMeshBaker.Bake` builds a new mesh for every bake and copies the waterfalls and shore spots into new arrays; `VertexBuffer` allocates an empty store in its constructor that `SetData` then fills, although `ReplaceData` uploads in one call.
- Verified: `HouseSurvey.Refresh` finds and groups every room in the scanned area again whenever `BuildingGrid.Revision` changes, which any piece anywhere in the world does, however far away.
- Verified: the 2 ms budget for baking ahead is checked before a bake, so a frame can overrun by one whole bake; chunks in view bake without a limit.
- Suspected: `BuildingGrid` keeps stamps for parts of the grid that could answer whether the surveyed area changed, but a door that opens may not touch them. Check what the survey reads.

## Tasks

1. Add benchmarks for the geometry of a chunk (open land, shore with cliffs, village) and for a house survey of a village, and record `master`.
2. Take away the work the numbers show: reuse of graphics buffers and arrays of replaced chunks, one upload instead of two, less arithmetic in the bakers. Keep only what gains.
3. Survey houses again only when something the survey reads changed inside the scanned area, or the view left it.
4. Tests: a bake after reuse equals a fresh one vertex for vertex; a change far away does not survey; every kind of change inside the area that the survey reads does, doors included.

## Constraints

- The picture stays the same to the vertex.
- All graphics calls stay on the loop thread. Moving bakes to another thread is not part of this prompt: the bakers read the living world.
- A stale roof after a change is the plausible wrong result of task 3.
- Measure `master` and the branch alternately on the same machine, at least three times each, and put both tables with their spread in the pull request. A gain smaller than the spread is no gain: leave that part out and say so.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The benchmarks of task 1 exist, and the pull request holds both tables.
- [ ] The tests of task 4 pass and fail when the change is reverted.
- [ ] `WorldFrameAllocationTests` and the frame budgets hold without a raised number.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `WorldSceneRenderer`, `FloorBaker`, `StandingPass`, `StationLights` and `SpriteBatch` (open pull requests).
- The minimap.
- Faults you find on the way: list them in the pull request, do not repair them.
