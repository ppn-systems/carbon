# 148 — Damage numbers that punch and names that do not pile up

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 138, 136
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Overlays/**`
> - `desktop/Carbon.Desktop.Rendering/Feedback/CombatFeedbackTracker.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/CombatTextFeed.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/FloatingCombatText.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/TraumaShake.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/ImpactPresenter.cs`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

Every number appears at full size, drifts straight up and fades from its first frame; a critical hit is only 1.25 x bigger, as large as a heal. In rift_boss.png two monster names, two realm badges and party names print over each other in the middle of the fight, and the black pill over a slime is longer than the slime.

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

- Base: this branch starts from `1bcfcb98`: master with the approved PRs 456, 466, 467, 469 and 480, and the shared parts of prompt 138. Their changes show in your pull request until they are on master; they are not yours to change. Prompt 138 is building the skin on its own branch; its first commit is your base and holds the shared parts: `UiMotion` (EaseOutCubic, EaseInCubic, EaseOutBack with overshoot 1.4), `UiSpring` (a mutable struct, keep it in a field that is not readonly; `Step(target, dt, reduceMotion, frequency, damping)`), `HudPlate.Draw(spriteBatch, skin, rect, accent, edge)`, `UiSettings.ReduceMotion` (world code reads `ImpactFeelOptions.ReduceMotion`), `HudColumnLayout` and `HudBarLayout`. Do not write a second curve, spring or plate. The rest of 138 (colours of the skin, `docs/art/look.md`) follows on `feat/138-one-skin`; merge that branch once when your own work stands, take your captures again, and merge `origin/master` after the review. Prompt 138 also makes the text outline round, so look at your numbers again after you merged it.
- Split first: WorldEntityOverlayRenderer (724 lines) into NameplateRenderer, NameplatePlacement, LootLabelRenderer, PropBarRenderer and CombatTextRenderer; CombatTextFeed out of CombatFeedbackTracker as a fixed ring of 48 structs. The two public draw calls of the overlay stay.
- FloatingCombatText gets kind (Dealt, Taken, Crit, Heal, Xp, Label), age and side speed. Pop: scale 1.7 to 0.95 to 1.0 in 90 + 70 ms. Path: vx +-30, vy -70 px/s, gravity 160 px/s2, sides alternate. Life 0.95 s, alpha full until the last 250 ms.
- Dealt #FFF4E0 scale 1.0. Taken #FF5A5A scale 1.15, falling down from the chest. Crit #FACC15 scale 1.7, outline 2 px, still for 180 ms and then rising, over a 6-ray star of 2 px bars #FFE9A0 growing from 10 to 22 px in 140 ms. Heal #4ADE80 with '+', straight up. Xp #C084FC scale 0.85.
- Hits of one kind on one target within 120 ms add up into one number that pops again. ReduceFlashes: no star. ReduceMotion: no pop and no arc, a plain rise.
- Camera: a push along the swing of 4 units for a critical hit and 6 for a kill, out in 30 ms, back in 120 ms, through TraumaShake; nothing for a normal hit. Off with ScreenShake off or ReduceMotion. Hit-stop stays.
- Plates in three tiers. Target, hovered or locked: level, name, bar as now. Elite and above, bosses, and any monster that is damaged or attacking: bar and short name without the '[Elite]' word, 1 to 3 rank diamonds in the rank colour. Other monsters: only a 4 px rank diamond; damaged normal ones a 36x5 px bar without a name.
- No black pill: the outlined text over one soft quad #080C14 alpha 90. Level number by strength against the hero: #98A3B4 weaker, #ECF0F5 even, #FB923C stronger, #F05252 far stronger.
- Stacking: target first, then players, then by distance, at most 64 rectangles in a fixed array; a plate that hits a placed one moves up by its height at most twice and is then hidden. Plates fade over 150 ms.
- Villager names in brass #E0CA98 with the same soft quad, shown within 160 units or when hovered. Player realm titles stay as the setting says.
- Zero allocations beyond the cached texts of today; fewer glyphs than now.

## Tasks

1. Do the split first, as its own commit without any change of look, and prove it with an unchanged capture or the existing tests.
2. Build every decision, in an order that keeps each commit green.
3. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after: target_monster, rift_boss, monsters_near, spawn_day (villager names), r4mon_plains (elite beside normal). New strip of a normal hit, critical hit, hit taken and heal at 0, 45, 90, 160, 400 and 800 ms. Tests: placement never overlaps two shown plates; merged hits give the sum; no allocation with 48 numbers. Put pairs that show the result under `docs/screenshots/numbers-and-plates/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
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
