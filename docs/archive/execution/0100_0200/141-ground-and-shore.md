# 141 — Ground of real pixels: dithered fields, tufted borders, clustered plants that move, a living shoreline

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/ChunkGeometryBaker.Surface.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/ShorelineBaker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/BiomeBorderBaker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/TerrainSurface.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/TerrainShader.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/ChunkTerrainRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/AmbientAnimator.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/ShoreFoamRenderer.cs`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/VectorMeshBaker.cs`
> - `desktop/Carbon.Desktop.VectorArt/Biomes/**`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/Biomes/**`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/CvgShapeDto.cs`
> - `graphics/Carbon.Graphics.Batching/Shaders/BuiltinShaders.cs`
> - `graphics/Carbon.Graphics.Batching/Procedural/ChunkMeshBuilder.cs`
> - `resources/art/biomes/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

The ground fills most of every frame and is the weakest picture in the game: airbrush gradients under crisp pixels, sand melting into grass over several tiles (river_trunk.png), tufts sprinkled evenly, ruler-straight water edges and target-like rings on the water that look like UI (shallow_water.png). The coordinator's note holds; the cause is one gradient quad per tile with averaged corner colours and one decal chance per tile.

Found by looking at captures of master `7c9afba8` at 1600x900 on High, and by reading the code. Several prompts of this look run at the same time and share no file on purpose: keep to your paths, append to shared lists instead of reordering them, and merge `origin/master` before the last gate.

## The look

Ten rules every prompt of this round follows. Prompt 138 writes them down as `docs/art/look.md`.

NAME: "Warm lantern, night glass". A crisp pixel world under one upper-left light; calm dark glass with one ember accent over it. It extends `docs/art/hud-ui.md` (night glass) and keeps ADR-051 (pixel grid) and ADR-068 (night darkness).

1. TWO LAYERS, NEVER MIXED. World = square art pixels on one grid (one art pixel = GeometryBatch.MinLineThickness, about 1.5 world units at 900p): figures, items, plants, tiles, shadows on the ground, hit effects. Smooth = panels, text, light map, fog, vignette. No smooth circle or thin vector line on a figure or on the ground; build it from cells, or from an ellipse with a hard edge.
2. LIGHT COMES FROM THE UPPER LEFT. Highlight on top and left, shade on bottom and right, also when a figure is mirrored. The ground shadow is blue-violet #121628, never pure black.
3. SHADE BY HUE. Light bands turn to warm yellow, dark bands to blue-violet. Every material has at most 3 values plus outline.
4. OUTLINE. Figures, items and props have a one-pixel near-black outline (#0F172A or #141824). Rarity, forge and element colour never replace it; they sit outside it or in the highlights.
5. PALETTE. UI: glass #0B0F18, hairline white alpha 30, ember #D67A3E (the action or the active thing), text #ECF0F5, muted #98A3B4, brass #E0CA98, good #60A880, warning #BE9C62, bad #BC4C52. World: saturated focus (fire #FF9A3C, waystone #6FC8FF) on calm ground. Rarity: #5CB868, #4C92E6, #B068E2, #EEA034.
6. SILHOUETTE FIRST. Species, armour piece, icon and skill are told apart in solid black at game size. Colour alone never carries meaning.
7. EMPTY SPACE IS CALM, DETAIL COMES IN CLUSTERS. No evenly scattered marks: groups with bare ground between them. One focal point per screen; the HUD never outshines it.
8. MOTION HAS WEIGHT. Anticipate, strike, settle. UI enters in 160-220 ms (ease-out-back, s = 1.4) and leaves in 110-150 ms (ease-in). Positions snap to whole pixels. ReduceMotion stops slides, scaling, bounce and kicks and leaves fades; nature's sway of up to 2 art pixels stays. ReduceFlashes scales white flashes to 35 % and turns pulses into a steady state.
9. SHAPE OF THE UI. One plate, one text scale set (UiMetrics), 8 px grid, right edges at vw-16. Meaning is a 3 px bar on the left or under a cell, never a coloured full outline. No ornament.
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new full-screen pass, no new draw call per frame, at most +0.3 ms CPU p50 per prompt on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change. Edit only your own paths; scenarios.txt, the localization files, catalog.cvg.json and docs/art get only your own appended lines. WorldSceneRenderer.cs belongs to prompt 146; others may change only the one call line their prompt names. Start from a master that already holds the branches your prompt names. English and Vietnamese at 1280x720 must fit.

## Decisions

The owner's coordinator decided the following. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the PR.

- New TerrainShader in Rendering/World/Terrain replaces CreateColorShader in ChunkTerrainRenderer. The chunk vertex already has a z that is always 0; it becomes a mark and is never passed to gl_Position: -1 = ground, 0 = fixed shape, 0 to 1 = how far the vertex bends in the wind.
- Ground mark, fragment shader: read the world size of a fragment from dFdx of the world position; cell = floor(world / size), size at least 1.0 or else 1.5. Quantise brightness (not each channel, which would give coloured noise) to steps of 1/26 with a 4x4 Bayer matrix on the cell and scale the colour by the new brightness. The gradient becomes flat areas with a dithered seam that is fixed to the world and does not swim. Water uses steps of 1/20.
- Wind, vertex shader: x offset = weight x 2.4 world units x (0.7 x WindField strength + 0.5 x sin(time x 2.3 + x x 0.031 + y x 0.017)), rounded to whole art pixels. In biome art only grass blades, reeds and flower heads bend: their upper vertices get weight 1, feet 0 (new boolean 'bend' on a decal shape). Time and strength arrive through one new call in WorldSceneRenderer.DrawTerrainPass, the only line this prompt changes there. Low: strength 0.
- Land borders: corner colours no longer average different land biomes. Every tile keeps its own colour and the receiving tile draws the stronger neighbour's spill inside its own cell. Strength, high to low: snow, grass, forest, swamp, sand, rock, ash. Spill along each shared edge: a solid strip whose depth is 2 to 10 units in hashed 4-unit steps, 5 to 9 tufts 2 to 4 units wide on it, then 2 to 4 loose 2x2 specks up to 16 units in. Grass-like biomes get a 2-unit shade (x0.75) on the south side; sand gets none. The same biome at the same height still blends as now.
- Bake order in Bake(): all ground tiles, then borders and shore, then decals, cliffs and structures. Keep CornerColor and its signature, because the cliff code calls it.
- Shoreline: along every land and water edge, 45 degree cuts included, 8 segments of 4 units push the edge into the land by 0, 2 or 4 units by a hash; neighbours differ by at most 2. From land to water: wet band 6 units at x0.72 with a hard edge instead of the cubic darkening; 2-unit lip #1F4E5E alpha 150 on north banks; 2-unit pale edge #BFE6E2 alpha 180; shelf 8 units #6CC0C4 alpha 115.
- Foam: RippleSpot gets the two end points of the real shore segment. DrawShoreFoam draws at most 4 squares of 2x2 units per tile, #EAF8FF, running 6 units toward the edge over 1900 ms (ease-out) and fading over 1300 ms, phase from world x+y so one wave runs along the coast. The two straight strokes go away.
- Water: delete the ring decal (shallow_water detailVariants[2]) and turn variant 0 into broken 2-unit glints. Add lily pads (#3F7F4A, light #6FAE58) and reed clumps as shore decals.
- Clusters: a decal layer may name a field: its chance is multiplied by 0 where the mid noise is under -0.1, by 1 around 0.2 and by 2.5 over 0.45. Grass tufts, flowers and litter use it, so fields have bare calm areas and rich patches. Lower the total: about 30 % fewer decals than now per chunk. The tiny skulls and bones in lush_plains and beach_sand drop from chance 0.05 to 0.01.
- Forest floor (ancient_forest): in cluster centres add ferns 14x10 units (#2F6B3A, light #58964A), a moss patch, roots and a fallen branch, so a place without a tree is not empty. Tundra: drift strokes from 0.24 to 0.10, as 3-step crescents grouped in bands. Ashland: ember seams become branching fissures, rim #7A2A12, core #FF7A1F, heart #FFD25A, instead of loose sticks.
- Split first: ShorelineBaker and BiomeBorderBaker beside ChunkGeometryBaker.Surface, ShoreFoamRenderer out of AmbientAnimator.
- Limits: vertices per chunk at most +25 %, bake time at most +1.5 ms by the [Terrain] line, no per-frame CPU beyond the foam.

## Tasks

1. Do the split first, as its own commit without any change of look, and prove it with an unchanged capture or the existing tests.
2. Build every decision, in an order that keeps each commit green.
3. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after: river_trunk, shallow_water, lush_plains, ancient_forest, frozen_tundra, volcanic_ashland, beach_sand, dune_desert, macro_spawn, forest_night, each on High and Low; two captures 1 s apart for wind and foam; one pair 40 units apart to show that the dither stays with the world. The [Terrain] line before and after. Tests: two chunks agree on every shared border and shore step; no ring decal is left. Put pairs that show the result under `docs/screenshots/ground-and-shore/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
4. Update the documents that describe the changed look, and both languages for each new text.

## Constraints

- One responsibility per class. Split a large type into types with names of their own, not into more partial files. A rule or number stands in one place.
- No path, field, fallback or setting stays for an older version.
- No allocation per frame, no new package, no picture painted by hand, no wire or server change.
- The Low preset costs no more than before. Reduced motion and reduced flashes are respected; the setting `ReduceMotion` comes with prompt 138. Before it is on your base, read the value through one property that defaults to off.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each rule and limit a test can show has one that fails when it is broken; the look is shown by capture pairs you looked at.
- [ ] Frame figures before and after (`CARBON_FRAME_STATS=360`) are in the PR.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the other prompts of this look own (138 to 151).
