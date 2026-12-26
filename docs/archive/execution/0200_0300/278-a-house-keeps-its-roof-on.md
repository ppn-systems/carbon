# 278 — A house keeps its roof on, and a lamp lights its own place

> **Type:** feat
> **Scope:** desktop
> **Depends on:** 223 part 2, 256, 263, 267, 277
> **ADR:** none (docs/art/look.md and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/Roofs/**` (on master since 256)
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/FacadeRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StationFires.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StationLights.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StallLampLayout.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/PillarLampRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/ContactShadeBaker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/PavingBaker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StructureTileBaker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs`
> - `resources/art/structures/campfire.cvg.json`
> - `docs/adr/ADR-027-organic-village-layout-and-generated-buildings.md`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`
> - `docs/art/look.md`
> - `docs/screenshots/**`

## Context

A village is a set of glass boxes. RoofOpacity.NearAlpha is 0.3 at the walls and rises to 1 at 3.5 tiles (ADR-027 D15), so from the street furniture shows through every roof (village_roof_near, roof_stone). At night HouseLights.Collect adds the glow of the room and the light of the stove without asking whether the roof is closed, and StationFires does the same: red spots lie on closed roofs (roof_macro_night). WorldSceneRenderer draws actors first and then all fronts, so a front covers a villager who stands before it (roof_stone_swamp). ExteriorMaskPainter paints (3,4,8) at full alpha: from inside, the world is gone. StructureTileBaker.BakeFloors (20-43) bakes no floor under a door. StallLampLayout gives two pillars one light in the middle and 1.5 tiles north, and the light map then darkens the glass (stall_night). ContactShadeBaker draws a bar 0.9 tile wide under a round campfire. PavingBaker.SlabColor varies one grey by 0.92-1.05 and rolls wear per slab, so the hub is a grey field with stamps.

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

- **D1.** RoofOpacity: a roof is 1 from outside, 0.35 while its drawn area covers the body of a hero who stands outside, 0 for the building he stands in. FadeStartTiles and NearAlpha go. The target is a pure function of place. A class `RoofFade` (new, Roofs) moves each building to it in 180 ms; ReduceMotion jumps. A dated note under D15 of ADR-027 says so; the accepted text stays.
- **D2.** The light of a room and its stove is multiplied by (1 - roof opacity). Light from doors and windows stays. StationFires asks RoofOpacity.OfTile the same way.
- **D3.** A house front is sorted with the actors by its foot line. The roof above it stays in the roof pass. An actor whose feet are south of the front is drawn over it.
- **D4.** From inside, the yard is darkened with #0F172A at alpha 150, in three steps of 0.5 tile (50, 100, 150) from the walls. It is no longer black.
- **D5.** A door tile without FloorBeneath takes the floor of the room it opens into.
- **D6.** Every lantern has its own light at its glass: #FFB766, radius 74, strength 0.55. PairSpan goes. Glass and core are drawn a second time after the light map, in the pass that draws lit windows, only when gloom is over 0.35. At most 24 lantern lights a view, nearest first.
- **D7.** Contact shade follows the art. ContactShadeBaker takes left, right and foot of the opaque shapes, the near strip is 2 art pixels high and the far strip 1, both inset by 1 art pixel. Round art (campfire, barrel, pot) gets three stepped rows instead of a bar. The campfire gets an outline #141824.
- **D8.** Paving: three hues, #7E8490, #868078 (warm) and #747A88, chosen by patches of 4-7 slabs from a hash of the block, not per slab. In the hub a ring of #8E8271, 1 slab wide, lies around the waystone and the well. Cracks and moss come in groups of 2-4 slabs, one group per 40 slabs, none elsewhere.
- **D9.** ReduceFlashes: stoves and lanterns burn steady. Low: no second pass for the glass, one light for each pair, no yard steps (one tone, alpha 150).
- **D10.** Budget: at most 1,200 vertices a view more than master, no new draw call, 0 bytes a frame. Paving and shade are baked, so they cost nothing per frame.

## Tasks

1. Captures of today, then the tests named here, red first where they name a fault:
   - A_roof_is_opaque_from_the_street
   - A_roof_over_the_hero_shows_him_at_35_percent
   - No_light_of_a_room_passes_a_closed_roof
   - A_villager_before_a_front_is_drawn_over_it
   - The_yard_seen_from_inside_is_dim_and_not_black
   - A_door_tile_has_a_floor
   - Each_lantern_has_its_light_at_its_glass
   - The_shade_is_no_wider_than_the_foot_of_the_art
   - Neighbour_slabs_of_one_patch_share_a_hue
   - Roofs_and_lamps_allocate_nothing_in_a_frame
2. The decisions, one per commit, each with the old code deleted in it; take captures often, look at them at full size, and go on until they are beautiful, not only correct.
3. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, day and night where it matters:
   - village_roof_near
   - village_roof_in
   - village_forge_in
   - roof_stone
   - roof_stone_night
   - roof_stone_swamp
   - roof_macro_night
   - village_night
   - stall_night
   - interact_door
   - spawn_day
   - hub_people
   - body_walk_male
   - roof_behind (new: CARBON_DEBUG_SPAWN_POI=RiverVillage:OreExchange CARBON_DEBUG_SPAWN_OFFSET=3,-2 CARBON_DEBUG_START_HOUR=11 | CARBON_WEATHER=clear)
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

- Shape of roofs, snow roofs and flat clay roofs
- The stall turned to its side
- Season trees
- Lights that throw shadows
- Rules for houses in the engine
