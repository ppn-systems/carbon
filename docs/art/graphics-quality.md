# Graphics Quality: Techniques & Rules

Vector-only 2.5D rendering pipeline targeting integrated GPUs and Mesa llvmpipe ([ADR-041](../adr/ADR-041-world-light-map-and-single-post-pass.md), [ADR-005](../adr/ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md)).

## 1. Techniques & Chosen Approach

- **Lighting**: Half-resolution screen-space light map cleared to hourly ambient colour, additive `PointLight` triangle fans (stored at half brightness for up to 2× overbright), multiplied over the world in one composite pass.
- **Grading, Bloom, Vignette**: Analytic hourly lift/gain/contrast/saturation (`TimeOfDayGrading`), 12-tap bilinear bloom from the light map's overbright channel, radial `smoothstep` vignette, and half-LSB dither — all inside the single composite shader.
- **Shadows**: A hard-edged contact ellipse in two steps plus the hourly skewed sun shadow, drawn before Y-sorted props, for figures, drops, bushes, rocks and festival decorations. Houses cast a skewed ground shadow from the same sun; Low draws a fixed strip and freezes chimney smoke.
- **Ground marks** (`GroundPass`): markers, loot rings and danger zones lie flat (height 0.42 of width) in one-art-pixel cells under every body. A villager shows a lower half ring only within talking reach; the player four short arcs; the locked monster two rings. Danger zones keep their true circle or wedge, with a dashed drifting rim, a fill that meets the rim at the hit, a pale rim for the last 150 ms and a 90 ms white strike flash (35 % with `Reduce Flashes`).
- **Status glyphs** (`ActorStatusPainter`): flames, bubbles, drops, crystals and stars with a dark outline and two frames, at most 30 quads a figure.
- **Loot** (`LootDropRenderer`): rarity shows as ring, beam height and motes; a legendary adds a turning star and a locked drop is grey. A fresh drop arcs and bounces (`LootDropTracker`). `Reduce Motion` holds drops, dashes and stars still; `Low` draws plain rims, rings and one beam quad.
- **Foliage, Water & Weather**: Deterministic wind-swayed canopies (`f(time, pos, weather)`), vertex-baked depth tints ([ADR-032](../adr/ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md)) with shoreline foam/caustics, two-triangle rain streaks, and glowing firefly `PointLight`s.

- **Biome mood** (`BiomeMoods`): the ground under the player multiplies the hour's grade (gain 0.92–1.08, saturation 0.85–1.12, lift) and the ambient light, cross-faded over 2 s; a new group must be sampled twice before it counts, so a border does not flicker. Gain, lift and ambient tint fade to no change at night, so every biome night is as dark as ADR-068 sets it. Plains, savanna and coast are neutral; forest and jungle deep green; swamp green and washed out; desert and mesa warm; tundra and alpine cold blue; ashland red-brown.
- **Biome haze** (`BiomeHaze`): swamp 04:00–08:00 and at night, desert at noon, ashland always; at most 40 soft patches, none stacked, opacity at most 0.18, drawn under everything that stands. Off on `Low`. Forest leaves and plains pollen are a light particle layer (a third of the budget).
- **Living wilds** (`Wilds`, prompt 149): willow, snow pine, dead tree, palm and boulder have three palettes, and willow, pine, oak and birch have more than one crown; the crown (not the trunk, collision or hide radius) is 0.86, 1.0 or 1.14 times its size by position, with a slight tint. On `Medium` and `High` one patch of shade with a leafy edge, fallen leaves and sometimes two ferns lie under a tree (in place of its own oval shadow); moon pools (at most 10, gone at new moon, under rain, in caves and under water) and breathing mushrooms or forest flowers (at most 10, steady with `Reduce Flashes`) go into the light map; fireflies flash in groups near bushes and water (with `Reduce Flashes` a few stay lit instead); butterflies by day, fish in shallow water and one pair of eyes in a dark bush move as pure functions of time, seed and place and startle from the player. `Low` keeps the tree variants and the firefly squares only.
- **Lightning** (`LightningImpulse`): a landed strike raises the ambient light up to 35 % for 120 ms (none beyond 40 tiles, at most once in 1.5 s) and shakes the camera within 12 tiles. `Reduce Flashes` turns the brightening off and softens the thunderstorm flashes to 35 %; `Screen Shake` off removes the shake.

## 2. Binding Rules

1. **Cosmetic only**: Visual settings never affect gameplay or reach the server.
2. **One composite pass**: Grading, vignette, and bloom share one shader pass; never add extra full-screen passes.
3. **Lights in light map**: All glows use `PointLight`, never additive sprites over lit scenes.
4. **Draw calls hold**: Move geometry into existing batches; do not raise per-frame draw counts.
5. **Zero steady-state allocation**: Reuse offscreen targets per viewport size, spans, and cached uniforms.
6. **Presets via `PostPassPlan`**: `Low` (no offscreen passes), `Medium` (+ light map, grading, vignette), `High` (+ bloom).
7. **Default by GPU (`GraphicsQualityPolicy.DefaultFor`)**: Software → `Low`, integrated → `Medium`, discrete → `High` (`settings.ini` and `CARBON_GRAPHICS_QUALITY` override).
8. **Measure**: Visual PRs include 1280×720 captures (`day`, `dusk`, `night`, `rain`, `water`, `village`, `village_night`, `abyss`) and `CARBON_FRAME_STATS=360` before/after rows (baseline: 9–12 draws/frame, 2.7–5.1 ms CPU p50 on llvmpipe).
