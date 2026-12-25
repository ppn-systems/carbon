# 279 — A body in the water

> **Type:** feat
> **Scope:** desktop
> **Depends on:** 222, 263, 264
> **ADR:** none (docs/art/look.md and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/WadingRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Boats/**`
> - `desktop/Carbon.Desktop.Rendering/Water/**`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/AmbientAnimator.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/MoonPools.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Fishing/FishingBitePainter.cs`
> - `desktop/Carbon.Desktop.Hud/Water/UnderwaterFilterWidget.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`
> - `docs/art/look.md`
> - `docs/screenshots/**`

## Context

Water is where the hero looks worst. WadingRenderer lays a polygon at least 1.45 body radii wide with alpha 170-245 over him, so he stands in a coloured bucket (water_swim, body_swim_male). DrawDiver adds a capsule of 1.15 half widths, alpha 135, also on fish (water_dive). UnderwaterFilterWidget.DrawCaustics draws thin circles in screen space that follow the camera, also at the surface with alpha 60 (UnderwaterLook.For). The wake is three dashed lines like a road, and the hull stands on the sea without a waterline (boat_sail, boat_wake_wood); on a beach its water marks lie on sand. DrawSheen draws a smooth streak 1.5 units high. MoonPools never asks what the ground is, so moonlight for a clearing lies on the sea. The '!' of a bite reads as a trowel (fish_bite_shore).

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

- **D1.** The part of a body under the water line is drawn again from the same rig, cut at the line, in the water colour at alpha 110 (shallow) to 190 (deep). Nothing outside the outline of the body is tinted. The veil polygon goes.
- **D2.** The water line is one row of cells 1 art pixel high in #CFE3EE at alpha 150. It is the width of the body at that height + 2 cells on each side, with one gap that wanders along it in 1.6 s.
- **D3.** Rings are cells on an ellipse 2:1, one ring every 0.9 s while moving and every 2.4 s at rest, life 1.1 s, broken in 4 arcs of 60 %. A body has at most 2 rings.
- **D4.** A diver has no capsule. His colours move 35 % to the water colour of his depth, and 3 bubbles of 1-2 art pixels leave the mouth every 2 s. Animals take the same path.
- **D5.** Delete DrawCaustics. While diving, light moves on the sea bed: clusters of 3-7 cells in world space, #9FD6E0 at alpha 28, one per 3 x 3 tiles, drift 6 units/s. At the surface nothing is drawn on the screen.
- **D6.** Glint: 2-4 runs of 1 art pixel height and 2-5 length, stepped by one row, alive 0.7 s, one per 12 water tiles. None while diving.
- **D7.** Boat: a waterline of 1 dark row (#1E3A5F, alpha 170) and 1 foam row, broken, along the hull. The wake is a V of foam clusters that open 14 degrees to each side, clusters 2-5 cells, life 1.4 s, thinner with age; the middle stays calm. On a tile that is not water neither is drawn.
- **D8.** MoonPools asks the ground: no pool on water, in deep shade of trees or in a cave. The sea gets one broken glitter lane toward the moon, 3 tiles wide, from the cells of D6 in #7F9CE0.
- **D9.** The boss of the abyss gets a rim light in CreatureLights: #6FC8FF, radius 1.2 body heights, strength 0.35, behind its upper left. The '!' of a bite is 2 x 5 cells + gap + 2 x 2 cells in #E0CA98 with outline.
- **D10.** Each rule is a pure function of time and state in its own class (`WaterLine`, `BodyRings`, `SeaBedLight`, all new in Water/). ReduceMotion: rings, bubbles and glints stand still at half alpha. ReduceFlashes: no glints. Low: waterline and tint only.
- **D11.** Budget: 260 vertices a body, 900 a boat, 1,500 for bed light and glints a view, no new draw call, 0 bytes a frame.

## Tasks

1. Captures of today, then the tests named here, red first where they name a fault:
   - Water_tints_nothing_outside_the_body
   - A_ring_is_broken_and_a_body_has_two_at_most
   - No_water_is_drawn_in_screen_space
   - Bed_light_shows_only_while_diving
   - A_boat_on_sand_has_no_waterline
   - The_wake_opens_to_both_sides_and_leaves_the_middle_calm
   - No_pool_of_moonlight_lies_on_water
   - Reduced_motion_holds_rings_and_bubbles_still
   - A_swimmer_allocates_nothing_in_a_frame
2. The decisions, one per commit, each with the old code deleted in it; take captures often, look at them at full size, and go on until they are beautiful, not only correct.
3. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, day and night where it matters:
   - water_swim
   - water_dive
   - water_abyss
   - body_swim_male
   - body_swim_female
   - body_dive_female
   - wading_walk
   - wading_night
   - boat_sail
   - boat_night
   - boat_wake_wood
   - boat_board
   - fish_bite_shore
   - swim_moving (new: the variables of water_swim + CARBON_AUTO_WALK=1,0)
   - sea_moonlight (new: CARBON_DEBUG_SPAWN_BIOME=ShallowWater CARBON_DEBUG_START_HOUR=0 | CARBON_WEATHER=clear)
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

- The line of the shore and foam on it (263)
- Swim poses
- Depth, breath and current in the engine
- Reflections
