# 140 — Right column, player frame, target and boss frames, toasts: one plate, one width, one edge

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 138, 131, 135
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/HudColumnLayout.cs`
> - `desktop/Carbon.Desktop.Hud/HudLeftColumn.cs`
> - `desktop/Carbon.Desktop.Hud/HudTopStack.cs`
> - `desktop/Carbon.Desktop.Hud/HudComposition.cs`
> - `desktop/Carbon.Desktop.Hud/HudElement.cs`
> - `desktop/Carbon.Desktop.Hud/ToastFeedWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Elements/**`
> - `desktop/Carbon.Desktop.Hud/PlayerFrame/**`
> - `desktop/Carbon.Desktop.Hud/Minimap/Minimap*.cs`
> - `desktop/Carbon.Desktop.Hud/Clock/**`
> - `desktop/Carbon.Desktop.Hud/Quests/QuestTrackerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Bounties/BountyTrackerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Treasure/**`
> - `desktop/Carbon.Desktop.Hud/Bosses/**`
> - `desktop/Carbon.Desktop.Hud/Crafting/PinnedTrackerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Targeting/**`
> - `desktop/Carbon.Desktop.Hud/Party/**`
> - `desktop/Carbon.Desktop.Hud/Pets/PetFrameWidget.cs`
> - `desktop/Carbon.Desktop.Hud/StatusEffects/**`
> - `desktop/Carbon.Desktop.Hud/Banners/LevelUpBannerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Banners/DeathScreenWidget.cs`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

On the right of every capture a steel square, an ember card and a brass-framed quest card have three widths and two right edges. The HUD shows nothing of the hero: no portrait, no way to the next realm. Boss, party and target cards still wear ornate brackets, the boss HP text is crossed by a phase tick, and in rift_boss.png the realm name in the party frame is struck through by a bar. Toasts are five boxes of five widths.

Found by looking at captures of master `7c9afba8` at 1600x900 on High, and by reading the code. Several prompts of this look run at the same time and share no file on purpose: keep to your paths, append to shared lists instead of reordering them, and merge `origin/master` before the last gate.

Notes on the paths:

- `desktop/Carbon.Desktop.Hud/Elements/**`: except HotbarElement, SkillBarElement, ChatElement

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

- Base: this branch starts from a merge of master with the approved branches 121, 123, 131, 135, 138, 142, 145 and 151 (column, minimap, banners, death screen, party frame, quest tracker, `HudComposition`, the shared plate and motion). They reach master as squash merges while you work. When you merge `origin/master`, your version is right wherever it already holds their change; `git diff <your head before the merge>` afterwards shows only what is new on master. Prompt 138 still gets small fixes (its branch is `feat/138-one-skin`).
- Right column: width 232 px, right edge vw-16, 6 px between cards, for clock, status strip, quest, bounty, treasure, pinned recipe, world boss.
- Minimap: no square behind it. Draw the 180 px map as 90 horizontal strips of 2 px with source rectangles cut to the circle, so DrawRoundMask goes away; centre it in the column. Bezel: 3 px #1B2230 outside, 1 px #BE9C62 alpha 160 inside, 2x6 px ticks at E, S and W, the N badge as now. Hit test and markers keep the same circle.
- Clock: one 34 px plate directly under the map: dial radius 12, 'HH:mm', 'Day N' muted, coordinates right-aligned and muted. Phase and moon go into a second 16 px line only at night or during a night event. The ember top line stays; it is violet at night as now.
- Quest card: HudPlate, 3 px left bar (brass #E0CA98, ready #60A880), title one line, goal up to two lines, 4 px progress bar under it, key glyph right-aligned. No full outline. Bounty, treasure, world boss and pinned cards use the same plate.
- New player frame at (16,8), 232x52 px: 40x40 well at +6,+6 with DrawPortraitRig of the own look (South, idle, head and shoulders), 2 px frame in PowerRealmPalette.Accent(tier); the name; the realm name in the accent colour; a 6 px gauge of the way from this realm's power to the next, fill #C6A868, 10 notches; 'SM 1.2K / 5K' in caption size. Last realm: full gauge and no second number. When hurt the portrait gets a #C81818 wash at alpha 110 for 180 ms (ReduceFlashes: alpha 40). Low: portrait on idle frame 0.
- New HudLeftColumn stacks the player frame, targeted player, party and pet from the top with 6 px gaps, all at x = 16. If its foot would come nearer than 8 px to the chat box, party rows shrink from 40 to 28 px (name and HP only). Party rows: name line, 6 px HP, 4 px MP, realm in its own line that no bar crosses.
- Boss bar: plate 560x58, portrait well 48 px at the left in the phase colour, name left in the display font, HP numbers right on the name row, 16 px bar in three bands under both, phase ticks 3x20 px #E6E2D6. Fill colours: phase 1 violet as now, 2 #D9772B, 3 #C8323C. It enters from y-16 in 220 ms and fills from 0 in 600 ms; phase change: 80 ms white, then 400 ms ease to the new colour.
- Monster target card: same plate, 3 px left bar in the rank colour, portrait 52 px. In and out by fade over 150 ms.
- Toasts: fixed right edge as anchored now, rows 26 px high, 3 px left bar plus a 12 px tone glyph (tick, triangle, cross, dot), no coloured outline. Enter from x+24 in 160 ms EaseOutBack, leave in 150 ms, the others close the gap in 160 ms. A repeat makes the box pulse 1.06 once.
- Realm breakthrough banner: 2 px line in the realm accent grows from the centre to 460 px in 180 ms, then a 72 px band of #0B0F18 alpha 220 with 80 px faded ends opens in 160 ms; the title settles from y-10 in 220 ms; 24 square 3 px motes in the accent rise around the band for 1.2 s from a fixed array; it closes in 300 ms. Death screen: veil fades in over 600 ms, title settles at 300 ms; buttons work from the first frame.
- Status icons: 38 px on the plate; buff has a 2 px green foot and an up chevron, debuff cut top corners, a 2 px red top and a down chevron. Time left is a clockwise veil on the icon, the number only under 10 s. Use an own small sweep painter in StatusEffects; do not wait for prompt 139.
- Split first: MinimapRadarWidget (645 lines) into radar, MinimapBezelPainter and MinimapOverlayPainter; StatusEffectStripWidget into strip, StatusEffectIconPainter and details panel.
- ReduceMotion: fades only. Remove the OrnateHighlight and double-card calls from every file in this prompt.

## Tasks

1. Do the split first, as its own commit without any change of look, and prove it with an unchanged capture or the existing tests.
2. Build every decision, in an order that keeps each commit green.
3. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after, both languages at 1280x720: hud_day, hud_night, rift_boss, war_boss, target_monster, toast_column, levelup_banner, status_strip, death_screen, worldmap_open. HudOverlayRenderer only gets the line that registers the player frame. Tests: all right-hand cards share one left and right edge; left column never reaches the chat box with a full party, a pet and a target. Put pairs that show the result under `docs/screenshots/hud-frames/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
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
