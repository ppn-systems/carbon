# Graphics Quality: Techniques & Rules

Vector-only 2.5D rendering pipeline targeting integrated GPUs and Mesa llvmpipe ([ADR-041](../adr/ADR-041-world-light-map-and-single-post-pass.md), [ADR-005](../adr/ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md)).

## 1. Techniques & Chosen Approach

- **Lighting**: Half-resolution screen-space light map cleared to hourly ambient colour, additive `PointLight` triangle fans (stored at half brightness for up to 2× overbright), multiplied over the world in one composite pass.
- **Grading, Bloom, Vignette**: Analytic hourly lift/gain/contrast/saturation (`TimeOfDayGrading`), 12-tap bilinear bloom from the light map's overbright channel, radial `smoothstep` vignette, and half-LSB dither — all inside the single composite shader.
- **Shadows**: Flattened radial contact shadow + hourly skewed sun shadow drawn before Y-sorted props. Houses cast a skewed ground shadow from the same sun; Low draws a fixed strip and freezes chimney smoke.
- **Foliage, Water & Weather**: Deterministic wind-swayed canopies (`f(time, pos, weather)`), vertex-baked depth tints ([ADR-032](../adr/ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md)) with shoreline foam/caustics, two-triangle rain streaks, and glowing firefly `PointLight`s.

## 2. Binding Rules

1. **Cosmetic only**: Visual settings never affect gameplay or reach the server.
2. **One composite pass**: Grading, vignette, and bloom share one shader pass; never add extra full-screen passes.
3. **Lights in light map**: All glows use `PointLight`, never additive sprites over lit scenes.
4. **Draw calls hold**: Move geometry into existing batches; do not raise per-frame draw counts.
5. **Zero steady-state allocation**: Reuse offscreen targets per viewport size, spans, and cached uniforms.
6. **Presets via `PostPassPlan`**: `Low` (no offscreen passes), `Medium` (+ light map, grading, vignette), `High` (+ bloom).
7. **Default by GPU (`GraphicsQualityPolicy.DefaultFor`)**: Software → `Low`, integrated → `Medium`, discrete → `High` (`settings.ini` and `CARBON_GRAPHICS_QUALITY` override).
8. **Measure**: Visual PRs include 1280×720 captures (`day`, `dusk`, `night`, `rain`, `water`, `village`, `village_night`, `abyss`) and `CARBON_FRAME_STATS=360` before/after rows (baseline: 9–12 draws/frame, 2.7–5.1 ms CPU p50 on llvmpipe).
