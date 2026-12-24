# 145 — Forged gear that stays metal, festival icons that differ, pixel skill icons

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** none (127 and 128 add item art; merge them when they are on master)
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.VectorArt/Items/**`
> - `desktop/Carbon.Desktop.Hud/Character/SkillGlyphRenderer.cs`
> - `desktop/Carbon.Desktop.Hud/Character/SkillIconPixels.cs`
> - `desktop/Carbon.Desktop.Hud/Character/ClassSkillsModalWidget.cs`
> - `resources/art/items/**`
> - `resources/art/README.md`
> - `tests/desktop/Carbon.Desktop.Tests/ItemArtQualityTests.cs`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

From +4 a sword turns into a pale cut-out whose blade, guard and grip melt together, and armour becomes a beige blob (gear_effects_icons.png). Eight festival items are the same triangle on a brown block, five cakes the same brick, and an event is running now (items_showcase_6.png). Skill icons are thin circles and plus signs beside well drawn item icons (skills_modal.png).

Found by looking at captures of master `7c9afba8` at 1600x900 on High, and by reading the code. Several prompts of this look run at the same time and share no file on purpose: keep to your paths, append to shared lists instead of reordering them, and merge `origin/master` before the last gate.

Notes on the paths:

- `resources/art/items/**`: (festival decor, cakes, tokens, fireworks, mounts)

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

- Boss gear icons (prompt 127) and the rift shard (prompt 128) are theirs: do not redraw them.
- Forge: EdgeAmount is 0 in every row, so the authored dark outline stays on icons and held weapons. Only metal fills (saturation under 0.35) change, by a 3-stop ramp on the authored luminance: under 0.35 the shade, to 0.7 the middle, above the light. +1 to +3: authored colours, light stop #F8FCFF. +4 to +6: #2E4A78, #6FA0E8, #D6E8FF. +7 and +8: #3F2A6B, #9A6BE0, #EAD9FF. +9: #6B3410, #E08A2C, #FFE0A8. +10: #6E4A0A, #F2BE3A, #FFF6C8. Wood, leather and gems keep their colour.
- From +7 a rim one art pixel wide in the band colour outside the dark outline (4 offset silhouettes, alpha 140 at +7 and +8, 190 at +9, 230 at +10; the +10 rim breathes over 1600 ms). An enchanted item has its aura there instead, so the rim is skipped. The light sweep lifts only shapes in the light stop, at most 0.6. ReduceFlashes and Low: ramp only, no sweep, no breathing.
- Keep the public names and signatures of ItemArtTint, ForgeSheen and EnhancementTierStyles, since prompt 144 and the loot code call them.
- Redraw 22 festival files by the README rules: outline #0F172A, base plus light and shade, longest side at least 87 % of the 20-unit box. Tree: 3 stepped tiers #15803D and #22C55E, star, 3 baubles. Snowman: 2 octagons, hat #1E293B, scarf #DC2626, nose. Peach and kumquat: branch or pot with 5 to 7 blossoms or fruits. Bronze drum: side view #B45309 with studs. Star lantern: five points with tassel. Lion head: mane #DC2626, gold brow, white eyes. Jack-o'-lantern: ribbed pumpkin #EA580C with face #FDE047.
- Cakes: banh chung square with a crossed tie #A3E635; banh day two white discs on a leaf #4D7C0F; mooncake scalloped and round; pumpkin cake a wedge; yule log a roll with a spiral end. Tokens: envelope, incense bundle, coin with a crescent, candy corn in 3 bands, bell. Fireworks: rocket, fountain, pinwheel, lantern rocket, star burst.
- Mounts (horse, wolf, stag): side-view heads with ear, eye, muzzle and mane or antlers filling the box, strap #8B5A34.
- Skill icons: new SkillIconPixels with one 16x16 cell table per skill animation kind, drawn as horizontal runs at a whole number of pixels per cell; SkillGlyphRenderer keeps its signature. Whirlwind: two crescent blades. Arcane: fan of 3 arcs. Heal: a drop with a leaf, not a plus. Aegis: shield. Slam: fist on cracked ground. Dash: boot with 3 bars. Volley: 3 fletched arrows. Flame, lightning, bow, staff, fist. Outline #0F172A, 3 values, light from the upper left, in the skill's own hue. At most 60 runs per icon.
- Unlearned skills in the skill window: icon at 45 % brightness with a padlock instead of the red cross.
- New test: no two item files have the same shape geometry, with a list of today's intended pairs (gem grades, scroll families) that may only get shorter.

## Tasks

1. Build every decision, in an order that keeps each commit green.
2. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after film pages: gear_effects_icons, gear_effects_held_0 to _2, items_showcase_5 and _6. Captures: skills_modal, inventory_tiers, gear_held_world, forge_success. A new sheet of all skill icons at 32 px, in colour and in solid black. Put pairs that show the result under `docs/screenshots/item-icons/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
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
