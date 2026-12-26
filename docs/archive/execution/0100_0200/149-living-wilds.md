# 149 — Trees that differ, nights with shape, small animals

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 136
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/Atmosphere.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/FireflyField.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/MoonPools.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/AmbientLife.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/ButterflyLife.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/FishLife.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/NightEyes.cs`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/VectorPropRenderer.cs`
> - `desktop/Carbon.Desktop.VectorArt/CompiledPropArt.cs`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/CvgPropBlueprintDto.cs`
> - `resources/art/props/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

misty_swamp.png shows about twenty identical willows, the tundra identical pines. forest_night.png is one flat dark tone where only the hero reads; the coordinator's note is right. Away from the plaza nothing lives that is not a monster.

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

- Base: a master that holds prompt 136 (Atmosphere, biome mood, leaves and pollen). Do not touch its mood table, haze or particles. Average night darkness stays as ADR-068 sets it: only small pools are lighter.
- Trees: 3 palette variants each for willow (#40795A, #5C7F45, #356B66), snow pine (#1F5C52, #2A6148, #204E5E), dead tree, palm and boulder. New optional canopyVariants in the prop art: willow gets a lopsided and a twin crown, pine a ragged and a narrow tall one, oak and birch one more crown each. Snow lies in broken lumps #EEF4FA with underside #B9C9DC.
- By hash of the position the canopy (never the trunk, the collision or the hide-under radius) scales 0.86, 1.0 or 1.14 and its tint x0.90 to x1.08. All on the pixel grid.
- Under each canopy a stepped shade ellipse of 1.1 x its radius, #0A141C alpha 46, and 3 to 6 leaf or needle squares; 30 % of the trees get two small ferns at the root. Low: variants and tint only.
- Moon pools: up to 10 soft lights on a hashed 320-unit grid of the world, radius 90 to 150, #7F9CE0, intensity 0.22 x moon light x (1 - rain), drifting 24 units on a 14 s sine; none at new moon, in caves or under water. They go into the light list that the fireflies already use.
- Fireflies: 2x2 cells #F4FFB0 with a small cross at the peak, 300 ms on and 0.9 to 2 s off, in groups of 3 to 5 near bushes and water instead of evenly, a tail of 3 squares alpha 80, 50, 20. Halo at 60 % of today's radius, so they stop looking like green lamps (hud_night.png).
- Glowing plants: 1 in 12 mushrooms and forest flowers has a 2-unit cap #6FF2D0 (swamp) or #B6A0FF (forest) with a light of radius 30, intensity 0.35, breathing over 2.4 s; steady with ReduceFlashes.
- Animals are pure functions of time, seed and place, like the birds, without entities. Butterflies by day in plains, blossom woods and jungle: at most 10, two 4x4-unit wings, #F2C94C, #F08AB0, #8FD0F0, wing beat 110 ms, leaving 24 units in 500 ms when the player comes within 40. Fish in shallow water: at most 8 shadows 12x4 units #0E3A4E alpha 90, loops of 30 to 60 units, darting off from the player; every 4 to 9 s one jumps 14 units high in 450 ms. One pair of blinking eyes #FFD86B in a dark bush at night, at most one on screen.
- One class per animal: ButterflyLife, FishLife, NightEyes; FireflyField and MoonPools out of Atmosphere (738 lines) as the first step.
- Limits: under 200 extra quads, at most 20 more lights in the light map, no extra pass. Low: no animals, no pools, firefly squares only.

## Tasks

1. Build every decision, in an order that keeps each commit green.
2. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after: misty_swamp, frozen_tundra, ancient_forest, planted_grove, river_trunk, forest_night, hud_night, desert_night, shallow_water, lush_plains, at High and Low, and forest_night at new moon to show no pools. Entry points for drawing are the existing DrawOverlay, light collection and AmbientLife.DrawSky calls; if the fish need the terrain, add one call line in WorldSceneRenderer. The mean brightness of forest_night changes by at most 8 %. Put pairs that show the result under `docs/screenshots/living-wilds/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
3. Update the documents that describe the changed look, and both languages for each new text.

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
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the other prompts of this look own (138 to 151).
