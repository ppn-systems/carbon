# ADR-049: Entity Jump & Cliff Traversal (Replacing Procedural Cliff Ramps)

- **Date**: 2026-11-30
- **Status**: Accepted
- **Amends**:
  - [ADR-032](ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md) (adds `TerrainMask.Grounded` alongside terrain & water collider masks)
  - [ADR-039](ADR-039-no-save-compatibility-before-release.md) (bumps `WireProtocol.Version` to 10)
- **Scope**: `contracts/`, `engine/Carbon.Physics`, `engine/Carbon.Maps`, `engine/Carbon.Simulation`, `engine/Carbon.Prediction`, `engine/Carbon.AI`, `server/`, `desktop/`, `resources/localization/`, `tests/`

## Context

1. Procedural cliff ramps (`TopographyRules.ResolveProceduralRamp`) created visual and UX tension across organic noise plateaus: sparse spacing left players searching long cliff runs for stairs, while dense spacing placed cramped ramps side by side.
2. Letting players (`Space` key) and land-capable AI entities (`Monsters`) jump across single-level (`±1 HeightLevel`) cliff edges removes procedural cliff stairs completely, giving players unrestricted vertical exploration while keeping steep (`>= 2` levels) drops, solid structures, props, and deep ocean impassable as intended.

## Decision

1. **D1 — Retire Procedural Cliff Stairs (`TopographyRules` / `ChunkGeometryBaker`)**:
   - Remove procedural cliff stair generation (`ResolveProceduralRamp` and `BakeTileRamps`) so terrain cliffs form clean, uninterrupted rock contours.
   - `TileWalkabilityGrid.CanTraverse` blocks walking across `fromHeight != toHeight` unless a collider is airborne (`TerrainMask.IsJumping` when `TerrainMask.Grounded` is cleared) (`|Δh| <= 1`) or an explicit bridge/structure ramp allows stepping.

2. **D2 — Authoritative Jump Simulation & Physics (`Carbon.Physics` / `Carbon.Simulation` / `Carbon.Prediction`)**:
   - `TerrainMask.Grounded` (`1U << 31`) is set by default and cleared while airborne (`IsJumping`). During a jump, single-step cliff height transitions (`|fromHeight - toHeight| <= 1`) are traversable in `WorldCollision` and `TileWalkabilityGrid`, while solid tiles, tree trunks, boulders, walls, and deep-water depth rules still apply.
   - `JumpComponent` (blittable ECS struct) and `JumpSystem` track elapsed jump progress, duration (`0.46s`), peak height (`26f` world px), parabolic `VisualHeight = PeakHeight * 4 * t * (1 - t)`, post-landing cooldown (`0.12s`), and `Collider2D.Mask` bit updates cleanly with zero hot-path heap allocations.
   - `PredictionReconciler` records and replays the `Jump` input bit deterministically for client-side prediction.

3. **D3 — AI Cliff-Jumping Navigation (`Carbon.AI`)**:
   - Land AI actors resolve A* navigation paths with `TerrainMask.Grounded` cleared so paths naturally route up and down `±1` cliffs.
   - During active movement (`Chase`, `Patrol`, `Flee`, `ReturnHome`), `AiStateMachine` / `AiNavigationSteerer` probes ahead along the steering direction and triggers `JumpSystem.TryStartJump` whenever the actor is about to step across a `±1 HeightLevel` cliff transition. Water-bound creatures stay water-bound (`!IsWaterBound`).

4. **D4 — Input Rebind (`Space` = Jump) & Wire Protocol (`WireProtocol.Version = 10`)**:
   - `EntityMoveInput` adds `[SerializeOrder(4)] bool Jump`.
   - `EntityDeltaBatch` adds `[SerializeOrder(10)] ReadOnlyMemory<float> JumpHeights` backed by `DeltaColumns` so observers render airborne arcs and ground-anchored shadows for jumping players and monsters.
   - Desktop binds `Key.Space` exclusively to `JumpPressed` (removing `Space` from primary attack, which uses left click `LMB`) and updates `resources/localization/en.ini` & `vi.ini` plus `SettingsModalWidget` (`Controls`).

## Amendment (2026-12-24): the ramp rules are removed

D1 removed the procedural stairs but kept the rules that read a ramp, and nothing has set one since. The ramp registry, `RampDirection`, `TileWalkability.WalkableRamp` and `CliffAutotiler.CanStepAcross` are deleted. A walker never moves between two height levels; a jumping collider crosses one level, as before.
