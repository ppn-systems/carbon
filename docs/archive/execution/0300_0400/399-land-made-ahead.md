# 399 — Make new land ahead of the players, off the tick and off the frame

> **Type:** perf
> **Scope:** `engine/maps`, `server/world`, `desktop/networking`
> **Depends on:** none
> **Declared paths:**
> - `engine/Carbon.Maps/`
> - `server/Carbon.Application/World/`
> - `desktop/Carbon.Desktop.Networking/World/`
> - `tests/engine/Carbon.Maps.Tests/`
> - `tests/server/Carbon.Host.Tests/`
> - `tests/desktop/Carbon.Desktop.Tests/`
> - `tools/benchmarks/`
> - `docs/adr/ADR-214-land-made-ahead.md`
> - `docs/adr/ADR-114-*.md`
> - `docs/technical/performance.md`
> - `docs/execution/399-land-made-ahead.md`
> - `docs/archive/execution/0300_0400/`

## Context

ADR-114 resolves landmark sites on background workers and left out making the whole chunk there, "for now", for want of a measurement. The measurement exists: with ten players exploring, the ticks in which somebody crosses into new land take 15 to 19 ms at p95 (pull request #879), while an ordinary tick of 200 players takes about 5 ms. ADR number 214 is reserved for this prompt.

## Findings

- Verified: `ChunkStreamer.Stream` makes every missing chunk under the world lock through `GetOrCreateLocked` and `Build`. A chunk costs about 0.7 ms (`ChunkGenerationBenchmarks`).
- Verified: the server streams radius 2 (`AuthoritativeWorld.StreamChunkRadius`), called from `PlayerExploration.TryStreamLocked` on the tick. The client's `ChunkRingStreamer.Follow` loads radius 3 at once on a step, a row of seven chunks in one frame, and then radius 4 one chunk a frame.
- Verified: `Build` is `IWorldGenerator.PopulateChunk`, which only the seed decides, followed by `ChunkDelta.ApplyTo`. The two can be separated.
- Verified: `SitePrewarmer` already has bounded workers, a drop rule for work nobody wants any more and a stop with the server, and `ProceduralWorldGenerator.RunAhead` hands them other work.
- Verified: on a client step the sites are prewarmed for `RequiredRadius` 3 with a margin of one chunk, while the ring and `ChunkSurroundings.MaterializeSitesLocked` go on to radius 4, so a new cave cell can be asked for in the frame that queues it.
- Suspected: `PopulateChunk` is safe on several threads at once for every stage. Its sample buffer is thread static and the site resolvers are already asked from workers. Confirm it for each stage and each other generator before relying on it.

## Tasks

1. Write ADR-214 (it builds on ADR-114 and ADR-045): what is made ahead, the bound on chunks made and not yet used, who owns and recycles them, what happens when the chunk is wanted before it is ready, how it stops. Mark in ADR-114 that its rejected alternative is now taken.
2. Have the chunks a stream is about to need made on the background workers, from the seed alone. The streamer takes a finished one, applies the recorded changes under the lock and publishes it as today. One that is not ready is made on the spot.
3. Do the same for the client's ring, and prewarm its sites for the radius it really loads.
4. Add tests: with and without work ahead every tile and prop of a chunk is equal; changes recorded after a chunk was made ahead are in the published chunk; a stream that left or a stopped world leaves no job and no kept chunk; the bound holds; walking on in warmed-up land allocates nothing on the tick.
5. Measure the ticks and frames that cross into new land, before and after, and update the matching rows of `performance.md`.

## Constraints

- ADR-114 D3 and D4 hold: the world is the same byte for byte, and background work takes no world lock.
- Waiting on the tick for a job that has only just started is the plausible wrong result: it can be slower than making the chunk at once.
- Another wrong result is a chunk recycled into the pool while a worker still writes to it.
- The background workers come after sites and rivers: a chunk made before its sites are known only moves the wait to the worker, but must not starve the site queue.
- PR #916 is open and edits `ProceduralWorldGenerator`, `Carbon.Maps/Landmarks/Places` and `WorldSceneRenderer`. Keep edits to those files small, and merge `origin/master` when it lands.
- Measure `master` and the branch alternately on the same machine, at least three times each, and put both tables with their spread in the pull request. A gain smaller than the spread is no gain: leave that part out and say so.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] ADR-214 exists, in the form `carbon-docs-style` asks.
- [ ] The tests of task 4 pass and fail when the change is reverted.
- [ ] The pull request shows p95 and worst of the ticks that cross into new land, before and after, with ten players exploring, and the same for a client step.
- [ ] `ChunkStreamingBenchmarks.CrossOneChunk` and `ChunkGenerationBenchmarks` are not slower beyond their spread.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Teleports and first entry into land nobody visited: they may still wait.
- How a received change is imported (prompt 400).
- Terrain shapes, `GeneratorVersion`, radii.
- Faults you find on the way: list them in the pull request, do not repair them.
