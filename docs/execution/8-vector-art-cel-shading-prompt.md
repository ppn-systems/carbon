# Prompt #8 — Automatic cel-shading (vertical light gradient + rim highlight) for all vector art

## Findings & Evidence
- Verified (screenshots `docs/screenshots/monsters_showcase.png`, `hero_bodies.png`, `items_showcase.png`): every shape is a single flat colour + dark outline; no form shading, so characters/monsters/items read flat.
- Verified: `CvgShapeDto` (`desktop/Carbon.Desktop.Rendering/VectorArt/Dtos/CvgShapeDto.cs:7-26`) has only `Color`, `OutlineColor`, `OutlineThickness` — no gradient/shade field. A scan of `resources/art/**/*.cvg.json` finds no `gradient` key.
- Verified: the vertex format already carries per-vertex colour (`VertexColor`, `graphics/Carbon.Graphics.Batching/Geometry/GeometryBatch.cs:28-33,174-176`), but the public fill API takes one colour per primitive (`FillTriangle :166`, `FillConvexPolygon :293`). `FillRadialGradient` (`:259`) proves multi-colour fills are supported.
- Decision: one renderer-level shading pass lifts all 17 monsters, 2 hero rigs, NPCs and 95 items at once, without hand-editing every JSON.

> Scope: `graphics/Carbon.Graphics.Batching/`, `desktop/Carbon.Desktop.Rendering/VectorArt/`, `resources/art/` (opt-out flags only), `tests/graphics/`, `tests/desktop/`.

=== PROMPT START ===

# ROLE
Client Rendering Engineer (vector art pipeline).

# GOAL
Every filled rig/item shape is drawn with HARD-STEPPED cel shading in 3 bands (top 30% = colour lightened 14%, middle 45% = base, bottom 25% = colour darkened 20%) — no smooth gradient, because the owner's target look is crisp pixel art (see prompt #11) plus an optional thin top rim highlight, giving cel-shaded volume. Light direction is fixed "from top" in screen space (not rotated with mirroring). Props/terrain/structures are untouched.

# TASKS
1. `GeometryBatch`: add the banded fill below; implement as `FillConvexPolygonBanded(pts, light, mid, dark, lightFrac=0.30f, darkFrac=0.25f)`: clip the convex polygon against two horizontal lines and fill the three convex slices with flat colours (still convex → existing triangulation). Zero allocation (stackalloc ≤ 16 verts). Existing methods unchanged.
2. Add `desktop/Carbon.Desktop.Rendering/VectorArt/ShadeRamp.cs`: `static (ColorRgba Top, ColorRgba Bottom) For(ColorRgba baseColor, float strength = 1f)` (lighten 14%·s, darken 20%·s, alpha preserved; near-black (< 0.08 luminance) and near-white (> 0.92) colours get half strength so outlines/eyes stay crisp).
3. In the rig renderer (`VectorRigRenderer`) and item renderer (`CompiledItemVectorArt` draw path), route `ellipse`, `polygon`, `capsule`, `rect`, `circle`, `triangle` fills through the gradient fill. `line`, `ring` and outlines stay flat. Gradient is computed in world space after the bone transform so animation keeps the light on top.
4. Add optional DTO field `shade` (float, default 1.0; 0 disables) to `CvgShapeDto` and a rig/item-level `shade` default; regenerate `CvgJsonContext` as needed. Do NOT edit existing JSON except to set `shade: 0` on eyes/glow shapes if they visibly muddy — list any such edits in the PR.
5. Rim highlight: for shapes with `Ry`/`H` ≥ 4 units, draw a 0.8-unit line along the top 40% of the outline at the Top colour lightened another 20%, alpha 0.6. Guard behind a graphics-quality flag if one exists (off at lowest).
6. Regenerate showcase images using the existing capture tooling (`desktop/Carbon.Desktop/Capture/ArtShowcaseRunner.cs`, `HeroBodySheet.cs`) and commit updated `docs/screenshots/monsters_showcase.png`, `hero_bodies.png`, `items_showcase.png` if headless capture works in the container; if not, open an issue stating why and skip.
7. Tests:
   - `tests/graphics/...`: `FillConvexPolygonBanded_Square_ProducesThreeSlicesWithExpectedColors` and `FillConvexPolygonBanded_SliceAreasSumToPolygonArea`.
   - `tests/desktop/.../ShadeRampTests.cs`: `For_MidGrey_TopIsLighterBottomIsDarker`, `For_StrengthZero_ReturnsBaseBoth`, `For_NearBlack_UsesHalfStrength`, `For_PreservesAlpha`.

# CONSTRAINTS
- `graphics/` must not reference `desktop/`/`server/`. No server/contracts/engine changes.
- No per-frame allocations; vertex count increase ≤ 15% for a full monster rig (measure on `rock_golem` and report numbers in PR).
- Follow `csharp-style`, `performance-aot`, `carbon-engine-ecs`, `testing-style`, `review-gates`. Zero warnings. Never ask; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] New GeometryBatch methods + `ShadeRamp` exist; 6 named tests pass.
- [ ] `shade` field parsed; `shade: 0` reproduces previous flat output.
- [ ] Art validation tests (`RasterImagesFound == 0`, all `.cvg.json` load) still pass.
- [ ] `dotnet build` + `dotnet test` for `tests/Carbon.Graphics.Tests.slnx` and `tests/Carbon.Desktop.Tests.slnx` (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/8]`; draft PR to `master` with vertex-count numbers and screenshots (or issue link).

=== PROMPT END ===
