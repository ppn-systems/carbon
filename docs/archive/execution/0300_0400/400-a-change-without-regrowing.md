# 400 — Take in a chunk's changes without making the chunk again

> **Type:** perf
> **Scope:** `engine/maps`, `desktop/networking`
> **Depends on:** 399 (both edit `ChunkStreamer`)
> **Declared paths:**
> - `engine/Carbon.Maps/`
> - `desktop/Carbon.Desktop.Networking/`
> - `tests/engine/Carbon.Maps.Tests/`
> - `tests/desktop/Carbon.Desktop.Tests/`
> - `tools/benchmarks/`
> - `docs/technical/performance.md`
> - `docs/execution/400-a-change-without-regrowing.md`
> - `docs/archive/execution/0300_0400/`

## Context

When a player walks, the client asks for the changes of the chunks around and takes the answers in on the loop thread. Each answer costs a whole new chunk, and all answers that wait are taken in one frame.

## Findings

- Verified: `ChunkWorld2D.ImportDelta` calls `ChunkStreamer.RebuildIfResident`, which runs `PopulateChunk` for the whole chunk (about 0.7 ms) and then `ChunkDelta.ApplyTo`.
- Verified: `ChunkDelta.ApplyTo` changes props and buildings only. A chunk keeps no changes of its ground (ADR-133).
- Verified: `ReplicatedWorld.Drain` empties the inbox under `Gate` in one frame, whatever is in it. Structure refreshes take the same way through `ChunkRefresh`.
- Suspected: several answers in one frame are a visible part of the 27 to 49 ms worst frames while walking. Measure it.

## Tasks

1. Add a benchmark or a repeatable timing of importing a change into a resident chunk, with and without buildings, first.
2. Import a change so that the ground is not made again, and the chunk ends equal to one freshly made with the same change, also when the new change takes back what an older one did.
3. Bound what one frame takes in of chunk changes. The player's own chunk and its neighbours come first, order among events of one chunk is kept, and nothing that waits is lost on a zone transfer or a rejoin.
4. Tests: equality with a fresh chunk for felled, regrown, planted and built-on props; readers without the lock never see a half-changed chunk; the bound and its order; entering a world has everything in.

## Constraints

- `ChunkStreamer` promises that readers never see a partly reset chunk: editing the published chunk in place breaks that.
- Holding back an event while a later event about the same chunk is applied is the plausible wrong result.
- The loading screen may not end before the changes around the player are in.
- Measure `master` and the branch alternately on the same machine, at least three times each, and put both tables with their spread in the pull request. A gain smaller than the spread is no gain: leave that part out and say so.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] An equality test compares every tile, prop and piece of an imported chunk with a fresh one and fails when a step is left out.
- [ ] A test shows that a burst of changes is spread over frames, nearest first.
- [ ] The pull request shows the cost of one import and the worst frame of a burst, before and after.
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

- The wire format and what the server sends.
- Baking of meshes (prompt 401).
- Faults you find on the way: list them in the pull request, do not repair them.
