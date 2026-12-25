# 146 — Figures stand on the ground: flat markers, honest danger zones, status glyphs, loot that pops

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 138, 142, 145, 147
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer*.cs`
> - `desktop/Carbon.Desktop.Rendering/World/GroundPass.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldEffectsPass.cs`
> - `desktop/Carbon.Desktop.Rendering/World/LootDropRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/LootDropTracker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/**`
> - `desktop/Carbon.Desktop.Rendering/Effects/AttackTelegraphRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/SlowEffectTrail.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/SunShadow.cs`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

A full circle crosses the shins of the player and of every villager like a hoop, over two more blurry shadows (every plaza capture). Danger zones are painted over the bodies of the row behind. A legendary drop and a log get the same flat bar of light and appear without a beat. Burning, poison and stun are 2 px dots.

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

- Base: this branch starts from `21ac112b`: master with the approved PRs 456, 466, 467, 469 and 480, the shared parts of prompt 138, and prompts 142 (PR 481), 145 (PR 483) and 147 (PR 479), whose changes to WorldSceneRenderer and WorldActorRenderer your split must keep. All of these show in your pull request until they are on master; they are not yours to change. The shared parts are `UiMotion`, `UiSpring` (a mutable struct), `HudPlate` and `ImpactFeelOptions.ReduceMotion`; do not write a second curve or spring. Prompt 135 (PR 471) brings shrines whose blessing is one more status, prompt 150 redraws the creatures and edits `DyingMonsterPresenter` and a few lines of `WorldActorRenderer`, and prompts 141, 149 and 155 change one call each in WorldSceneRenderer: a status without a glyph of its own shows nothing, and merge `origin/master` after the review.
- This prompt owns WorldSceneRenderer.cs. prompt 141 changes only DrawTerrainPass and prompt 142 only DrawRoofs, so leave those two methods where they are.
- Split first: WorldActorRenderer (888 lines) into LocalActorPresenter, RemoteActorPresenter, ActorStatusPainter and GroundMarkerRenderer; WorldSceneRenderer loses a GroundPass (tree shadows, prop shadows, markers, danger zones) and a WorldEffectsPass.
- Markers are ellipses with height 0.42 of the width, one art pixel thick, drawn in the ground pass under every body. Self: four arcs of 50 degrees, #38BDF8 alpha 190, radius + 4. Villagers: nothing by default; a lower half arc #FDE047 fades in over 120 ms within interaction range. Locked monster: two ellipses #F43F5E and #FACC15 with the present pulse. Rest, slow, frost, aegis, haste and slime feet: same ellipse in their colours.
- Shadow: one hard-edged ellipse in two steps, #0A0E17 alpha 110 inside and 55 outside, width 1.15 x the radius, plus the present sun shadow; the radial gradient goes away. It shrinks with jump height as now. Props that are not trees (snowmen, festival trees, bushes, rocks) get the same contact ellipse and a sun shadow at darkness 55.
- Danger zones in the ground pass: rim of dashes, 6 pixels on and 3 off, in the present colour per kind, alpha 230, drifting 12 pixels a second; fill alpha 40 to 90; 2-pixel inner line at the edge of the fill, so 'fill meets rim' is the hit. The last 150 ms the rim is #FFF7D6 and 2 pixels thick. First 90 ms of the strike: the zone white alpha 140 fading out. Leap: a dark landing shadow grows from 30 to 100 %. Projectile aim: four corner brackets closing from 14 to 6 pixels. Timing is only read from the server's attack state.
- Status glyphs in cells with a dark outline and 2 frames. Burning: 5 flames 2x3 cells #FFF3B0, #F97316, #B91C1C, 100 ms. Poison: 3x3 hollow bubbles #BEF264. Bleeding: 1x2 drops #DC2650. Frost: 3 crystals at the feet #7DD3FC. Stun: three plus stars circling the head, the far ones behind it. At most 30 quads per figure.
- Loot looks up the rarity by ArchetypeId in the client's item rules; the wire does not change. Common: shadow and item only, one sparkle every 2.5 s. Uncommon: ground ellipse #5CB868. Rare: ellipse and beam 4x18 units #4C92E6. Epic: beam 6x28 #B068E2 with 3 rising motes. Legendary: beam 8x40 #EEA034 with core #FFF1C2, 6 motes and a 4-ray star on the ground turning in 45 degree steps every 250 ms. The beam has 4 steps, alpha 110, 75, 45, 20. Locked loot: grey, no beam.
- Drop motion: LootDropTracker, a fixed table of 128 first-seen times by network id. A drop first seen within 1 s of a monster dying within 48 units, or within 200 units of the player when the world is already loaded, arcs 320 ms, 14 units high, 10 units sideways by hash, then bounces 4 units (120 ms) and 1.5 units (80 ms); the beam grows in 200 ms after landing. Loot that was there when a chunk loads just lies there. No flight to the player on pickup.
- ReduceMotion: no arc, bounce, dash drift or turning star. ReduceFlashes: strike flash x0.35. Low: plain rim and fill, ring and one beam quad, no motes.

## Tasks

1. Do the split first, as its own commit without any change of look, and prove it with an unchanged capture or the existing tests.
2. Build every decision, in an order that keeps each commit green.
3. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after: combat_sword, body_walk_male, spawn_dusk, monsters_near, target_monster, status_strip, rift_boss; film pages monsters_attack_phases and boss_attack_phases. New scenario loot_row: one drop per rarity plus a forged, a locked and a gold drop, by day and by night; new film strip of a drop from 0 to 520 ms. Tests: danger zones are drawn before every body; loot seen at chunk load does not jump; no allocation with 64 drops. Put pairs that show the result under `docs/screenshots/actors-and-loot/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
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
