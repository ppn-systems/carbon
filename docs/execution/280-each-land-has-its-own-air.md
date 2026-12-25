# 280 — Each land has its own air and plants

> **Type:** feat
> **Scope:** desktop
> **Depends on:** 222, 223 part 2, 249, 254, 260
> **ADR:** none (docs/art/look.md and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/BiomeParticles.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/BiomeParticleField.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/AmbientParticleKind.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/AmbientLife.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/CanopyShade.cs`
> - `desktop/Carbon.Desktop.Rendering/World/RiftTorchRenderer.cs`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/CvgJsonContext.cs`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/ArtDocument.cs`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/ArtWord.cs`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/VectorArtCatalogLoader.cs`
> - `resources/art/biomes/**`
> - `resources/art/props/**`
> - `resources/art/monsters/**`
> - `resources/art/structures/airship_balloon.cvg.json`
> - `tools/audit/art_entries.py`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`
> - `docs/art/look.md`
> - `docs/screenshots/**`

## Context

The air of a land is noise on the lens. BiomeParticles gives snow a size of 1.4-3.2 and spores 1.6-3.0, DrawMote multiplies by 1.5, and positions live in normalised view space: squares of 2-4 art pixels slide with the camera (frozen_tundra, misty_swamp). Sand is two thin triangles. AmbientLife.DrawSky draws a bird as two lines 1.6 wide, also while the hero dives. CanopyShade.DrawShade alternates the radius 1.06/0.88 over 16 points, a star. RiftTorchRenderer lays a pool of radius 320 at 0.85, a green stain. And 40 shapes in 12 art files use keys the reader does not know (x1, y1, cx, cy, r, radius, width): cavern 2, bone_stalker 7, abyss_gazer 5, blood_bat 2, crimson_overlord 3, crypt_warden 3, death_knight 6, airship_balloon 7, toxic_spore_vent 2, palm_tree 1, bone_pile 2. CvgJsonContext ignores them in silence, so the shapes are missing or lie at 0,0.

The names in brackets are capture scenarios of `tools/screenshots/scenarios.txt`; take them first, on the base, and look at them.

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

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

- **D1.** CvgJsonContext refuses unknown keys (UnmappedMemberHandling.Disallow). One bad file is logged with its name and key and falls back as a broken file does today. The 40 shapes are written with the keys CvgShapeDto has. The art of mods follows the same rule.
- **D2.** Look at each of the 12 drawings again after D1. A shape that was never seen may not fit: move or delete it, and add no detail.
- **D3.** Particles live in the world: a grid of 160 units, position from the hash of the cell and time, drawn when in view. Standing still or walking, a flake falls the same path.
- **D4.** Sizes: one art pixel for 70 %, two (1 x 2 or 2 x 1) for 25 %, a cluster of 3 for 5 %. Count per screen: snow 90, spores 40, ash 60, petals 28, embers 24. Spores #C8E65A at alpha 150, snow #E6EEF6, ash #6B7280 with 1 in 8 #D67A3E.
- **D5.** Sand is runs of 3-9 cells in one row, broken once, 180 units/s with the wind, 14 a screen, in bands of 3 rows. WindField gives the direction.
- **D6.** Birds use BirdFlight and BirdPainter of 249: groups of 3-5 over plains, coast and savanna, one group a minute, shadow 4 tiles south-east. None in caves, at night or while diving.
- **D7.** Shade under a crown: 3 stepped layers of cells in #121628 (alpha 20, 40, 60), edge from a hash in runs of 2-5 cells, with 3 light holes. No star.
- **D8.** Rift torches: pool 170, strength 0.55, colour #8FBF9A at the core, falling to the tone of the floor.
- **D9.** Cactus: foot at the origin, 3 values, 2 arms at unequal height. Palm: a trunk of 5 narrowing curved segments with 1 px rings. Boulder: 3 variants (flat, tall, split) chosen by the hash of the prop.
- **D10.** ReduceMotion: half the count at half the speed, no birds. ReduceFlashes: embers hold their light. Low: a third of the count, no lights from particles, shade in one layer.
- **D11.** Budget: 1,000 vertices of particles a view, 96 a bird group, no new draw call, 0 bytes a frame.
- **D12.** Two leftovers of 260 in the same place: `ArtDocument.ReadIfAny` refuses a file that is there but blank, with kind and path, as `Read` does (a missing file still gives null); `ArtWord` uses `GameText.ToSnakeCase` in place of its own copy.

## Tasks

1. Captures of today, then the tests named here, red first where they name a fault:
   - An_art_file_with_an_unknown_key_is_refused_by_name
   - Every_shipped_art_file_reads_without_an_unknown_key
   - A_flake_keeps_its_path_when_the_camera_moves
   - No_mote_is_larger_than_three_art_pixels
   - Birds_do_not_fly_under_water_or_in_a_cave
   - The_shade_of_a_crown_has_no_equal_points
   - A_boulder_has_three_shapes
   - The_foot_of_a_cactus_is_its_origin
   - Particles_allocate_nothing_in_a_frame
2. The decisions, one per commit, each with the old code deleted in it; take captures often, look at them at full size, and go on until they are beautiful, not only correct.
3. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, day and night where it matters:
   - frozen_tundra
   - misty_swamp
   - volcanic_ashland
   - dune_desert
   - desert_night
   - beach_sand
   - tropical_jungle
   - ancient_forest
   - rift_room
   - rift_boss
   - creatures_coast
   - water_dive
   - air_walk_snow (new: CARBON_DEBUG_SPAWN_BIOME=FrozenTundra CARBON_DEBUG_START_HOUR=11 | CARBON_WEATHER=clear CARBON_AUTO_WALK=1,0)
   - sheet of the 12 mended drawings from the art audit
4. The rules that changed in the documents of the declared paths.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): what is shown when is a pure function of time and state, apart from the class that draws it; a rule stands once.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation unless a test needs it.
- 0 bytes per frame in steady state; budgets as decided, measured with `CARBON_FRAME_STATS` on the scenes of task 3 against the base.
- No wire, stored-form or server change; no new package or project.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] Reduce Motion, Reduce Flashes and Low do what the decisions say, each with a test or a capture.
- [ ] The pull request shows the pictures of task 3 and the frame figures of base and branch.
- [ ] No existing assertion got weaker. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Lying snow, wet ground and puddles
- Fog and the light of the day (254)
- Rain and snowfall of the weather
- Cliffs, ledges and shores (263)
- How monsters move
