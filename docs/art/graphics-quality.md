# Graphics Quality: Techniques & Rules

Vector-only 2.5D rendering pipeline targeting integrated GPUs and Mesa llvmpipe ([ADR-041](../adr/ADR-041-world-light-map-and-single-post-pass.md), [ADR-005](../adr/ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md)).

## 1. Techniques & Chosen Approach

- **Lighting**: Half-resolution screen-space light map cleared to hourly ambient colour, additive `PointLight` triangle fans (stored at half brightness for up to 2× overbright), multiplied over the world in one composite pass.
- **Grading, Bloom, Vignette**: Analytic hourly lift/gain/contrast/saturation (`TimeOfDayGrading`), 12-tap bilinear bloom from the light map's overbright channel, radial `smoothstep` vignette, and half-LSB dither — all inside the single composite shader.
- **Shadows**: Flattened radial contact shadow + hourly skewed sun shadow drawn before Y-sorted props. Houses cast a skewed ground shadow from the same sun; Low draws a fixed strip and freezes chimney smoke.
- **Ground**: Corner colours blend within one land biome only; the stronger neighbour (snow, grass, forest, swamp, sand, rock, ash) spills into the weaker cell as a ragged strip with tufts and loose specks (`Low` leaves the specks out). The terrain shader quantises ground brightness into steps with a 4×4 ordered dither on a world-aligned art-pixel grid, so the pattern stays on the ground when the camera moves.
- **Shores**: Every land–water edge is pushed into the land by hashed 4-unit segments, with a wet band, a dark lip on north banks, a pale water edge and a shallow shelf, all baked into the chunk. Foam is at most four small squares per tile running onto that edge; `Low` draws them standing still.
- **Foliage, Water & Weather**: Deterministic wind-swayed canopies (`f(time, pos, weather)`), grass, reeds and flower heads bent by the terrain shader (at most two art pixels, off on `Low`), vertex-baked depth tints ([ADR-032](../adr/ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md)) with caustic glints, two-triangle rain streaks, and glowing firefly `PointLight`s.

- **Biome mood** (`BiomeMoods`): the ground under the player multiplies the hour's grade (gain 0.92–1.08, saturation 0.85–1.12, lift) and the ambient light, cross-faded over 2 s; a new group must be sampled twice before it counts, so a border does not flicker. Gain, lift and ambient tint fade to no change at night, so every biome night is as dark as ADR-068 sets it. Plains, savanna and coast are neutral; forest and jungle deep green; swamp green and washed out; desert and mesa warm; tundra and alpine cold blue; ashland red-brown.
- **Biome haze** (`BiomeHaze`): swamp 04:00–08:00 and at night, desert at noon, ashland always; at most 40 soft patches, none stacked, opacity at most 0.18, drawn under everything that stands. Off on `Low`. Forest leaves and plains pollen are a light particle layer (a third of the budget).
- **Living wilds** (`Wilds`, prompt 149): willow, snow pine, dead tree, palm and boulder have three palettes, and willow, pine, oak and birch have more than one crown; the crown (not the trunk, collision or hide radius) is 0.86, 1.0 or 1.14 times its size by position, with a slight tint. On `Medium` and `High` one patch of shade with a leafy edge, fallen leaves and sometimes two ferns lie under a tree (in place of its own oval shadow); moon pools (at most 10, gone at new moon, under rain, in caves and under water) and breathing mushrooms or forest flowers (at most 10, steady with `Reduce Flashes`) go into the light map; fireflies flash in groups near bushes and water (with `Reduce Flashes` a few stay lit instead); butterflies by day, fish in shallow water and one pair of eyes in a dark bush move as pure functions of time, seed and place and startle from the player. `Low` keeps the tree variants and the firefly squares only.
- **Lightning** (`LightningImpulse`): a landed strike raises the ambient light up to 35 % for 120 ms (none beyond 40 tiles, at most once in 1.5 s) and shakes the camera within 12 tiles. `Reduce Flashes` turns the brightening off and softens the thunderstorm flashes to 35 %; `Screen Shake` off removes the shake.
- **Deep water** (ADR-032 D13): depth takes the ambient light down (`DepthLight`) instead of painting over the world; lamps, the diver's own light and the `lights` of creature rigs show wherever the water is dark, at any hour. Creature lights breathe on Medium and High and hold still on Low or with `Reduce Flashes`; shafts of daylight are Medium and High only.

## 2. Binding Rules

1. **Cosmetic only**: Visual settings never affect gameplay or reach the server.
2. **One composite pass**: Grading, vignette, and bloom share one shader pass; never add extra full-screen passes.
3. **Lights in light map**: All glows use `PointLight`, never additive sprites over lit scenes.
4. **Draw calls hold**: Move geometry into existing batches; do not raise per-frame draw counts.
5. **Zero steady-state allocation**: Reuse offscreen targets per viewport size, spans, and cached uniforms.
6. **Presets via `PostPassPlan`**: `Low` (no offscreen passes), `Medium` (+ light map, grading, vignette), `High` (+ bloom).
7. **Default by GPU (`GraphicsQualityPolicy.DefaultFor`)**: Software → `Low`, integrated → `Medium`, discrete → `High` (`settings.ini` and `CARBON_GRAPHICS_QUALITY` override).
8. **Measure**: Visual PRs include 1280×720 captures (`day`, `dusk`, `night`, `rain`, `water`, `village`, `village_night`, `abyss`) and `CARBON_FRAME_STATS=360` before/after rows (baseline: 9–12 draws/frame, 2.7–5.1 ms CPU p50 on llvmpipe).
