# 420 — Break the pairs of areas in the maps

> **Type:** refactor
> **Scope:** `engine`
> **Depends on:** 419 (merged). Prompts 414, 415 and 416 may run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `engine/Carbon.Maps/`
> - `tests/engine/`
> - `tests/architecture/Carbon.Architecture.Tests/`
> - `engine/`, `server/`, `graphics/`, `desktop/`, `tests/`, `tools/`: only `using` lines and names that a move forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/420-map-areas-in-order.md`, `docs/archive/execution/0400_0500/`

## Context

ADR-217 asks that two areas of an engine project do not name each other, and `AreaDependencyTests` holds it. Every project of the engine is clean but `Carbon.Maps`, which has 15 pairs in `AreaPairAllowlist.Maps.txt`. New biomes, places, buildings and caves all land there.

## Findings

- Verified: the 15 pairs are in the guard's list. The counts below come from a text scan of type names, so extension calls and nested types are missing.
- Verified: in most pairs one direction is one or two files.
  - `Data` names one type each of Hydrology (`WaterWading`), Landmarks (`PointOfInterest`, in `Chunk2D`) and Props (`MapProp`, in `ChunkProps`).
  - `Biomes` names `WaterWading` in `BiomeProperties`; Hydrology names `BiomeKind`.
  - `Building` names `WorldGeneratorFactory` in `RestRule`, and `IOutpostSites` and `IWildBalloonSites` in `ChunkConstructionEnvironment`.
  - `Caverns` names `WorldProgression`, `PointOfInterestResolver` and `SiteCache`, all in `CaveEntranceResolver`.
  - `Generators` names `SpawnLocator`; `Streaming` names `SiteCache` in `CellsAhead`; `Worlds` names `WorldGeneratorFactory` in `WorldTemplate`.
  - `Settlements` names Landmarks in `VillageMaterializer` and `VillageStyles`.
- Verified: the wide ones are Building with Streaming (5 files one way, 24 the other) and Landmarks with Streaming (9 files name `ChunkWorld2D`), and Navigation with Streaming (`TileWalkabilityGrid`).
- Verified: `ChunkWorld2D` and `ProceduralWorldGenerator` are what most of the wide ones run through. The first is the world as it is held, the second puts all stages together.
- Suspected: `Streaming` holds two levels, the chunks as they are held and asked, and what fills, writes and drives them; and `Generators` holds the contract of a generator beside the generator that composes the rest. Parting them ends most of the wide pairs.
- Verified: the exception of the guard for the generated area goes by the name ending in `JsonContext`, not by the base type.

## Tasks

1. Break the pairs, one pair or one group with the same cause per commit, and shorten the list in the same commit. The narrow ones first.
2. For the wide ones, state in one commit message which way the areas shall depend before you move, then move. If an area has to be parted, name both halves after what they do.
3. Let the guard's exception for the generated area ask for the base type `JsonSerializerContext` instead of the name, with a test that a class only named like it is refused.

## Constraints

- Moves and dependencies only. The world of a seed stays the same tile for tile: no order of stages, draws, sites or chunks changes, and no golden, hash or fingerprint is written again. A changed one is a fault of the move, not of the test.
- No figure, saved format, chunk delta, wire form, JSON key or error text changes.
- The plausible wrong result: a cache or a site list built at another moment or once more than before, so that the server and a client disagree on a place, or a chunk costs more. Where no test holds the moment, write one first and see it pass on the old code.
- The ways that a tick, a frame or a chunk load asks for a tile stay direct calls: no interface, delegate or boxed value where there was none, and no allocation in the steady state.
- Move a misplaced piece first; a narrow interface only when no move is right, with its reason in one line. No forwarding type, no copy under the old name, no partial file as a split.
- No shared or composition area only to silence the guard: such an area needs types that every area needs, or the ones that build and drive the others, as ADR-215 D1 to D3 say. Name it in the pull request.
- No new edge between projects and no new project. No rule or list of another project is loosened.
- A pair that needs a change of behaviour stays in the list; the pull request names it and says why.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `AreaPairAllowlist.Maps.txt` is empty or gone, or each pair left has its reason in the pull request.
- [ ] No golden, hash or fingerprint in the diff has a new value.
- [ ] A class that is only named like a JSON context fails the guard.
- [ ] Every pushed commit builds `Carbon.slnx`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The engine's classes in `ConstructorSizeAllowlist.txt`.
- Unread members (prompt 414) and faults you find on the way: list them in the pull request, do not repair them.
