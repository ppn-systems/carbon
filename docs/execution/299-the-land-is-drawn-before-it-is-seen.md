# 299 — The land is drawn before it is seen

> **Type:** perf
> **Scope:** desktop
> **Depends on:** 263
> **ADR:** none (ADR-111 keeps its rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/ChunkTerrainRenderer.cs`, new files in that folder
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/desktop/Carbon.Desktop.Rendering.Tests/**` if it exists
> - Caller edits only: `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs`, `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`

## Context

`ChunkTerrainRenderer.RenderChunk` bakes the mesh of a chunk in the frame in which the chunk is first in view, on the frame's own thread. A bake took 1.1 to 1.5 ms and takes up to 3 ms on a coast since prompt 263. Nothing limits how many a frame does: a hero who walks brings a whole row or column of chunks into view at once, a teleport or the first frame brings all of them, and a wall built at the edge of a chunk throws away the meshes of up to nine (`InvalidateChunk`) which are then baked again in one frame. The mean frame hides it; the worst frame shows it.

The class also holds the statistics of its bakes, the shader state and the caches of waterfalls and ripples.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, ahead of the view.** Loaded chunks in a ring of one around the view are baked before they are seen, the ones the hero walks toward first, within a budget of time per frame that stands once (start with 2 ms, at least one chunk in a frame that has work). A chunk is baked ahead only when the neighbours its bake reads are loaded.
- **D2, a changed chunk keeps its old mesh** until the new one is there. The chunk in which the tile changed is baked in the same frame, so that a wall is seen at once; its neighbours follow within the budget, the seen ones first. A mesh is never drawn after the neighbour's change for more than half a second.
- **D3, nothing is missing.** A chunk in view without any mesh is still baked in that frame, budget or not: no hole in the ground, on the first frame and after a teleport too.
- **D4, one owner each.** What is to be baked and in which order is a class without a graphics device, so that it is tested without one. The renderer draws; the meshes with their waterfalls and ripples have one owner; the statistics have theirs.
- **D5, one thread.** Baking on another thread is not part of this: the baker reads the world while the session writes it.

## Tasks

1. Before any change, measure on a walk of 60 seconds over a coast, over plains and along a village (fixed path, seed 1337, three runs each): bakes per frame, frame p50, p99 and the worst frame; then the same for a wall built on a chunk's corner.
2. Tests of the order and the budget, red first: a row that comes into view was baked before; the direction of the walk; two changes in one chunk; a change next to a chunk not loaded; a teleport; an evicted chunk; a chunk unloaded while it waits.
3. The queue, then the renderer in parts, then the call sites.
4. Measure again.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111); more partial files are not a split. At most seven parameters per constructor. No compatibility with older versions, no forwarding member, no interface with one implementation unless a test needs it.
- No allocation per frame in steady state; the vertex buffers of a mesh as today.
- The pictures of the captures do not change.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] On the three walks no frame after the first second bakes a chunk that was not baked ahead, unless the pull request names why.
- [ ] The worst frame of the coast walk is at least 40 % shorter than before; p50 is within the noise.
- [ ] A wall is on the picture in the frame after its answer arrived, as before.
- [ ] An allocation test over steady frames reports zero.
- [ ] No new type has more than 200 lines, and `ChunkTerrainRenderer` is shorter than before.
- [ ] The pull request has both tables and says what was not run.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The baker, the art, the minimap's pictures, other caches. Faults you find: list them in the pull request, do not repair them.
