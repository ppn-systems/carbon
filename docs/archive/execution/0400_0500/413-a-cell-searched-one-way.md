# 413 — Search the cells of lone places in one way

> **Type:** refactor
> **Scope:** engine/maps
> **Depends on:** none
> **Declared paths:**
> - `engine/Carbon.Maps/**`
> - `desktop/**` and `server/Carbon.Application/World/{Outposts,SeaPlaces}/**`: only call sites a changed signature forces
> - `tests/engine/Carbon.Maps.Tests/**`
> - `tests/,` `tools/`: only call sites a changed signature forces
> - `docs/execution/413-a-cell-searched-one-way.md`
> - `docs/archive/execution/0400_0500/`

## Context

Balloons came first, then outposts, then the lone places of ADR-210 to ADR-213. Each brought the same search over cells of the world.

## Findings

- Verified: `CellOfTile`, `CouldStandNear` and `IsWithin` stand in `PlaceSites`, `WildBalloonResolver` and `OutpostResolver` with one formula and other constants.
- Verified: `WildBalloonStreamer`, `OutpostStreamer`, `PlaceStreamer`, `PropStage` (`CampNear`, `OutpostNear`, `FindPlacesNear`), `SitePrewarmer`, `OutpostGarrisons` and `SeaKnownPlaces` each walk the cells round a box by hand.
- Verified: `SiteClearance` is 48 in `InnSites`, `LighthouseSites`, `SpringSites` and `OutpostResolver`. `SitePrewarmer.BalloonAheadTiles` serves outposts and places too.
- Verified: each place kind names the kinds it keeps clear of in its own `Fits`; the order inn, lighthouse, spring, wreck, temple makes that enough.

## Tasks

1. Hold in a test, before the change, the sites of every kind over several seeds and a square of cells, negative ones included.
2. Write the cell arithmetic and the walk over the cells near a box once, and let the three searches and their callers use it.
3. Say the shared clearance once and give the prewarmer's distance a name that fits all it serves. Each kind keeps its own other distances.

## Constraints

- The plausible wrong result: the same places, but cells resolved that were passed over before. To resolve a cell costs tens of milliseconds, so `CouldStandNear` must still be asked first, and `TryPeek` paths must never resolve. Another: an enumerator or closure for every chunk, which `GenerationAllocationTests` and `ChunkStreamingAllocationTests` refuse.
- Refactoring only: nothing a player sees or an operator reads changes, except where a task says so. No recorded hash, golden or picture is written again.
- By the owner's word: no version number rises, no other game is named, and locally only an incremental Release build, the tests named below and the architecture tests run. `tools/ci/verify.sh` is not run; CI does the rest.
- No abstraction beyond the tasks, no forwarding member under an old name, no guard or limit loosened.
- Prompts 409 (`server/`) and 410 (`desktop/Carbon.Desktop.Networking/`) run beside this one. In `server/` change only a call a changed signature forces, and prefer signatures that force none.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker, not an ad-hoc change.

## Definition of done

- [ ] The sites of task 1 are the same before and after.
- [ ] A test counts the cells resolved for a chunk and a prewarm pass; the count does not rise.
- [ ] The formula of `CouldStandNear` stands once in `Carbon.Maps` (`CaveEntranceResolver` may keep its own if it differs; say why).
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/engine/Carbon.Maps.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Which kinds keep clear of which; the caves' own search, if it differs.
- Faults found on the way: list them in the pull request.
