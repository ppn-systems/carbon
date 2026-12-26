# 307 — A map worth unfolding

> **Type:** feat
> **Scope:** desktop
> **Depends on:** 240, 283, 284, 301
> **ADR:** none (no wire, stored-form or server change; docs/art/look.md and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Minimap/WorldMap/**`
> - `desktop/Carbon.Desktop.Hud/Minimap/Land/**`
> - `desktop/Carbon.Desktop.Hud/Minimap/MinimapTerrainCache.cs`, `desktop/Carbon.Desktop.Hud/Minimap/CellArt.cs`, `desktop/Carbon.Desktop.Hud/Minimap/CellColors.cs`
> - `desktop/Carbon.Desktop.Hud/Minimap/Pins/LandmarkGlyphs.cs`
> - `resources/localization/en.ini`, `resources/localization/vi.ini` (two legend lines)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`, `tools/screenshots/Carbon.ScreenshotTool/{CaptureWindowSamples,SceneCheck}.cs`, `tools/screenshots/README.md` (the map samples)
> - `docs/art/hud-ui.md` (the world map line), `docs/screenshots/307-*/**`
> - Caller edits only: `desktop/Carbon.Desktop.Hud/Windows/WorldMapWindow.cs`, `desktop/Carbon.Desktop.Hud/Elements/MinimapElement.cs`, `desktop/Carbon.Desktop.Hud/Minimap/MinimapRadarWidget.cs`, `desktop/Carbon.Desktop.Hud/Minimap/MinimapIconPainter.cs`, `desktop/Carbon.Desktop.Hud/Minimap/MapLook.cs`

## Context

Prompt 284 gave the map its signs, its brass rim, the ember arrow of the hero, one order of rank and names that do not lie on each other. Those stand, and are what this builds on. Read on master 72d1d0545 and seen in the pictures of prompt 284 (`docs/screenshots/284-a-map-worth-opening/`), this is left:

- **The bars are still there.** The unexplored is a plate #0B0F18 with clouds in #131B2B and #1C2740 (`MapColors`, `FogClouds`): next to a meadow or snow it reads as black, at both sides of `worldmap_snow` and `worldmap_village`. In `worldmap_far` some sixty small clouds lie evenly over the whole plot, against rule 7 below.
- **The edge is still a ruler line.** `FogEdge.Depth` eats 2 to 6 tiles in blocks of 2 and 3, with nothing longer than that. Explored land is made of whole chunks of 32 tiles, so the edge is a straight line with teeth, and in `worldmap_far` the land is a square.
- **A ledge reads as a road.** `LedgeShading` turns the ground brown (132, 98, 70); in `worldmap_open` a brown track crosses the meadow, and in `worldmap_village` a dotted one goes through the river. The world has no roads between villages, only the paving inside them, which the map shows in its own colour.
- **The minimap keeps a wrong edge.** `ChunkBaker` reads up to two tiles of the four neighbours for shores and ledges, and takes the chunk's own edge tile where one is not loaded. `ExploredChunks.Record` waits for the neighbours (`HasNeighbours`); `MinimapTerrainCache.Prepare` does not, and bakes again only what `Invalidate` names. A shore at the border of a chunk that came first stays wrong until the slot is used by another chunk or the chunk is changed.
- **A monster moves a village's name.** `MapNamePlacer.IsFree` asks every mark, also the dots of monsters and townsfolk: when one walks under a name, the name jumps to another side or goes away. Between places of one rank the order found decides, so a cave entrance can take the room of a village.
- **Zoom and Center jump.** `WorldMapUiState.AdjustZoom` sets the radius at once (factor 0.84), `CenterOnTile` the centre. The window has its own 180 ms rise (`ModalTransition`); the map in it does nothing but close one ring on the hero.
- **Off the plot only the hero has an arrow** (`WorldMapMarkCollector.AddHero`, `WorldMapRim`). A party member, the pin one is guided to and the quest goal just vanish.
- **Four kinds of village are one drawing in four colours** (`LandmarkGlyphs.DrawVillage`); shrine, caves and airship are smooth circles and diamonds among signs in cells. The legend has 13 rows and says neither which mark is oneself nor what the quest goal looks like.
- **Cost today:** River Village with the map open: 15 draw calls, 0 B a frame, p50 10.30 ms against 9.82 ms before 284, 3,700 vertices more, on a software renderer.
- `macro_spawn` is not a map: it is the world under the capture switch `CARBON_MACRO_VIEW`, which no player reaches. It gets no mark.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

Ten rules every prompt of this round follows. They stand in `docs/art/look.md` as well; where that file says more, it counts.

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

- **D1, the unexplored is unpainted paper.** The plot of the world map is one sheet of dark warm paper #2F2A26 from rim to rim; explored land is what somebody has painted on it. Its grain is cells of 4 px in #37312B, in a few loose groups with wide bare paper between them, held to world places, so faint that a change of zoom does not show in it. No clouds, no drift: `FogClouds`, `CloudShapes`, `CloudRun` and their tests go. The status strip and the minimap keep the glass #0B0F18 (`MapColors.Plate`); the paper is a colour of its own.
- **D2, the paint ends as paint does.** The edge gets a long wave: it eats 3 to 13 tiles, in bays and tongues of 16 to 40 tiles, with teeth of 0 to 2 tiles on them, and an outer corner of the land is rounded by about 10 tiles, so that no straight run is longer than 8 tiles. It never eats 16 tiles, so two edges of one chunk do not meet. A place that is marked or named keeps painted ground under its sign: within 10 tiles of it the edge eats at most 4. The last tile of land is ink, #6B5642; on the two tiles behind it the land is washed out toward the paper by 35 and 15 %, broken by the hash of the tile. The edge stays a pure function of the world place and of which neighbours are explored: two chunks meet without a step, and nobody sees the grid of chunks in `worldmap_far`.
- **D3, a ledge is a cliff, not a road.** No brown: the lip is the ground's own colour, lighter and warmer; the shade is the ground toward #121628, one tile wide, and every third to fifth tile it runs one tile further, like the strokes of a map maker. A water tile takes no lip and no shade. It is baked, so ground explored earlier keeps its old line; say so in the pull request, and touch neither the file nor its version.
- **D4, the minimap mends its edges.** A slot remembers which of the four neighbours were loaded when it was baked and is baked again when one more has come. Chunks without a picture go first; the three bakes a frame stay the limit. A neighbour that leaves changes nothing, and a chunk whose four neighbours were there is never baked again for this reason.
- **D5, the view of the map is one class.** The shown and the wanted centre and radius leave `WorldMapUiState`, which keeps the choices of the player (tools, filters, pins). A step of the wheel or of the buttons eases in 160 ms, ease-out; the tile under the cursor stays under it in every frame of it, and further steps add to what is wanted. Center and a click on a row of the pin list glide in 200 ms when the place is less than one plot away, else jump; the step that brings a chosen mark out from under the side panel glides too. A press on the plot stops the movement where it is; what is clicked is what is shown. Opening and a click on the banner of the guide set the view at once, and so does everything on a still map (`MapLook.Still`: Reduce Motion, Reduce Flashes, Low). The factor 0.84, the limits and `WorldMapZoomLimit` stay.
- **D6, the sheet unfolds.** In the first 220 ms after the opening the sheet lies open from the middle to both sides, ease-out: two halves of the folded paper, #3D362F with a lit fold line #5A4F43 of 2 px, move off the plot. Then the ring closes on the hero as now. It is drawn over the plot alone, takes no input and holds back none. Closing is the window's own 110 ms. A still map opens without it.
- **D7, names have a rule.** What walks by itself (`MapMarkKind.Actor`) no longer moves a name; the name lies on it. This narrows one rule of 284 on purpose, and its test with it: no name lies on another name or on any other mark. Places are served village, shrine, cave; a cave has its name from 1.2 px a tile, villages and shrines from 0.6 as now.
- **D8, what one looks for has an arrow on the rim** when it lies off the plot: party members (with name), the pin or the death mark one is guided to, and the quest goal, 10 px in its own colour, under the arrow of the hero. Nothing else: not other pins, not monsters, and nothing whose marks a filter hides. The same class places all of them. They come from what `MapSources` holds already.
- **D9, places have silhouettes.** River village: the two gabled houses of today. Desert: two flat roofs and a dome. Snow: a log house under a steep white roof with smoke of 2 cells. Swamp: a house on four posts. Shrine: a small gate on a step. Cave: a dark arch in rock with a lantern; its exit: the same arch with a ladder and daylight. The balloon: an envelope of three bands over a basket. All in cells through `CellArt`, lit from the upper left, one outline, told apart in black at 16 x 12 cells and as the small ones of the minimap. The mapped colours of today stay.
- **D10, the legend** gets a first row for the hero and one for the quest goal, 15 rows, in both languages.
- **Left alone, because it reads well:** signs of the land, water, coast lines, roofs and paving, the hero's arrow and ring, rim, pins and their panel, toolbar, keys, scale bar.

## Tasks

1. Captures and frame figures of today (`CARBON_FRAME_STATS=360`, three runs with the map open at River Village, three in the world). Then the tests, red first where they name a fault:
   - A_neighbour_that_arrives_mends_the_minimaps_shore (equal to a bake with all four loaded)
   - A_chunk_with_all_its_neighbours_is_baked_once
   - A_missing_chunk_is_baked_before_one_is_mended
   - The_edge_of_the_land_has_no_straight_run_over_eight_tiles
   - Two_chunks_meet_without_a_step_at_the_edge_and_at_a_corner
   - A_ledge_is_never_brown_and_never_on_water
   - A_monster_walking_under_a_name_does_not_move_it
   - A_village_is_named_before_a_cave
   - The_tile_under_the_cursor_stays_there_through_a_zoom
   - A_click_during_a_zoom_hits_the_pin_that_is_shown
   - On_a_still_map_the_view_is_there_at_once_and_nothing_unfolds
   - A_friend_off_the_map_has_an_arrow_and_another_pin_has_none
   - The_signs_of_places_differ_in_black
   - The_open_map_allocates_nothing_also_while_it_zooms
2. The decisions, D4 first, one per commit, each with the old code deleted in it; take captures often, look at them at full size, and go on until they are beautiful, not only correct.
3. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, at most 12 files of 200 KB:
   - worldmap_village
   - worldmap_open
   - worldmap_snow
   - worldmap_pins
   - worldmap_far
   - worldmap_panned
   - party_map
   - worldmap_desert (new: CARBON_DEBUG_SPAWN_POI=DesertVillage CARBON_DEBUG_START_HOUR=11 | CARBON_WEATHER=clear CARBON_CAPTURE_MODAL=map)
   - worldmap_swamp (new: CARBON_WORLD_SEED=2 CARBON_DEBUG_SPAWN_POI=SwampVillage CARBON_DEBUG_START_HOUR=11 | CARBON_SEED=2 CARBON_WEATHER=clear CARBON_CAPTURE_MODAL=map)
   - worldmap_legend (new: as worldmap_village with CARBON_CAPTURE_MODAL=map_legend, a new sample that opens the legend)
   - a minimap at a shore, and worldmap_open on Low

   The new scenarios stand beside the other `worldmap_*` lines, not at the end of the file.
4. The world map line of `docs/art/hud-ui.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): the paper, the edge, the view and its easing, the unfolding and the arrows on the rim are classes of their own; what is shown when is a pure function of time and state, apart from the class that draws it. A rule stands once; more partial files are no split. At most seven constructor parameters, and the long `Render` and `HandleInput` lists do not grow.
- No compatibility with older versions of code: old code and its tests go in the commit that replaces them. No forwarding member (the setters of `WorldMapUiState` go with their callers), no interface with one implementation.
- The map shows only what the client explored or was told. No new landmark kind, no village at a place nobody has seen, nothing computed from the world seed for unexplored ground.
- No wire, stored-form or server change; `ExploredMapSnapshot.FileVersion` stays 1. No new texture, atlas size and filter stay; at most 16 pictures a frame on the world map as now.
- 0 bytes per frame in steady state, and also during zoom and unfolding.
- Zero warnings, no suppression; no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] `git grep -nE "FogClouds|CloudShapes|CloudRun" -- desktop tests` finds nothing.
- [ ] A map file written before the change opens with all its chunks, places and pins.
- [ ] With the map open and still: no more draw calls and fewer vertices than the base, and the median p50 of nine runs, base and branch by turns, is not above the base's by more than 0.1 ms; in the world with the minimap the median does not grow by more than 0.1 ms. Both tables are in the pull request.
- [ ] Reduce Motion, Reduce Flashes and Low hold the map still, with a test.
- [ ] In each capture the hero is the first thing the eye finds, and no black bar and no straight edge of the land is left. The pictures of task 3 are linked.
- [ ] No existing assertion got weaker but the one D7 names, and the depth in `FogEdgeTests` follows D2; the pull request lists each changed test with its reason. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Own names for villages, waystones or homes on the map, roads between villages, shared maps, travel from the map, new pin kinds: each needs data the client does not have or keep.
- The macro view and the plates over figures in the world.
- The look of the minimap's bezel and its banner, the side panel, the codex pages.
- Faults you find: list them in the pull request, do not repair them.
