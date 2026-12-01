# Prompt #6 — Grass and bushes bend away when players or monsters walk through

## Findings & Evidence
- Verified: ground props are drawn with only shake + hit flash — `VectorPropRenderer.DrawGround(batch, in prop, art, shakeOffset, hitFlash)` (`desktop/Carbon.Desktop.Rendering/VectorArt/VectorPropRenderer.cs:23-28`), called from `WorldSceneRenderer.cs:378`. There is no wind sway or actor interaction for grass/bushes.
- Verified: canopies already sway via `WindField.Sway(time, position, rain, scale)` (`desktop/Carbon.Desktop.Rendering/Atmospherics/WindField.cs:45`, used at `WorldSceneRenderer.cs:405`), and `DrawCanopy` takes a `swayX` that offsets the origin (`VectorPropRenderer.cs:105,128`).
- Verified: low vegetation prop types exist: `MapPropType.Bush = 9`, `DryBush = 23`, `DuneGrass = 24` (`engine/Carbon.Maps/Props/MapPropType.cs:61,135,140`). Executor must grep the enum for any other grass/fern/flower/reed members.
- Verified: actors are collected each frame before the ground pass (`WorldSceneRenderer.cs:365`, `CollectActors`).

> Scope: `desktop/Carbon.Desktop.Rendering/`, `tests/desktop/`. Client-only, cosmetic.

=== PROMPT START ===

# ROLE
Client Rendering / Environment Artist-Engineer (Carbon desktop).

# GOAL
Low vegetation (grass, bushes, flowers, reeds) gently sways with `WindField` and bends away (up to 5 world units horizontally + skew) from any player or monster within 18 world units, recovering with a spring over ~0.4 s after they leave.

# TASKS
1. Add `desktop/Carbon.Desktop.Rendering/Atmospherics/FoliageTrample.cs`: pure static `float Bend(Vector2 propPos, ReadOnlySpan<Vector2> actorFeet, float radius = 18f, float maxBend = 5f)` returning signed horizontal bend (away from nearest actor, falloff `(1 - d/r)^2`, summed and clamped to ±maxBend).
2. Smooth it over time with a fixed-capacity per-visible-prop cache keyed by tile coordinate (preallocated, e.g. capacity 512, cleared/reused per frame; no per-frame dictionary growth) using `MeterSmoothing`-style exponential approach (time constant 0.12 s bend-in, 0.4 s recovery). If prompt #3's `MeterSmoothing` is not on master, write a local private helper.
3. Collect actor feet positions (local player, remote players, monsters, NPCs) into a pooled/preallocated span during `CollectActors` (cap 64 nearest).
4. Add `float swayX = 0f` (horizontal origin offset) to `VectorPropRenderer.DrawGround`, applied only to the TOP portion of the shape if the vector shape data allows (else whole-prop offset is acceptable — document). Apply only for low-vegetation `MapPropType`s (whitelist helper `IsTrampleable(MapPropType)`); trees/rocks/structures unchanged.
5. In `WorldSceneRenderer` pass `WindField.Sway(...) * 0.5f + smoothedBend` for trampleable ground props.
6. Respect existing graphics quality settings if a low-quality flag exists (disable trample at lowest quality).
7. Tests `tests/desktop/Carbon.Desktop.Tests/FoliageTrampleTests.cs`:
   - `Bend_ActorOnLeft_BendsRight` (> 0)
   - `Bend_ActorOutsideRadius_IsZero`
   - `Bend_ManyActors_ClampedToMax`
   - `IsTrampleable_Rock_IsFalse` and `IsTrampleable_Bush_IsTrue`

# CONSTRAINTS
- Only `desktop/Carbon.Desktop.Rendering/` and `tests/desktop/`. No engine/server/contracts changes.
- Zero per-frame heap allocations (verify with existing allocation-guard test patterns if any in `tests/desktop`).
- Follow `csharp-style`, `performance-aot`, `testing-style`, `review-gates`. Zero warnings. Never ask; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] `FoliageTrample.cs` and `IsTrampleable` exist; 5 named tests pass.
- [ ] `DrawGround` default call (no swayX) output unchanged.
- [ ] `dotnet build tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings/errors; `dotnet test` → no new failures.
- [ ] Commit `[exec/6]`; draft PR to `master`.

=== PROMPT END ===
