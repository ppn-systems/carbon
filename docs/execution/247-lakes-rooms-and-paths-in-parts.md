# 247 — Lakes, rooms and paths, in parts

> **Type:** refactor
> **Scope:** engine
> **Depends on:** 163, 211
> **ADR:** none
> **Declared paths:**
> - `engine/Carbon.Maps/Hydrology/Rivers/**`
> - `engine/Carbon.Maps/Settlements/Buildings/**`
> - `engine/Carbon.Maps/Navigation/**`
> - `tests/engine/Carbon.Maps.Tests/**`

## Context

Read on master c82280988; nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

Prompt 163 split the river network and the generator of village buildings. Four classes that came out of it, or stood beside it, still do several jobs:

- `RiverNetworkStamper` (388 lines) is one static class for three things: the shape of a river (cell point, curve, half-width, bank scale), stamping a stretch of river (`StampCurve`, about 125 lines in one method) and stamping lakes (`StampLake`, and `StampLakeShores` of about 150 lines, which finds the extent, smooths the depths, marks what is near, and then samples every tile). `field`, `depthField`, `x0` and `y0` travel together through every signature, and `gx0`, `gy0`, `g` and `cellCount` through half of them.
- `RiverRegionBuilder` (394 lines) finds the springs, traces the rivers, finds and grows the lakes, and stamps stretches and pools, in one class with rented arrays passed from step to step.
- `VillageFurniturePlacer` (485 lines) knows which floor is taken, whether every free tile and every apron can still be reached, where a piece may stand, and how to place a bed, a counter or a piece with its villager.
- `GridPathfinder` (382 lines) holds the search, a hash table of nodes with stamps, and a binary heap that knows the nodes' insides.

`RiverNetworkFingerprintTests`, `VillageBuildingFingerprintTests`, `CavernFingerprintTests`, `PlacedStructureFingerprintTests` and the AI's recorded run hold what these classes produce.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **The world stays the same, bit for bit.** The order of the random draws, of floating point operations and of the writes does not change. No fingerprint is written anew. Where a fingerprint does not reach a branch you touch (a lake at the edge of a region, a terminal pool, a counter, an apron with a villager, a search that ends at its limit or with a buffer too small), add one on the old code first.
2. **Rivers:** the two byte fields with their origin become one small type (a `readonly ref struct` or a struct passed by `in`) that alone knows how a distance and a depth are quantised and that the smaller distance and the greater depth win. The coarse grid (origin, side, cell count, point of a cell) becomes one type too. The shape of a river, stamping a stretch, stamping a round pool and stamping the shores of a lake are each a type of their own; the long methods are divided by their steps.
3. **A region:** finding springs, tracing, and finding lakes are types that answer with their result; `RiverRegionBuilder` rents the arrays, asks them in order and gives the arrays back.
4. **A room:** a type for the floor that is taken and what is reserved, one for what can be reached, one for where a piece may stand; the placer keeps the rules of the pieces. No type sees another's arrays.
5. **A path:** the open nodes in their heap and the table of nodes seen are types of their own; the search reads like the algorithm. Still no allocation in a search.

## Tasks

1. Fingerprints for the branches of decision 1 that nothing covers, on the old code, in the first commit.
2. The parts, one commit per class. Small unit tests for rules that can now be asked by themselves (quantising, heap order with equal cost, reach with a blocked door).
3. Measure before and after: building one river region, one village building, and one search of 2,000 nodes (`tools/` has the benchmarks; a small loop in a scratch project will do otherwise, and is not committed).

## Constraints

- No type above 250 lines, no method above about 60, no partial file as a split, no forwarding member, no `Helper` or `Util`, no static class that takes ten arguments.
- Generation runs on worker threads: the new types hold no shared state, and the rented arrays go back on every path, also when `throwIfStopped` throws.
- Not slower than before beyond the noise of the measurement; no new allocation per region, building or search apart from small objects made once.

## Definition of done

- All fingerprints and the recorded run are unchanged; the numbers of task 3 are in the pull request.
- A test you added fails when its rule is broken.

## Verification

```bash
dotnet test tests/engine/Carbon.Maps.Tests -c Release
dotnet test tests/engine/Carbon.AI.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `ChunkWorldPropMutator`, `ChunkWorld2D`, `WorldCollision`, `BuildingGrid`, `ConstructionEngine` (prompts 197, 218, 226, 227).
- Any change to how the world looks.
