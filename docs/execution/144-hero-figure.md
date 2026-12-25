# 144 — The hero: real hair, a living face, armour with its own shapes, a weapon that is held

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 143, 136
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.VectorArt/Characters/**`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/VectorRigRenderer.cs`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/RigShapePainter.cs`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/HeldItemRenderer.cs`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/RigOverlayPainter.cs`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/ShadeRamp.cs`
> - `desktop/Carbon.Desktop.VectorArt/CompiledVectorShape.cs`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/CvgBlueprintCompiler.cs`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/CvgEquipmentVisualDto.cs`
> - `resources/art/characters/**`
> - `resources/art/items/**`
> - `resources/config/races.json`
> - `docs/art/character-bodies.md`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

The hero stands in the middle of every frame. Hair is a flat black lid that melts into the outline, the back of the head is bare in side view and the ear reads as a second eye (hero_bodies.png, hero_attacks.png). Nobody blinks and the fallen lie with open eyes. Every head item except three draws the same hood. The sword sticks out sideways at the belt with no fist (gear_held_world.png).

Found by looking at captures of master `7c9afba8` at 1600x900 on High, and by reading the code. Several prompts of this look run at the same time and share no file on purpose: keep to your paths, append to shared lists instead of reordering them, and merge `origin/master` before the last gate.

Notes on the paths:

- `resources/art/items/**`: (only files with armorVisual: that block)
- `resources/config/races.json`: (hair colours only)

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

- Base: a master that holds prompts 136 and 143. Prompt 143 made the split this prompt builds on: HairRenderer, FaceRenderer, HeadArmorPainter, TorsoArmorPainter, LegArmorPainter, CapeRenderer, RigShapePainter, HeldItemRenderer, RigOverlayPainter. The branch starts from master `8519abc0` merged with the approved heads of PRs 456 (prompt 128), 466 (126), 467 (116), 469 (117) and 480 (143), which reach master one after another. Their changes show in your pull request until you merge `origin/master` after that; they are not yours to change.
- Hair is drawn in two layers, back before the body and front after the face, from static point tables in HairRenderer. Units around the head centre (0,-26.8), radius 6.9. Crop: cap from y -34 to -29.5 with 2 fringe notches 1.5 deep; side view adds mass from x -7.4 to -2 down to y -23.5. Spiky: 3 tips plus 2 backward spikes to x -9.5. Long: curtain 15 wide from y -32 to -17, side view a tail from x -8 to -3 down to y -16. Bob: helmet shape to y -22, ends curled in, fringe over one brow. Each has a 1-unit light band at the upper left and a 1-unit skin shade under the fringe.
- Raven hair becomes #2B2F45 with light #5A6488 in races.json, so hair and outline separate. The ear shrinks to 1.6x2 units at x -2.2 and is covered by Long and Bob. Hats clip only the front layer.
- Face: a pure FaceExpression function of clip, hurt weight, time and actor seed. Blink every 2.4 to 5.5 s: half 30 ms, closed 60 ms, half 30 ms. Closed eye = a line 1 pixel high and 2 wide #141824. Hurt over 0.3: squint for 160 ms and a 2x2 pixel mouth. Downed and sleeping: closed. Eating: mouth 2x1 and 2x2 in the 560 ms bite rhythm. The blink stays with ReduceMotion.
- Shading: ShadeRamp works by hue. Light band: hue up to 12 degrees toward 50, saturation x0.9, value + 0.14 x (1 - value). Dark band: hue up to 16 degrees toward 250, saturation x1.12, value x0.76. Greys (saturation under 0.10): dark mixes 18 % #2B2F5A, light 10 % #FFF1D0. Near black and near white keep half strength. Compute at compile time; the runtime path stays only for tinted or flashing shapes.
- Armour by a style field in armorVisual, no item ids in code. Head: cap, hood, greathelm, crown, circlet, horned, chitin. Chest: tunic, jerkin, cuirass, scale, robe. Legs: wrap, greaves, plate. Feet: shoe, tall boot, sabaton. Each piece is a polygon of 6 to 8 points with outline #141824, one light strip at the left and one shade strip at the right; no circles for pauldrons and boots. Values in a set: helmet brightest, chest base, legs -18 %, boots -30 %.
- Forge level never tints the outline of worn pieces (PieceOutline returns the dark outline); metal tint still comes from PieceTint.
- Cape: base #A61E2B, shade #6E1220, light #C93844 when the item gives no colours; two quads with a 3-point hem, 2 fold strips and a gold clasp line; the lower quad takes 1.7 x the present spring angle.
- Held item at rest, by archetype: sword grip at the hand, blade up and back at 62 degrees, diagonal on the back in north view; axe and pickaxe on the shoulder, grip (5,-17), head behind the head layer; staff upright, hand at y -15; bow at the side, 12 degrees. After the item draw a 3x3 pixel fist in skin or glove colour with a 1-pixel outline over the grip. Attack clips blend from the rest pose in the present 40 ms; contact frames and timing do not move.
- Walk and run clips in base_hero and human_female: 8 keys (contact, down, pass, up); walk foot lift 2.6 units, body 0, +1, 0, -1.2; run foot lift 4 units, lean 12 degrees, arms +-50 degrees. In side view the front arm hangs to (3.4,-11.6), the far arm and leg are 25 % closer to #141824. Stride length stays, so the pace sync still fits.
- Remove the dark root ellipse from the two hero rigs; prompt 146 draws the contact shadow.
- Limits: at most +40 % vertices per hero, no allocation; Low draws the same shapes without the light and shade strips.

## Tasks

1. Build every decision, in an order that keeps each commit green.
2. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after film pages: hero_bodies, hero_attacks, anim_locomotion, anim_hurt, gear_effects_held_0 and _1, monsters_showcase (for the new ramp). World captures: body_walk_male, body_sword_female, gear_held_world, armour_fx_plain. New film page: 4 hair styles x 3 facings x 2 bodies, and all head styles in a row, also in solid black. Tests: no two armour styles give the same outline; the expression is a pure function; attack contact fractions are unchanged. Put pairs that show the result under `docs/screenshots/hero-figure/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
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
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the other prompts of this look own (138 to 151).
