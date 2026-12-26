# 251 — A swimmer finds its way

> **Type:** fix
> **Scope:** engine
> **Depends on:** 211, 246 (landed)
> **ADR:** none
> **Declared paths:**
> - `engine/Carbon.AI/Steering/**`
> - `engine/Carbon.AI/States/FleeState.cs`, `engine/Carbon.AI/States/ChaseState.cs`
> - `engine/Carbon.Creatures/Fighting/RangeKeeping.cs`, `engine/Carbon.Creatures/Fighting/PackSpreading.cs`
> - `tests/engine/Carbon.AI.Tests/**`, `tests/engine/Carbon.Creatures.Tests/**`

## Context

Water monsters that keep a distance (`drift_jelly` and its kind) hang still in deep water: they neither circle nor back off, and a `piranha_slime` that should flee stays where it is. In shallow water they push against the bank.

The cause is in `OpenDirection`. Its probe is a terrain raycast, and to that ray deep water is solid, so from a deep tile no way is ever open. The ground is no help: for a water-bound mask `GetMoveSpeedMultiplier` answers 1 everywhere, so land is never refused. `RangeKeeping.Circle` asks the ground only after the direction has been chosen, `RangeKeeping.Probe` and `FleeState` never ask. `AiSight` met the same fault for sight and looks along the walkability grids instead (`WaterSight`, `HasWaterClearance`). Checked on master `d07c5f99f`; read the chain again before you change it.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one answer to "is this way open".** What closes a way for a body is told in one place in `Steering`, for walkers and for swimmers; `OpenDirection` asks it for every direction it tries, and `AiSight` for its clearance if the question is the same. A swimmer's way is closed by what its own grid closes: land, tiers it does not live in, cliffs, structures.
- **D2, no caller decides afterwards.** `RangeKeeping`, `PackSpreading`, `FleeState` and `ChaseState` hand over the body and take the answer; no caller asks the ground a second time.
- **D3, a walker moves as it did.** For land monsters every direction found stays bit for bit the same, except where `RangeKeeping.Circle` stood still because the first way led onto ground it cannot stand on: it now takes the next open one.
- **D4, a swimmer stays in its water.** It circles, backs off and flees inside the tiers it lives in, and stands only when all five directions are closed.

## Tasks

1. Tests first, red on the old code, in a real `ChunkWorld2D` lake: a `drift_jelly` on a deep tile with a swimming player in its band changes its place over the ticks and stays in its tiers; with the player too near it backs off; a fleeing `piranha_slime` leaves; one at the shore circles along it and never pushes against it; a land caster at a lake takes the other side.
2. The change, and the recorded fight of the existing tests unchanged (D3).
3. Measure: the AI benchmarks before and after. No allocation, and no more than 3 % on a world full of land monsters.

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111). No partial file as a split. No compatibility with older versions.
- Deterministic: fixed constants, no trigonometry. No allocation on the tick.
- Prompt 228 (how fights feel) comes later and touches `Fighting/`: keep names stable.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- The tests above are red on the old code, listed in the pull request.
- Benchmark figures before and after in the pull request.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/engine/Carbon.AI.Tests -c Release
dotnet test tests/engine/Carbon.Creatures.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Which water monsters live where, their numbers and their attacks.
- The terrain raycast itself, projectiles over water.
