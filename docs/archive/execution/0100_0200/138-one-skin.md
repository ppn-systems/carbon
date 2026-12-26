# 138 — One night-glass skin for menus, windows and HUD, a solid title, and the shared motion setting

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 126
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Ui/Skin/**`
> - `desktop/Carbon.Desktop.Ui/Menu/MenuPalette.cs`
> - `desktop/Carbon.Desktop.Ui/Menu/Widgets/MenuButton.cs`
> - `desktop/Carbon.Desktop.Ui/Menu/Widgets/MenuButtonStyle.cs`
> - `desktop/Carbon.Desktop.Ui/Menu/Widgets/TitleWordmark.cs`
> - `desktop/Carbon.Desktop/Scenes/MenuScene.cs`
> - `desktop/Carbon.Desktop/Scenes/ServerJoinView.cs`
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`
> - `desktop/Carbon.Desktop.Abstractions/Configuration/UiSettings.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/SettingsOptionId.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/SettingsOptionsPage.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/SettingsOptionLabels.cs`
> - `desktop/Carbon.Desktop.Hud/ModalTransition.cs`
> - `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs`
> - `desktop/Carbon.Desktop.Hud/ModalLayerRenderer.cs`
> - `desktop/Carbon.Desktop.Hud/HudLayout.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/ImpactFeelOptions.cs`
> - `graphics/Carbon.Graphics.Fonts/Rendering/TextRenderer.cs`
> - `docs/art/look.md`
> - `docs/art/hud-ui.md`
> - `docs/art/menu-ui.md`
> - `resources/localization/**`
> - `desktop/Carbon.Desktop.Hud/Social/**`
> - `tests/**`
> - `docs/**`
> - `tools/screenshots/scenarios.txt`

## Context

The start screen is the first thing seen and has a torn black blob for a title outline and green, brown and red bevel buttons that look like another game than the in-world glass (menu_start_out.png). In-world windows are one near-black rectangle without depth. The other prompts need one plate, one easing class and one ReduceMotion flag, which does not exist today: only ScreenShake, ReduceFlashes and the launch option CARBON_MENU_MOTION do. Merge this prompt first.

Found by looking at captures of master `7c9afba8` at 1600x900 on High, and by reading the code. Several prompts of this look run at the same time and share no file on purpose: keep to your paths, append to shared lists instead of reordering them, and merge `origin/master` before the last gate.

Notes on the paths:

- `resources/localization/**`: (own keys)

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

- Base: this branch starts from master `8519abc0` merged with the approved heads of PRs 456 (prompt 128), 466 (126), 467 (116), 469 (117) and 480 (143), which reach master one after another. Their changes show in your pull request until you merge `origin/master` after that; they are not yours to change. Prompt 137 (the Account page of the settings) lands later; give that page the skin when you merge it.
- Commit 1, shared parts, is pushed alone and early, with its tests and `[skip ci]`: UiMotion, UiSpring, the ReduceMotion setting, HudPlate and the split of HudLayout. Report that head to the session that created you, because prompts 139, 140, 146 and 148 start from it. New UiMotion in Ui/Skin (pure static): EaseOutCubic, EaseInCubic, EaseOutBack(t, s = 1.4), and a UiSpring struct (value, velocity, closed-form damped, frame-rate independent). With ReduceMotion a spring returns its target.
- New setting ReduceMotion in UiSettings (default off), a toggle after Reduce Flashes on the options page: 'Reduce Motion' / 'Giảm chuyển động'. Add ReduceMotion to ImpactFeelOptions and fill it in WorldGameplayScene, so world code reads one record.
- New HudPlate in Ui/Skin: Draw(spriteBatch, skin, rect, accent = none, edge = none). Drop shadow #04060C alpha 110 offset 2 px down; fill #0B0F18 alpha 214; hairline white alpha 30; inner top light 1 px white alpha 18; optional 2 px top line (ember by default when asked for); optional 3 px left bar for meaning.
- HudLayout.cs is split first, without changing a number: HudColumnLayout.cs (minimap, clock, status strip, cards, toasts) and HudBarLayout.cs (vitals, skill bar, oxygen). Move every caller and test, delete HudLayout. After this prompt 140 owns the first file and prompt 139 the second.
- Window depth in UiWindowFrame.Draw: shadow of 3 rects expanded 4, 8, 14 px, offset y+6, black alpha 60, 34, 16 (skipped on Low); header band 38 px #1A2233 with 1 px black alpha 120 under it; ember line 2 px #F29A55 over 2 px #A85626. DrawDialog gets the same shadow and line. No icon, stud or ornament.
- UiSurface: card = white alpha 12 plus 1 px top light alpha 22. Slot: keep the rarity or selection bar under the cell. Hovered slot: four L brackets 8 px long, 2 px thick, #FAD67A, drawn 1 px outside the cell, static.
- UiButton: primary fill #A85626, hover #C46C34, pressed #82421E; 2 px top light white alpha 40; 3 px bottom lip black alpha 90; pressed hides the lip and moves the face 2 px down.
- Window opening: ModalTransition no longer scales the panel. It moves up from y+16 to 0 in 180 ms with EaseOutBack and closes to y+10 in 110 ms, snapped to whole pixels, while a veil of the window colour fades from alpha 255 to 0 in 140 ms. ReduceMotion: veil only. Move the modal pass of HudOverlayRenderer (713 lines) into ModalLayerRenderer in the same step.
- MenuButton maps onto the same colours: Singleplayer, Save, Done = primary; Multiplayer, Options and icon buttons = secondary (white alpha 26, hover #343E54); Quit = secondary with text #F05252, red fill #7E242A only on hover or focus; Delete stays red. Same light and lip. The focus ring stays 2 px #FAD67A. Keep the 120 and 60 ms fades and the snap without frame time.
- Server join dialog: DrawDialog instead of the ornate double frame. An error is text #F48888 with a 3 px red left bar instead of a full red box.
- Title in a new TitleWordmark class: drop shadow at +0,+6 px black alpha 120; ring of 16 copies at radius 3 px #0B0E14; lower rim at +2 px #7A4A24; face #E6C988; one copy at -1 px #FFF0C4 under the face for the top light. Under it a 220x2 px ember line that fades out at both ends, with an 8x8 px stepped diamond in the middle; splash line 10 px lower. First show: rise 10 px and fade in 320 ms ease-out-cubic, buttons follow 60 ms apart. No sheen. CARBON_MENU_MOTION=0 or ReduceMotion: no entrance.
- TextRenderer.DrawOutlinedString: when the offset is over 1.5 px, stamp rings every 1.5 px so any large outline is solid; thickness 1 at scale 1 stays exactly as now.
- Write docs/art/look.md with the ten rules; update hud-ui.md rules 1, 3, 5 and 6 and menu-ui.md rules 1, 2 and 4. MenuPalette contrast test stays green.
- Seen in the same captures: in the guild window the 'Invite to party' button covers the text of the member list (social_guild). Give it a place where it covers nothing, in both languages.

## Tasks

1. Do the split first, as its own commit without any change of look, and prove it with an unchanged capture or the existing tests.
2. Build every decision, in an order that keeps each commit green.
3. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after, English and Vietnamese at 1280x720: menu_start_out, menu_start_in, menu_login_errors (if it still gives no image, a capture of the join dialog), inventory_open, trade_merchant, quest_book, social_guild, plus the options page with the new toggle. Test: ReduceMotion makes UiSpring and ModalTransition land on the target in one step. Put pairs that show the result under `docs/screenshots/one-skin/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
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
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the other prompts of this look own (138 to 151).
