# 147 — Swings, skills and shots drawn in pixels, one look per skill

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Effects/ActionVfxRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/Skills/**`
> - `desktop/Carbon.Desktop.Rendering/Effects/PixelShapes.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/WeaponTrailRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/SpriteVfxLayer.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/SpriteVfxLibrary.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/VfxPixelSnap.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/VfxPresentation.cs`
> - `desktop/Carbon.Desktop.Rendering/World/ProjectileRenderer.cs`
> - `docs/art/combat-animation.md`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

hero_skills.png is the clearest placeholder page of all captures: smooth circles, loose white triangles and the same flat cyan wedge for lightning and arcane. Swings read as a thin grey wire (hero_attacks.png). Bought-looking sheet effects are drawn at another pixel size than the figures.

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

- Split first: ActionVfxRenderer into one painter per skill kind under Effects/Skills, MonsterAttackPainter and WeaponReleasePainter, with a shared PixelShapes class (block, stepped arc, jagged bolt, stepped ring; all snapped to MinLineThickness, FillRectangle only). DrawActionTrail and WeaponTrailRenderer.Draw keep their signatures, because the actor code calls them.
- Everything moves at 15 steps a second in 3 values: core, middle, dark rim.
- Swing: 18 samples snapped to pixels, no separate outline. Outer 25 % of the blade #FFFFFF alpha 240, middle 35 % item accent alpha 190, inner 40 % accent x0.55 alpha 100; alpha falls linearly, the tail ends in one cell. It holds during hit-stop and breaks into 2-cell dashes over 90 ms. Axe and pickaxe 1.5 x as thick. Forge +1 to +5 outer band #FACC15, +6 up #22D3EE. Bare hands: a 14-unit speed wedge and a 4-point star at the knuckles for 66 ms.
- Spin slash: two crescents 180 degrees apart, radius 32 to 90 units, 540 degrees ease-out-cubic, #FFFFFF, #FACC15, #B45309, 6 blocks of grit.
- Flame burst: 9 tongues racing out in 220 ms, then 14 embers for 350 ms, #FFF3B0, #F97316, #B91C1C.
- Lightning: a jagged bolt to the aim point in steps of 32 units, redrawn every 66 ms three times, 4 forks on the ground, #FFFFFF, #C4B5FD, #7C3AED.
- Arcane: 3 stepped arcs inside the present cone, 60 ms apart, #F5E8FF, #A855F7, #581C87. Earth slam: 6 radial cracks and 10 stones hopping 12 units, #FDBA74, #B45309, #5C3310. Dash: 3 pixel copies of the outline shape as bars at alpha 120, 70, 30.
- Volley: 3 small arrows at -12, 0 and +12 degrees with a 3-cell tail. Heal: 10 leaf motes rising 40 units in 600 ms, 40 ms apart, #DCFCE7, #4ADE80, #166534. Aegis: 6 plates closing from radius 34 to 22 in 180 ms, then breaking up, #FEF9C3, #FACC15, #92400E.
- Each cast starts with 6 motes closing on the hand for 90 ms, inside the anticipation that exists; reach and timing shown stay those of the skill.
- Projectiles: arrow 6 cells long with outline #1F1308, shaft #B45309, head #F1F5F9; bolts a 5x5-cell orb with rim, middle and white core pulsing one cell every 80 ms; tail of 6 blocks from 3 to 1 cell, alpha 200 to 30. Colours by kind as now. No landing effect, since nothing on the client says where a shot hit.
- Sprite sheets: draw at a whole number of art pixels per sheet pixel; sheets with frames of 96 px or more are halved once at load (most frequent colour of each 2x2 block), so they keep about today's size; anchor snapped, rotation in 90 degree steps. Pixel art off: as now. ReduceFlashes: additive sheets at 45 % alpha.
- Shield, sword and clock badges: drawn halved above the head at y -56, one after another 150 ms apart, hold 450 ms, fade 200 ms, never over the body. Clip ids stay, so sounds stay.
- Limits: at most 150 quads per cast, stackalloc only. Low (MinLineThickness 0): half the motes, 10 swing samples, 2 bands.

## Tasks

1. Do the split first, as its own commit without any change of look, and prove it with an unchanged capture or the existing tests.
2. Build every decision, in an order that keeps each commit green.
3. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after film pages: hero_skills, hero_attacks, hero_impact, monsters_attack_phases, boss_attack_phases. New live scenario: a cast on the plaza by day and at night, with a sheet effect beside a figure, enlarged 4x to show equal pixel size. The reduce-flash value reaches SpriteVfxLayer by one property set where Feel is set. Test: every sheet scale is a whole number of art pixels. Put pairs that show the result under `docs/screenshots/skill-effects/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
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
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the other prompts of this look own (138 to 151).
