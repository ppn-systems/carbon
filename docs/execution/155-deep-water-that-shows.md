# 155 — Deep water that can be seen

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 136
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Water/**`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/Atmosphere.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer*.cs`
> - `desktop/Carbon.Desktop.Hud/Water/**`
> - `desktop/Carbon.Desktop.Hud/Elements/UnderwaterVeilElement.cs`
> - `desktop/Carbon.Desktop.VectorArt/**`
> - `resources/art/monsters/abyss_leviathan.cvg.json`
> - `resources/art/monsters/abyss_eel.cvg.json`
> - `resources/art/monsters/drift_jelly.cvg.json`
> - `tests/**`
> - `docs/**`
> - `tools/screenshots/scenarios.txt`

## Context

On the abyss floor at noon a player sees nothing: not the hero, not the monsters, not the boss whose lair it is. Issue 485 measured the scenario `boss_lair`: the middle of the screen has a mean luminance of 12.5 of 255.

Read in the code of master `8519abc0`: `UnderwaterLook.For` gives the abyss a full-screen tint of alpha 200 in (2, 10, 26), also inside the "clear" circle, and a fog of nearly the same colour from 0.22 of the half diagonal outwards. `UnderwaterFilterWidget` paints both over the finished world. Water is the only dark place of the game that does not use the light map: the night and the caverns lower `Atmosphere.Ambient` and let lamps, spells and fires light the scene, water paints over them. Night vision does nothing under water.

Several prompts of this look run at the same time and share no file on purpose. Two exceptions: prompt 149 edits `Atmosphere.cs` and prompts 141, 142 and 147 edit `WorldSceneRenderer`: add one line in each, and merge `origin/master` before the last gate.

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

- Depth is light, not paint. A new `DepthLight` in `Carbon.Desktop.Rendering/Water` is a pure function of the water view: it multiplies the scene's ambient light from (0.66, 0.90, 0.97) at the top of deep water to (0.20, 0.34, 0.46) on the abyss floor, never below (0.11, 0.18, 0.27), at night too. `Atmosphere` gets it like the biome tint, in one place. Night vision lifts it to the floor it already gives the overworld.
- The veil only colours the water: tint alpha 24 to 60, from #12606F to #0A3348. The fog is blue, not black: #0C2F42 by day and #071B2A by night, edge alpha 140 to 205, clear radius 0.66 to 0.38 of the half diagonal. Against that fog a large body reads as a dark shape before its colours do.
- The diver carries light: radius 180, #BFEFFF, intensity 0.7, from deep water on, fading in over 400 ms. Other divers in view have the same at 0.45, at most eight.
- Creatures of the deep glow. The light stands in the creature's own art file, in the form props already use (`CvgPointLightDto`), with an optional breath in seconds; a class of its own collects it for actors in view and adds it to the light list the torches use. Drift jelly: #8FE3FF, radius 70, breath 2.4 s. Abyss eel: three small lights along the body, #6FF2D0, radius 34. Abyss Leviathan: eyes and throat #7FE9FF, radius 260, breath 3.2 s, twice as bright for the length of its wind-up. The same field works for any monster file, but this prompt fills in only these three.
- Shafts of light from the surface by day in deep water, not in the abyss: four slanted soft quads, #BFE9F5 alpha 10 to 18, swaying over 20 s. None at night and none on Low.
- Caustics stay to the end of medium water, and the bubbles become square cells on the pixel grid (rule 1).
- What it must reach, measured on captures at 1600x900 High: at noon in `boss_lair` a mean luminance of 45 to 80 in the box x 300-1300, y 230-750, at midnight at least 26; the hero's outline and the Leviathan can be told apart at game size at 13 tiles; the abyss stays the darkest water, and each step down is darker than the one above.
- Game rules stay as they are: aggro, sight, oxygen and speed.

## Tasks

1. Build every decision, in an order that keeps each commit green. First take over the pure function and its tests, then the light, then the veil, then the creatures.
2. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: water_swim, water_dive, water_abyss, boss_lair, the water creatures and body_dive_female, at noon and at midnight, on High and on Low. Put pairs that show the result under `docs/screenshots/deep-water/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
3. A test computes the shown luminance of a mid-grey pixel from light and veil for every depth and hour: it falls with depth and never goes below the floor. Another holds that the light list gets no more than the allowed lights.
4. Amend ADR-032 D13 and the documents that describe the look.

## Constraints

- One responsibility per class. Split a large type into types with names of their own, not into more partial files. A rule or number stands in one place.
- No path, field, fallback or setting stays for an older version.
- No allocation per frame, no new package, no new full-screen pass, no wire or server change.
- The Low preset costs no more than before. Reduced motion and reduced flashes are respected; the setting `ReduceMotion` comes with prompt 138. Before it is on your base, read the value through one property that defaults to off.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each rule and limit a test can show has one that fails when it is broken; the look is shown by capture pairs you looked at, with the measured luminance.
- [ ] Frame figures before and after (`CARBON_FRAME_STATS=360`, scenario water_abyss) are in the PR.
- [ ] The PR closes issue 485 and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The bodies of the water monsters (prompt 150) and the look of the water surface (prompt 141).
