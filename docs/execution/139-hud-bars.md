# 139 — Bottom of the screen: aligned vitals, a light hotbar that answers, and a chat that steps back

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 138
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/HudBarLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Vitals/**`
> - `desktop/Carbon.Desktop.Hud/Inventory/HotbarWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Character/SkillBarWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Elements/HotbarElement.cs`
> - `desktop/Carbon.Desktop.Hud/Elements/SkillBarElement.cs`
> - `desktop/Carbon.Desktop.Hud/Elements/ChatElement.cs`
> - `desktop/Carbon.Desktop.Hud/Water/OxygenBarWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Chat/ChatPanelWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Chat/ChatPanelState.cs`
> - `desktop/Carbon.Desktop.Hud/Chat/ChatPanelLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Chat/ChatLogPainter.cs`
> - `desktop/Carbon.Desktop.Hud/Chat/ChatTabStrip.cs`
> - `desktop/Carbon.Desktop.Hud/Chat/ChatInputBox.cs`
> - `desktop/Carbon.Desktop.Hud/Common/SlotReactions.cs`
> - `desktop/Carbon.Desktop.Hud/Common/CooldownSweep.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/VitalsDisplayState.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/MeterSmoothing.cs`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

Always on screen. In every capture the four bars have different heights and do not line up, nine near-black empty squares are the heaviest block, and the chat covers a quarter of the width with an empty panel. The code does fade idle chat after 8 s, so the big box is the state shown at join and after each new line. 125/237 HP looks as calm as full HP.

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

- Base: this branch starts from `1bcfcb98`: master with the approved PRs 456, 466, 467, 469 and 480, and the shared parts of prompt 138. Their changes show in your pull request until they are on master; they are not yours to change. Prompt 138 is building the skin on its own branch; its first commit is your base and holds the shared parts: `UiMotion` (EaseOutCubic, EaseInCubic, EaseOutBack with overshoot 1.4), `UiSpring` (a mutable struct, keep it in a field that is not readonly; `Step(target, dt, reduceMotion, frequency, damping)`), `HudPlate.Draw(spriteBatch, skin, rect, accent, edge)`, `UiSettings.ReduceMotion` (world code reads `ImpactFeelOptions.ReduceMotion`), `HudColumnLayout` and `HudBarLayout`. Do not write a second curve, spring or plate. The rest of 138 (colours of the skin, `docs/art/look.md`) follows on `feat/138-one-skin`; merge that branch once when your own work stands, take your captures again, and merge `origin/master` after the review. Prompt 137 (PR 473) adds system lines and the `/report` command to `ChatPanelWidget`, `ChatPanelState` and `ChatLineFormatter`, and prompt 145 (PR 483) gives icons a whole number of screen pixels per cell in `SkillBarWidget` and `HotbarWidget` (`SkillGlyphRenderer.SlotPixels`); both land before you, so keep those lines when you merge.
- Vitals on one grid, total width 526 = HP 230 + 6 + MP 230 + 6 + Food tile 24 + 6 + Rest tile 24. HP and MP are 18 px high; stamina lies under both, 466 px wide, 6 px high, 3 px gap; Food and Rest tiles are 24x27 px and close the same rectangle. RowHeight stays 30.
- Bars in three hard bands, top 30 %, middle, bottom 30 %: HP #D2404C, #A0202C, #6E1420; MP #5C96E8, #346CC2, #234A8C; stamina #6FCB8E, #3F9C66, #2A6B47. Track #06080C alpha 220, 1 px rim #05070B. 1 px notch #06080C alpha 120 every 25 points, or every 10 % when the maximum is over 250. Bright 2 px leading edge #FF9AA0, #A8CCFF.
- Food and Rest: pixel glyphs (drumstick, moon) of 16x16 px over a vertical fill, food #D98A35, rest #7D6BD6, poison green as now. The words move to a caption pill 14 px high above the tiles, right-aligned to the cluster, at most 128 px, truncated with '..'; it shows only while hungry, tired, poisoned, eating or resting. The creative badge uses the same pill. The cosiness badge becomes a 10 px badge on the top-right corner of the Rest tile.
- Hit: the HP bar shakes 3 px sideways, 3 cycles decaying over 220 ms; the lost part shows #FFF0E8 for 90 ms, then drains as the present ghost. Below 30 % the rim is #FF3B30 and pulses alpha 80 to 230 in a double beat (two 140 ms bumps 180 ms apart) every 1.1 s. ReduceFlashes: no white part, steady rim. ReduceMotion: no shake.
- Hotbar: HudPlate instead of the steel frame. Empty slot: white alpha 12, 1 px outline alpha 32, key number #B0BACA alpha 160. Filled slot: white alpha 20. Selection: ring 2 px ember #D67A3E that slides as today, slot lifted 5 px. Rarity: 3 px bar at the slot's foot. Durability is hidden at 100 %; below that a 2 px bar 5 px above the foot, amber under 50 %, red under 15 %. The +N badge moves to the bottom right.
- Key press or click: icon scales to 0.92 for 60 ms, back in 100 ms with EaseOutBack; a 2 px #E0CA98 ring grows 0 to 6 px and fades in 180 ms. Quantity rises or a new item appears: icon 1.25 to 1.0 in 180 ms and '+N' #A8E2BA rises 14 px in 500 ms. Changes are found by comparing a fixed 9-entry (item id, count) array, never at the first frame after joining.
- Skill slots grow from 34 to 40 px, 3 px gap (394 px for nine), so the pill beside them has room. Cooldown is a clockwise veil of at most 9 triangles, #0C101A alpha 185, with a 2 px hand #7DD3FC and the number as now. Ready again: slot 1.12 to 1.0 in 180 ms with a 2 px ring in the skill colour; no white wash.
- Chat: no box unless it is hovered or being typed in. Otherwise only the last 5 lines, each over a strip #0B0F18 that goes from alpha 110 at the left to 0 at the right, with the outline text has today; lines fade out 8 s after they arrive. Tabs, input box and scroll bar appear only with the box; an unread count stays as one 18 px chip at the lower left, with the key hint in brackets. The box is a HudPlate and only as tall as its lines (min 90 px, max the present height). Clicks still fall through when there is no box.
- Split first: ChatPanelWidget (1010 lines) into ChatPanelWidget (state and input), ChatLogPainter, ChatTabStrip and ChatInputBox; VitalsClusterWidget into layout, MeterPainter and NeedTilePainter. New SlotReactions with fixed arrays of 18 timers, and CooldownSweep.
- ReduceMotion: no scale, shake or rise. Low: no '+N' and no ring. Drawing stays in the two passes that exist.

## Tasks

1. Do the split first, as its own commit without any change of look, and prove it with an unchanged capture or the existing tests.
2. Build every decision, in an order that keeps each commit green.
3. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after, both languages: hud_day, hud_night, chat_active, chat_idle, durability_bars, gear_held_world, status_wrap, one capture at low health and one with six skills on cooldown (new scenarios). Tests: all bars and tiles share one rectangle; nothing overlaps at 1280x720; the reactions allocate nothing. Put pairs that show the result under `docs/screenshots/hud-bars/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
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
