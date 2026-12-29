# 408 — Ask one function for the tile of a position, in engine and server

> **Type:** refactor
> **Scope:** `engine`, `server`
> **Depends on:** 399, 400, 403, 405, 406 and 407 (it touches files of each)
> **Declared paths:**
> - `engine/`
> - `server/`
> - `tests/engine/`
> - `tests/server/`
> - `tests/architecture/Carbon.Architecture.Tests/`
> - `docs/execution/408-one-way-to-find-a-tile.md`
> - `docs/archive/execution/0400_0500/`

## Context

The way from a position in the world to a tile, a tile's middle and a chunk is written out by hand in more than sixty files of the engine and the server. Prompt 386 left it as a prompt of its own.

## Findings

- Verified: `(int)MathF.Floor(position.X / tileSize)` and its twin for Y stand all over `engine/` and `server/`. Named copies are `WorldTerrain.TileOf`, `TileReach.TileAt`, `HuntingGround.TileAt`, `RayLevels.TileAt` and `TileWalkabilityGrid.TileAt`.
- Suspected: `DoorRound`, `SiegeBreaking`, `TrapField`, `TileOccupancy` and `GroundLootBook` multiply by the inverse of the tile size. That is equal only where the tile size is a power of two: check the shipped value and what a test may set.
- Suspected: `TileKey.Pack` is written out by hand in several engine files.

## Tasks

1. Put one function for the tile of a position, one for the middle of a tile and one for the chunk of a position into `engine/Carbon.Maps/Data`, with tests for negative positions and exact borders.
2. Use them in the engine, then in the server, one commit each, and delete the named copies and the hand-written keys.
3. Add a guard in the architecture tests that finds the hand-written form in `engine/` and `server/`, with a list of the places that must keep it and the reason for each.

## Constraints

- No player sees a difference: no number, packet, save, key or message changes. Where no test holds the behaviour you move, write one first and see it pass on the old code.
- These lines run on the tick: the function is inlined and takes no more time. Show `TickTimingReport` and `WorldCollisionBenchmarks` for both sides.
- Bounds of an area (the first and last tile of a radius) may keep their form where the function would not make them clearer.
- The recorded runs and world fingerprints pass unchanged. A different rounding at a border is the plausible wrong result.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The guard passes, and fails when a hand-written copy is put back.
- [ ] The named copies are gone.
- [ ] The recorded runs and fingerprints pass with no changed expectation.
- [ ] The benchmarks show no loss beyond their spread.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `desktop/`, `graphics/`, `tools/` and the tests' own arithmetic.
- Faults you find on the way: list them in the pull request, do not repair them.
