# 263 — A shore worth walking along

> **Type:** feat
> **Scope:** `desktop` (one rule moves to `engine`)
> **Depends on:** none
> **ADR:** none (ADR-051 and ADR-032 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/ShorelineBaker.cs`, `desktop/Carbon.Desktop.Rendering/World/Terrain/BiomeBorderBaker.cs`, `desktop/Carbon.Desktop.Rendering/World/Terrain/CliffBaker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/ChunkGeometryBaker.cs`, `desktop/Carbon.Desktop.Rendering/World/Terrain/ChunkGroundSampler.cs`, `desktop/Carbon.Desktop.Rendering/World/Terrain/ChunkTerrainRenderer.cs`, `desktop/Carbon.Desktop.Rendering/World/Terrain/TerrainSurface.cs`, `desktop/Carbon.Desktop.Rendering/World/Terrain/WadingRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/Shores/**`, `desktop/Carbon.Desktop.Rendering/World/Terrain/Seams/**`, `desktop/Carbon.Desktop.Rendering/World/Terrain/Cliffs/**` (new)
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/ShoreFoamRenderer.cs`, `desktop/Carbon.Desktop.Rendering/Atmospherics/AmbientAnimator.cs`
> - `engine/Carbon.Maps/Topography/**`, `engine/Carbon.Maps/Streaming/WorldCollision.cs` (the chamfer rule only)
> - `tests/desktop/**`, `tests/engine/Carbon.Maps.Tests/**`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StructureNeighbours.cs` (the water check only)
> - `tools/screenshots/scenarios.txt` (new lines only)
> - `docs/art/look.md`, `docs/art/graphics-quality.md`, `docs/screenshots/**`

## Context

Where two grounds meet, the picture shows the grid. Seen in captures and read on the newest master (a tile is 32 world units, about 21 art pixels):

- Coasts are long straight runs at 90 and 45 degrees. `ShorelineBaker.Step` pushes the water 0, 2 or 4 units into the land per 4 unit segment, under 3 art pixels and only one way; the bands keep their widths.
- Every shore is built the same, whatever the land is: 6 units of the land colour at 72 % (`WetShade`), a dark lip on banks that face south, a pale edge of 2 units, a shelf of 8. A sand beach gets the brown bank and dark edge of a meadow.
- The foam is up to 4 squares of 2 units per tile (`ShoreFoamRenderer`, run 1.9 s, fade 1.3 s), so no line comes and goes.
- A seam between land biomes (savanna, grass, forest) is a straight line with evenly spaced comb teeth: `BiomeBorderBaker` lays a strip 2, 6 or 10 units deep from the stronger side only, and puts 5 to 9 tufts per tile side, each in its own equal slot.
- `ShorelineBaker` (411 lines) decides which edges are shores, shapes the line, paints it and collects foam spots. `CliffBaker` (542) holds rock colours, stones, foot shade, ledge sides, corners, faces, curtains and splashes.
- Rules that stand twice: the chamfered corner (`CliffBaker.IsChamfered`, `WorldCollision.TryGetChamfer`); what water is (`TerrainSurface.IsWater`, `WaterWading.IsWater`); the shelf colour (150, 206, 204) in `ChunkGroundSampler` and `WadingRenderer`; the "which way is side n" table in two bakers. (`CliffBaker.Hash` and `TerrainSurface.Hash` give different numbers: they are two rules, not one twice.)
- What bounds the line: shallow water does not collide, a walker crosses it freely. `GetWaterDepth` grows with the distance from dry land, and `WadingRenderer` treats a depth up to 0.02, about 5.4 units, as dry. So land drawn up to that far into water does not contradict what the figure does (except where deep water lies within two tiles: there the depth is large at the tile edge already, and that stays); water drawn into land has no wading under it (4 units today), so it may go barely further. The depth is sampled at the collider's centre while the feet are drawn one radius south of it (`ActorFooting`); that stays as it is. Land biomes beside each other are equally walkable unless a tile is solid; only the walking speed differs.
- The half-tile cut of a convex corner (`IsCut`) already leaves the tile edge much further. It stays the one exception.
- A chunk mesh is baked once; a vertex is 16 bytes. `ChunkTerrainRenderer` prints `[Terrain]` bake time and vertices per chunk, which `tools/screenshots` echoes.
- The scenario `beach_sand` shows no water, and no scenario aims at a snow, rock or volcanic shore.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

Ten rules every prompt of this round follows. They stand in `docs/art/look.md` as well.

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
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new draw call per frame, at most +0.3 ms CPU p50 on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

All sizes are art pixels of 1.5 world units on a grid fixed to the world, whatever the window size. A tile is no whole number of them (21⅓): a pixel that crosses the edge of a cell is cut there, and each cell bakes its own part, because the chunk drawn next covers what reaches out.

- **D1, one waterline.** One pure function of world position says how far the drawn line lies from the tile edge or from the cut: between 3 into the land and 3 into the water (4.5 units each, inside the bound above). Two waves, about 4 tiles and 1.5 tiles long, and a jitter of 1; no step larger than 1 between neighbouring pixels. A convex corner that is not cut is rounded inside the same bound. Where deep water lies within two tiles the line never goes into the water, so nobody wades on drawn land. Floes, ice rim and stones lie under a wading figure; that is fine. The land bake, the water bake and the foam all ask this function; `Step`, `StepAt` and `PaleCentre` are deleted.
- **D2, the bands wander far more than the line.** The inner end of the dry and damp bands and the outer end of the shallows swing on their own, longer waves (table: from–to), so no band runs parallel to a tile edge for more than two tiles.
- **D3, the land decides the shore.** Widths from the water's edge inland, then into the water:

| Shore (biomes) | On land | In water | Foam |
| :-- | :-- | :-- | :-- |
| Sand (beach, desert) | wet sand `#A89070` 2–4, damp `#C2AB80` 3–10, then dry ground; no bank, no lip | clear shallows `#9FD6CC` 4–10, then the shelf | yes |
| Grass (plains, savanna, blossom, forest, jungle) | turf in clumps of 3–6 hanging 1–2 over the edge; only where water lies south of land (diagonals too, as the lip today), a face of earth `#6B5138` 3 over `#3E3140` 1 | shade `#2F6E78` 1 under the face, then the shelf | thin, at half the alpha |
| Swamp | mud `#4A4230` 3–9 with puddles; no edge line | scum `#6E7D3A` patches in clusters up to 8 out, reed clumps | none |
| Snow and ice (tundra, peaks) | snow lip `#EEF3F8` 2, blue shade `#A9C3DA` 1 | ice rim `#BFD9EA` 2–5, cracks `#8FB4CE`, a few floes | none |
| Rock (mesa, cavern) | broken ledge in the biome's cliff colours, stones of 3–6 in groups with bare stretches | dark foot 2, stones standing in the water | at the stones only |
| Volcanic | basalt `#2A2630` 3–8, lit crust `#4A4250`, rare ember cracks `#FF7A2E` in clusters | dark shallows, no turquoise | grey `#B8B0B8`, sparse |

  Light from the upper left on every lip, stone and floe. The kinds are a table of data plus a painter for each thing that only some have (reeds, floes, stones); no class per biome and no `switch` over biomes spread through the painters. No blueprint schema change. `SkyAbyss` is no land and has no shore: no line, band or foam there.
- **D4, a foam line that comes and goes.** A broken line 1 wide, in dashes of 2–8 with uneven gaps, runs 3 up to the waterline and dissolves there on the timing of `Wave`, one wave travelling along the coast; on sand it leaves the wet band one value darker just behind it. At most 8 rectangles per tile and frame. Low and `ReduceMotion`: a still, sparser line.
- **D5, seams between biomes.** The line moves both ways: up to 7 into either side, on waves of about 3 tiles (5) and 1 tile (2) with a jitter of 1, the sum held to 7. Which side is on top still comes from `Strength`, and as today only tiles at one height, not solid and of a strength above 0 take part; beyond the line lie loose patches of the other ground in clusters of 3–7, within 10, with bare stretches of at least a tile between clusters. The comb tufts and even specks are deleted. Plants of each side's own flora decals reach over the line from both sides, in clusters, each wholly inside the cell that bakes it. Low keeps the line and drops patches and plants; `DrawSpecks` gets a name that says so.
- **D6, seamless and stable.** Everything is a function of world coordinates and the tiles: the same across chunk borders, after a rebake, in any bake order.
- **D7, classes of one duty.** Shores: finding the edges; the shape of the line; the table of kinds; painting land and water; the foam spots. Seams: who gives way; the line; patches and plants. Cliffs: rock colours and stones (shared with rock shores); foot shade; sides and corners; faces; waterfalls. At most seven constructor parameters; `ShorelineBaker`, `BiomeBorderBaker` and `CliffBaker` keep no more than composing their parts, or are deleted.
- **D8, a rule stands once.** The chamfer rule moves to `engine/Carbon.Maps/Topography` and both collision and the bake ask it. `TerrainSurface.IsWater` is deleted for `WaterWading.IsWater`. The shelf colour and the table of sides stand in one place each. Shores and seams use `TerrainSurface.Hash`; the cliffs keep the numbers of their own hash, written once for the cliff classes. Cliffs look and collide exactly as before.

## Tasks

1. Before any change, a recorded run: bake time, vertices and bytes per chunk and a picture for each capture below. Add the scenarios that are missing (a fixed seed and tile for each shore kind and seam). Also a fingerprint test of the cliff meshes (plateau, chamfer, waterfall) that must not change.
2. D8 and the cliff part of D7, under the fingerprint test.
3. D1 and D6 with tests: the line stays inside its bound for every orientation and corner; over any run of four tiles it takes at least four offsets; two chunks agree at their border. Then D2, D3, D4, each with the code it replaces deleted.
4. D5 with tests: it reaches into both sides, clusters leave bare stretches, plants stay in their cell.
5. Captures, budgets, `docs/art/look.md` (a section on shores and seams) and `graphics-quality.md`.

Captures, before above and after below, at 1280x720: one shore of each of the six kinds; a diagonal coast and a one-tile islet; a river bank; savanna–grass–forest and snow–forest seams; a swamp edge; the sand shore at night, in rain and on Low; eight frames of the foam; a figure wading at a north, a south and a diagonal shore.

## Constraints

- The ten rules of The look. Tiles, collision, wading depth and wire do not change; no file under `engine/` changes what the world generates.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it (`CliffBaker.ISurroundings` has one in the tests), nothing for a later look.
- Cost, against task 1 on the same machine, three runs each: bake time of a coast chunk at most 1.3 times; vertices and bytes of a coast chunk at most 1.5 times, and of the `[Terrain]` average over a scene at most 1.25 times; `frame-budgets.json` is not raised; no new draw call, no allocation per frame, at most +0.3 ms CPU p50.
- Not the sky, clouds, rim or abyss (another branch is at them). `WorldSceneRenderer*` only as a small caller edit.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The line, bound, chunk-border and seam tests of tasks 3 and 4 pass, and each fails when its change is reverted.
- [ ] The cliff fingerprint of task 1 did not change.
- [ ] `git grep -nE "PaleCentre|StepAt|TerrainSurface\.IsWater" -- desktop tests` finds nothing, and the chamfer condition stands once, in `engine/`.
- [ ] No class under `Shores/`, `Seams/` and `Cliffs/`, no other new one and none left of the three bakers has more than 250 lines.
- [ ] Every capture is in the pull request, before and after; no sand shore shows a bank or a dark lip.
- [ ] Bake time, vertices, bytes and frame figures before and after are in the pull request and inside the limits.
- [ ] Tests whose subject changed (the steps of the line, spill into the weaker side only, the squares of the foam and their layout) are listed with what replaces them; no other assertion got weaker.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The wading ring and wake, boats and fishing, the water's glints and depth colours, underwater.
- New tiles, height at a shore, what the generator puts where, the minimap.
- The look of cliffs and waterfalls. Faults you find: list them in the pull request, do not repair them.
