# 277 — Nothing stands on the hero

> **Type:** fix
> **Scope:** desktop, engine
> **Depends on:** 222, 223 part 2, 249, 257, 264, 267
> **ADR:** none (docs/art/look.md and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Overlays/**`
> - `desktop/Carbon.Desktop.Rendering/Feedback/CombatTextFeed.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/FloatingCombatText.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/VfxBadges.cs`
> - `desktop/Carbon.Desktop.Rendering/World/AirshipBalloonRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/HeroSight.cs` (new)
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs`
> - `desktop/Carbon.Desktop.Hud/Targeting/InteractionPrompt.cs`
> - `desktop/Carbon.Desktop.Hud/Targeting/InteractionPromptWidget.cs`
> - `desktop/Carbon.Desktop/Gameplay/Interaction/InteractionController.cs`
> - `engine/Carbon.Maps/Props/MapProp.cs` (removal of IsUnderCanopy only)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tests/engine/Carbon.Maps.Tests/PropDomainTests.cs`
> - `tools/screenshots/scenarios.txt`
> - `docs/art/look.md`
> - `docs/screenshots/**`

## Context

In a fight the player cannot see his own hero. NameplatePlacement places up to 64 plates and moves each at most 2 steps up, but it knows only other plates. In boat_wood_rest, party_fight and pet_fight a plate lies on the hero's face; in cast_badge the badge lies under a plate. NameplateLayout.BesideSail returns early unless the view is Side, so in boat_up and boat_down the plate touches the mast, and its crown (rig height + 4) ignores the hat. LootLabelRenderer raises every name 30 px in one yellow, so names lie on their items. CombatTextFeed.Add (line 91) shifts only the Xp kind, so two ticks print '-7 -II III'. InteractionController.BuildPrompt anchors the prompt a fixed 0.55 or -0.6 tile from the target. WorldSceneRenderer line 778 fades a crown only when the feet are in the circle of MapProp.IsUnderCanopy; trunks and the balloon never fade.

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

- **D1.** `OverlayReserve` (new, Overlays) holds at most 8 screen rectangles for one frame, in fixed order: head and chest of the hero, badge or cast arc of the hero, head of the target, mast and sail of the hero's boat. It is a struct filled from state and draws nothing.
- **D2.** NameplatePlacement takes the reserve. A plate tries: own place, 1 step up, 2 steps up, half its width left, half its width right, below the feet. The first free place wins. The plate of the target is placed first, then near ones, then far ones. A plate with no free place is not drawn, except the target's and the hero's, which take the last place.
- **D3.** A plate keeps its place until that place is taken or a better one has been free for 0.4 s (NameplateMemory). It moves in 120 ms. With ReduceMotion it jumps.
- **D4.** The plate of the hero stands above the highest point of what he wears: rig height, plus the hat height read from the worn art, plus 4 px. BesideSail applies to all views. In Up and Down the plate goes to the side of the sail that is away from the wind.
- **D5.** A loot name stands 6 px above the drawn top of its icon, in the rarity colour (common #ECF0F5, then #5CB868, #4C92E6, #B068E2, #EEA034), with outline #0F172A. Names of one heap stack upwards, 14 px each, at most 4, then one line '+n'.
- **D6.** Numbers of one target that start within 0.25 s take slots: 0, +16 px, -16 px, +32 px sideways, each 10 px higher. The rule lives in CombatTextFeed. CombatTextMotion stays a pure function of age.
- **D7.** BuildPrompt gives the rectangle of the thing instead of a point. The prompt stands 8 px under it. If that touches the hero's rectangle, it stands 8 px above the thing.
- **D8.** `HeroSight` (new) answers one question: how opaque is a thing that is drawn over the hero? It tests the drawn box of crown, trunk or balloon against the hero's box from feet to hat. Covered: 0.35; else 1; change over 160 ms. Trunks count only when the feet of the hero are north of the trunk's foot. Remove MapProp.IsUnderCanopy.
- **D9.** ReduceFlashes changes nothing here. Low is the same: no vertex is added.
- **D10.** Budget: 0 new vertices except the '+n' line, 0 new draw calls, 0 bytes a frame.

## Tasks

1. Captures of today, then the tests named here, red first where they name a fault:
   - No_plate_covers_the_head_of_the_hero
   - The_plate_of_the_target_is_placed_first
   - A_plate_stays_until_a_better_place_was_free_for_400_ms
   - A_plate_stands_clear_of_the_sail_in_every_view
   - A_hat_lifts_the_plate
   - Two_ticks_on_one_target_do_not_share_a_place
   - A_loot_name_has_the_colour_of_its_rarity_and_starts_above_the_icon
   - A_prompt_covers_neither_the_thing_nor_the_hero
   - A_crown_over_the_head_fades_though_the_feet_are_outside
   - Placing_64_plates_allocates_nothing
2. The decisions, one per commit, each with the old code deleted in it; take captures often, look at them at full size, and go on until they are beautiful, not only correct.
3. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, day and night where it matters:
   - boat_wood_rest
   - boat_up
   - boat_down
   - party_fight
   - pet_fight
   - plates_fight
   - cast_badge
   - loot_row
   - loot_row_night
   - interact_trade
   - wood_tools
   - savanna
   - airship_flight
   - crown_over_hero (new: CARBON_DEBUG_SPAWN_BIOME=AncientForest CARBON_DEBUG_START_HOUR=11 | CARBON_WEATHER=clear; hero 1 tile north of a trunk)
   - ticks_two (new: CARBON_DEBUG_START_HOUR=11 CARBON_DEBUG_STATUS_EFFECTS=v1;poisoned:110000:2:2;bleeding:40000:1:3 | CARBON_WEATHER=clear)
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
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Look and content of the plates
- Top cards, banners and the rift card (a-fall-and-a-breakthrough)
- Roofs (a-house-keeps-its-roof-on)
- Which target is chosen (267)
