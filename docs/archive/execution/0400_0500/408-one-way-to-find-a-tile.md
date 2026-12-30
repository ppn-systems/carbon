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

## Part 2: features that do not hang on each other

Added while the prompt ran, as the owner's widening passed on by the coordinating session.

### Findings

A text scan of `effc72e6`, approximate and to be measured again: 67 of 77 feature areas under `server/Carbon.Application` are one dependency cycle, with about 171 pairs of areas that name each other. A large cause: `Carbon.Application.World.Hosting` holds both the composition, which must know every feature, and small shared types every feature needs: `WorldTables`, `IWorldClock`, `ICharacterChanges`, `WorldTicks`, `IClosesWithWorld`, `Late<T>`, `IWorldJourneys`, `WorldTransferPurpose`, `WorldJourney`, `WorldTraits`, `NetworkIds`, `IWornGear`.

### Tasks

1. Write ADR-215, status Proposed: shared types stand below the features, the composition above them, and features never name the composition.
2. Add an architecture guard that computes the pairs of areas naming each other from the source and compares them with a checked-in list that may only shrink. It fails on a stale entry too.
3. Move the shared types out of `World/Hosting` into a `Core` folder beside it, a few types per commit. A type that itself names a feature does not belong there: leave it, or give it a narrower interface if that is simple. Afterwards features do not name `World.Hosting`, except listed cases with a reason, held by the guard.
4. Go on with the pairs around `World.Players`, one feature per commit: move the piece that is in the wrong area, or put a narrow interface where its user stands. Shrink the list with each. Stop where a pair would need a change of behaviour or a new `Late<T>` cycle.

### Constraints

- Moves and dependencies only: no change to behaviour, tick order, locking, packets, saves, messages or numbers.
- No forwarding types and no old-name copies. No guard or allowlist loosened. `WorldCompositionTests` may only follow a moved name. ADR-111 and ADR-130 hold.
- One commit and push per step, and every pushed commit builds. Per step run the build, the Host tests and the Architecture tests; the full gate once at the end.

### Extra declared paths

- `docs/adr/ADR-215-*.md`
- Under `tests/`, `tools/` and `desktop/`: only the `using` lines and names that a move forces.
- Documents that name a moved path may be corrected.
