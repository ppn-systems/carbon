# 282 — A fall and a breakthrough are moments

> **Type:** feat
> **Scope:** desktop
> **Depends on:** 222, 223 part 2, 257, 264
> **ADR:** none (docs/art/look.md and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Banners/DeathScreenWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Banners/DeathMotion.cs`
> - `desktop/Carbon.Desktop.Hud/Banners/LevelUpBannerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Banners/RealmBannerMotion.cs`
> - `desktop/Carbon.Desktop.Hud/Banners/AchievementBannerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/HudTopStack.cs`
> - `desktop/Carbon.Desktop.Hud/Rift/RiftRunWidget.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/Skills/**`
> - `desktop/Carbon.Desktop.Rendering/Effects/Moments/**` (new)
> - `desktop/Carbon.Desktop.Rendering/World/FireworkRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldEffectsPass.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`
> - `docs/art/hud-ui.md`
> - `docs/art/look.md`
> - `docs/screenshots/**`

## Context

The two largest moments of a run happen behind cards. DeathScreenWidget.Origin centres a window of 560 x 232 on the body of the hero, under a veil of alpha 168 (death_screen). A breakthrough is only a band at the top (LevelUpBannerWidget); nothing happens at the hero, and other players see nothing. HudTopStack.AchievementTop is 240 and Place never lifts a card, so the banner lies on the plate and hair of the hero with nothing above it (achievement_banner, fish_catch_shore). The rift card is 360 x 88 or more from 96 down, over the boss, and the respawn line hangs 36 px lower on the plate of the hero (rift_boss, rift_fallen). The cast of a skill puts a white disc on the chest (skill_cast_day). FireworkRenderer draws smooth lines and circles of 2.6-3.5 units and adds no light.

The names in brackets are capture scenarios of `tools/screenshots/scenarios.txt`; take them first, on the base, and look at them.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

Ten rules every prompt of this round follows. They stand in `docs/art/look.md` as well.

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
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new draw call per frame, at most +0.3 ms CPU p50 on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

- **D1.** Death: the first 0.9 s belong to the fall. No window; the veil rises from 0 to alpha 110, with a clear ellipse of 5 x 3.5 tiles around the body. Then the window comes in from below in 200 ms, its foot 40 px above the hotbar line. Buttons work from its first frame. Enter counts only after the window stands.
- **D2.** The window is a HudPlate with a 3 px bar in #BC4C52. Order: cause, gold dropped with its clock, two buttons. The body and the dropped gold stay visible.
- **D3.** A breakthrough plays at the hero for 1.6 s: 0-0.25 s cells are drawn to the feet, at 0.25 s a ring of cells opens to 2.5 tiles and is gone at 0.7 s, 24 motes rise until 1.6 s, light in the colour of the realm (radius 220, strength 0.7, falls to 0 at 1.2 s). `BreakthroughMoment` (new, Effects/Moments) is a pure function of age; `BreakthroughPainter` (new) draws it.
- **D4.** Other players' breakthroughs play when the realm of a visible player rises; the client already receives the realm for the title of the plate. If the values it holds do not allow this without a new packet, leave it out and say so in the pull request.
- **D5.** The banner of the breakthrough starts at 0.5 s. The achievement banner is a HudPlate with the icon (24 px) and a 3 px bar in #E0CA98, 180 ms in, 130 ms out.
- **D6.** HudTopStack: a card moves up when nothing is above it. The lowest edge of the stack is 32 % of the height of the screen. A card that would end lower waits, at most 6 s, then takes the place of the oldest banner.
- **D7.** Rift run card: one line of 300 x 34 with room, monsters left and clock; the two rules and the button to leave show on hover or while the cursor is free. Members who are down follow as one line. The respawn wait stands in the window of D1.
- **D8.** No skill paints on the body of the caster. First name the painter of the disc in skill_cast_day (candidate: the core of WeaponReleasePainter.Staff, 8 units above the feet). The flash moves to the hand or the head of the weapon, 7 cells at most, 90 ms, and gives a light in the colour of the skill (radius 90, strength 0.5, 200 ms).
- **D9.** Firework: the rise is a trail of 5 cells. The burst is 28 sparks of 1-2 art pixels, each with 2 cells of tail, that fall and go out in clusters. One light: radius 260, strength 0.5, 0.4 s.
- **D10.** ReduceMotion: no draw-in, no ring, the window only fades. ReduceFlashes: no light flash; ring and burst at half alpha. Low: no motes, no lights.
- **D11.** Budget: breakthrough 700 vertices, firework 340, flash 60, at most 4 moments at once, no new draw call, 0 bytes a frame.

## Tasks

1. Captures of today, then the tests named here, red first where they name a fault:
   - The_window_of_death_does_not_cover_the_body
   - The_window_waits_for_the_fall
   - A_breakthrough_is_a_pure_function_of_its_age
   - Reduced_flashes_leave_no_light_in_a_moment
   - A_lone_banner_starts_at_the_top
   - The_top_stack_ends_above_the_hero
   - The_rift_card_is_one_line_until_asked
   - No_flash_of_a_cast_touches_the_chest
   - A_firework_has_only_whole_art_pixels
   - Moments_allocate_nothing_in_a_frame
2. The decisions, one per commit, each with the old code deleted in it; take captures often, look at them at full size, and go on until they are beautiful, not only correct.
3. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, day and night where it matters:
   - death_screen
   - death_screen_night
   - levelup_banner
   - achievement_banner
   - fish_catch_shore
   - rift_room
   - rift_boss
   - rift_fallen
   - season_firework
   - skill_cast_day
   - skill_cast_night
   - break_early (new: the variables of levelup_banner + CARBON_CAPTURE_FRAMES at 0.3 s)
   - break_late (new: the same at 1.0 s)
   - fall_first (new: the variables of death_screen at 0.5 s)
4. The rules that changed in the documents of the declared paths.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): what is shown when is a pure function of time and state, apart from the class that draws it; a rule stands once.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation unless a test needs it.
- 0 bytes per frame in steady state; budgets as decided, measured with `CARBON_FRAME_STATS` on the scenes of task 3 against the base.
- No wire, stored-form or server change; no new package or project.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] Reduce Motion, Reduce Flashes and Low do what the decisions say, each with a test or a capture.
- [ ] The pull request shows the pictures of task 3 and the frame figures of base and branch.
- [ ] No existing assertion got weaker. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Rules and price of death (server)
- The pose of the fall
- New sounds
- The card of the target and the boss bar (222, the-hud-at-a-glance)
- The rift result window
