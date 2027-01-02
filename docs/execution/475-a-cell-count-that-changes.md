# Prompt 475: a count of cells that changes from run to run

## Goal

`LonePlaceCellTests` gives the same answer on every run, because the cause of the difference is found and removed.

## Findings

- On GitHub, job `Test engine (maps 2)` of head `3d1ad16ae` (run 53260253902), `Streaming_TheChunksAroundATile_ResolvesTheRecordedNumberOfCells(-36, -19)` gave `1 2 1 2 1 1 1` in place of `1 2 1 1 1 1 1`. The same test passed on `master` and on the head before. The branch adds two files to `engine/Carbon.Maps` that nothing in the generator calls, so it is not the cause.
- The fourth number is the second kind of lone place in `ProceduralWorldGenerator.Places`: one of its cells was resolved that is not needed otherwise.
- The test turns `PrewarmsSites` off, so `SitePrewarmer` should be idle. Not verified.
- Suspected, not verified: an answer that depends on whether background work is finished. `RiverRegionCache` builds regions with `Task.Run`, `SiteCache.TryGetFinished` and `PlaceSites.TryPeekCell` answer differently while a cell is in flight, and a search may ask the next kind or cell when a first answer is not there yet. A shared static cache warmed by another test is the other candidate.

## Tasks

1. Reproduce it: run the class many times, with the processor loaded and with the river builds slowed by a temporary change. Write down the count and the call path that resolves the extra cell.
2. Decide from the evidence whether only the number of resolved cells changes, or whether a place, a river or a tile of the generated world can change too. Show it with a comparison of the generated chunks between a fast and a slowed run.
3. Remove the cause. If the world can change, the generator is wrong: fix it there, and the recorded worlds stay as they are. If only the count can change, and by design, make the test wait for or exclude what runs in the background. Do not loosen the recorded numbers.
4. Look for the same pattern in the other tests that count resolved cells or regions.

## Declared paths

`engine/Carbon.Maps/{Generators,Landmarks,Hydrology,Data}/**`, `tests/engine/Carbon.Maps.Tests/**`.

## Out of scope

`Underworld`, `Caverns` and `Charges`, which open branches change. New recordings of the world.

## Definition of done

- [ ] The pull request names the cause with the run that shows it.
- [ ] The class passes 200 times in a row with the processor loaded; the command and its result are in the pull request.
- [ ] No recorded number or fingerprint changed.
- [ ] `CI OK` is green.
