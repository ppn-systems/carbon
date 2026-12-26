# 285 — Props, roofs and ledges drawn again

> **Type:** feat
> **Scope:** desktop, resources (art)
> **Depends on:** 223 part 2, 260, 263, 278
> **ADR:** none (docs/art/look.md and ADR-111 keep their rules)
> **Declared paths:**
> - `resources/art/structures/{market_stall,roof_pillar,peach_blossom,kumquat_tree}.cvg.json`
> - `resources/art/mounts/**`
> - `resources/art/characters/**` (the ride clips only)
> - `resources/art/items/{copper,gold,iron,steel}_ingot.cvg.json`, `resources/art/items/{gold,iron}_ore.cvg.json`
> - `resources/art/items/*_seed.cvg.json`, `resources/art/items/scroll_{arcane_focus,axe_mastery,blade_mastery,bow_mastery,pickaxe_mastery,unarmed_mastery,whirlwind}.cvg.json`
> - `resources/art/README.md`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/{ChunkGeometryBaker,RoofSnowPainter}.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/Cliffs/**` (on master after 263), `desktop/Carbon.Desktop.Rendering/World/Terrain/CliffBaker.cs` (if 263 kept it)
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/Roofs/**`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/{FootprintArt,StructureTileBaker,PlacementGhostRenderer,ConstructionSiteRenderer,PillarLampRenderer,StallLampLayout}.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/{MountPose,MountPoseInput,MountPresenter,MountChoreography,MountStride,MountScene,RiderPlace,RiderSeat}.cs`
> - `desktop/Carbon.Desktop.Rendering/World/GroundPass.cs`, `desktop/Carbon.Desktop.Rendering/World/Actors/{ActorFooting,ActorFeedbackRenderer}.cs` (the shadow under a mount only)
> - `desktop/Carbon.Desktop.VectorArt/CompiledStructureArt.cs`, `desktop/Carbon.Desktop.VectorArt/Dtos/CvgStructureBlueprintDto.cs`, `desktop/Carbon.Desktop.VectorArt/Compilation/StructureArtCompiler.cs` (on master after 260), `desktop/Carbon.Desktop.VectorArt/Rendering/VectorMeshBaker.cs` (the turn of a footprint)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/**` (scenarios, and what the capture tool lacks for them)
> - `docs/art/look.md`
> - `docs/screenshots/**`

## Context

Ten things a player meets often still look unfinished. The names in brackets are capture scenarios of `tools/screenshots/scenarios.txt`; take them first, on the base, and look at them.

1. **Ledges** (lush_plains, jump_dust, mount_ride): a step one level high reads as a railway track. `CliffBaker` draws a ruler-straight face (`FaceHeight`, 14 units) and side strips (`SideWidth`, 11 units less a jag of up to 3) with square uprights; both levels have one value, so nothing says which is higher. 263 splits this code into `Cliffs/` and keeps its look.
2. **Ground marks** (lush_plains): `ChunkGeometryBaker.BakeTileMicroDetails` puts one variant of the biome on 14 % of the tiles of lush plains (4-26 % elsewhere; the chance comes from the biome art), always at the same place in the tile or its mirror. The same pair of flowers repeats in rows.
3. **Turned market stall** (village_desert, village_snow, village_swamp): `VectorMeshBaker.StampFootprintShapes` turns the front view by quarter turns. Facing east or west the awning is a vertical strip and the fruit and posts lie sideways; the light turns with them.
4. **A multi-tile ghost** (no scenario yet): `FootprintArt.Draw`, used by the placement ghost and the building site, draws the whole art once on every tile of the footprint and ignores the turn (both callers know it: `RotationFor`, `ConstructionMarker.Rotation`). A 2x1 piece is two overlapping copies. Found by reading; confirm it with a test.
5. **Stall posts and lamp pillars** (village_temperate, spawn_day): `roof_pillar.cvg.json` is a grey plinth, a grey block and an octagon lid. Four of them round a stall read as grave stones, in wood, snow and sand villages alike.
6. **Mounts from the front** (mount_stand_wolf, mount_stand_stag, mount_stand_horse): the rider's head stands on the animal's head, the chest is hidden and the boots stick out at its cheeks like ears. The south seats in `mounts/catalog.cvg.json` are -21 and -22.
7. **Gallop shadow** (mount_stag, mount_ride): for about half of the `run` clip all four hooves are in the air, the lowest up to 7.6 units, while the shadow keeps its size (its upper edge lies 5.3 units above the foot line), so from the front the animal hovers over it. `GroundPass` draws the shadow of a ridden mount from `ActorFooting`, not `MountPresenter`.
8. **Snow roofs** (village_snow, village_snow_macro): `RoofSnowPainter.Cap` lays flat white rectangles over the top 30-40 % (`DepthShare`), with at most 8 low lumps on an edge that still reads as ruled. It reads as a missing texture.
9. **Desert roofs** (village_desert, village_dsrt_macro): every house reads as one flat tan box with a few specks: the parapet, hatch, jars and patches of `FlatRoofPainter` are close in value and stand at the same places on every house.
10. **Told apart by colour only, or not at all** (season_tet; the items have no scenario yet): `ItemArtShapeTests.s_intendedTwins` holds four ingots, two ores, six seeds and seven skill scrolls with one drawing each. The peach tree is five balls beside a pole; the kumquat is a green triangle with four dots, like the Christmas tree.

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

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so. "px" is an art pixel; a tile is about 21 px.

- **D1, a ledge is a step.** The higher ground ends in a lip 2 px wide: its own colour one value lighter, hanging over in runs of 3-7 px. A south face is broken stones 3-7 px wide in the biome's three rock colours, with top and bottom edges that move by up to 2 px, and a shade of 3 px on the lower ground. A side is stepped stones 6-8 px wide, never a flat strip, with its shade on the lower side only. Sides and faces meet in a corner stone. Collision, height and the chamfer rule do not change.
- **D2, marks grow in patches.** A pure function of world position says where patches lie; a patch holds 3-7 marks of one variant, each moved on the pixel grid by its hash, and at least 2 tiles of bare ground lie between patches. Chunk borders do not show. The number of marks over a large area stays at most today's.
- **D3, a stall has four sides.** A structure's art may carry its own drawing for each facing: south is `shapes`; north, east and west are new fields of the art file, all three or none. A facing is where the front looks, not the name of the rotation: `StructureRotation.North` draws the south facing, `East` (a quarter turn clockwise) the west one, `South` the north one, `West` the east one, as `GetRotatedInteractionCell` already places the customer. Art with them is never rotated, art without them is turned as today. The stall gets all four: from the side a 1x2 footprint, the awning a sloped roof over the counter, goods in front of it, posts upright, lit from the upper left. West is drawn, not a mirrored east. A turned drawing keeps the three values of each material: awning red and cream, wood, goods, outline `#0F172A`.
- **D4, one painter of a footprint.** The ghost and the site draw a multi-tile piece once, at its anchor, in the facing it will have, with the same choice of drawing as the baked tile. That choice stands in one place. A one-tile piece looks as today, except that turned furniture is now turned in the ghost and the site as well, like its baked tile.
- **D5, a post is a post.** A timber post 4 px wide and about 20 px high (3 wood values), a stone foot 8 x 3 px (3 values), a cap beam 8 x 2 px, outline. No octagon. The lantern hangs under the cap; glass and light move with it.
- **D6, the rider is seen.** From the front and the back the rider's head, shoulders and at least 4 px of chest stand clear above the animal's head (ears and antlers may frame them); the legs hang along its flanks, below its cheeks. Seats, the ride clip and the animal's front drawing may change; the side view keeps its picture. The name plate follows the seat as today.
- **D7, hooves and shadow belong together.** In the front and back views the lowest hoof is at most 3 px (4.5 units) above the foot line at every time of `run`, about where the shadow's upper edge lies, and the shadow shrinks by up to 15 % while all four hooves are off the ground. The side gallop keeps its reach.
- **D8, snow lies on the roof.** It covers 70-80 % of a sloped roof and follows its two slopes: lit side `#E8EEF8`, shaded side `#C4CEE4`, blue shade `#9AA6C8`. A crest line on the ridge, a ragged lower edge in steps of 2-5 px, 1-2 px hanging over the eaves with shade under it, roof material showing in runs at eaves and gables. Flat roofs keep a rim, as a drift with a thicker upper-left corner. Which houses carry snow does not change.
- **D9, a clay house.** A parapet 4 px wide with a lit crest and 3 px of inner shade; the deck at least one clear value darker than the crest; beam ends 2 x 2 px every 8 px along the south face; one cluster of roof things chosen by the house's hash (cloth awning, drying mat, jars, stair hatch), about 12 x 8 px. Three clay values and outline, plus at most three colours for the cluster.
- **D10, each thing has its own outline.** Ingots: copper a round bar, iron a plain trapezoid, gold a stack of three, steel a long bevelled bar. Ores: gold in veins on a low wide rock, iron in square chunks on a tall one. Seeds: each sack or heap carries its crop (carrot, flower, potato, pumpkin, tomato, wheat ear) large enough to read in black. Scrolls: each carries its skill's sign as part of the outline (axe head, blade, bow, pick, fist, star, spiral). All stay in the 20-unit box with 3 values per material and outline `#0F172A`. These four families leave `s_intendedTwins`.
- **D11, the trees of Tet.** Peach: a glazed pot, a crooked trunk with three branches, 25-30 blossoms of 2 x 2 px in clusters on the branches (`#F472B6`, `#F9A8D4`, one dark), a few buds, gaps to see through. Kumquat: a pot, a tall oval crown of clustered leaves (3 greens), 14-18 oval fruit 2 x 3 px (`#F59E0B`, `#FBBF24`). Each about 32 px high as drawn at the festival, where the art is drawn at 1.5 times, so one unit of these two files is one px; built from cells, no smooth ball. Their item icons stay.

## Tasks

1. Captures of today. Add the scenarios that are missing, each on its own line and not at the end of the file: a ledge with a south face, a side and a corner; a stall facing each of the four ways; a placement ghost of a turned stall; a bag with all D10 items; the three mounts seen from behind. The capture tool cannot hold a turned ghost today: add what it lacks, or draw stall and ghost on a sheet of `tools/screenshots/filmstrip.sh`. Then the tests, red first where they name a fault:
   - A_ghost_of_a_two_tile_piece_is_drawn_once
   - A_stall_facing_east_is_drawn_from_its_own_shapes
   - Ground_marks_stand_at_different_places_within_their_tiles
   - A_rider_from_the_front_shows_head_and_chest
   - A_galloping_hoof_stays_near_its_shadow
   - Snow_has_no_straight_lower_edge_over_the_whole_roof
   - `ItemFiles_SameShapeGeometry_OnlyForTheIntendedFamilies` with the four families removed
2. D4, then D3, then the other decisions, one per commit, each deleting what it replaces. Look at every picture at full size and go on until it is beautiful, not only correct. Judge silhouettes in solid black.
3. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, `GRAPHICS_QUALITY=high` (without it a capture runs on Low): lush_plains, jump_dust, mount_ride, village_temperate, village_desert, village_snow, village_swamp, village_snow_macro, village_dsrt_macro, stall_night, spawn_day, season_tet, mount_stand_wolf, mount_stand_stag, mount_stand_horse, mount_stag and the new ones; village_snow also at night and on Low.
4. `docs/art/look.md` (ledges, roofs, mounts, facings) and `resources/art/README.md` (facing fields, twin families).

## Constraints

- The ten rules of The look. Tiles, collision, footprints, village layout and wire do not change; nothing under `engine/` or `server/` changes.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): which drawing, which patch and where the snow ends are pure functions, apart from the classes that draw; a rule stands once; more partial files are not a split; at most seven constructor parameters.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation unless a test needs it.
- The guards of the art stay and hold: `VectorArtCatalogTests` (convex polygons of 3-12 points), `ItemArtShapeTests`, `ItemArtQualityTests` (shape counts, box, `item_art_baseline.json` unchanged), `MountArtTests`, `MountRideTests`, `MountLookTests`, `RoofSnowTests`, `VillageLookTests` (quad budgets), `CliffBakerTests`, `StructureBakerTests`, `TerrainBakeTests`, and `python3 -I tools/audit/art_entries.py`.
- The fingerprints of roofs (`RoofFingerprintTests`), cliffs (263) and structures (`StructureQuadRecordTests`) change on purpose here: record them anew in the commit that changes the picture, and only for what that decision draws.
- 0 bytes per frame, no new draw call, `frame-budgets.json` not raised; vertices and bake time of a chunk at most 1.25 times the base.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] `s_intendedTwins` is shorter by four families and nothing was added.
- [ ] No capture shows a stall with sideways goods or posts, in any of the four facings.
- [ ] The pull request shows every picture of task 3 before and after, and the vertex, bake and frame figures of base and branch.
- [ ] No existing assertion got weaker; changed fingerprints and tests are listed with the decision that changed them.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/art_entries.py
tools/ci/verify.sh --merge-master
```

## Out of scope

- Roof opacity, lamp light, contact shade, campfire and barrel (278)
- Plants, cactus, palm, boulder, particles, birds (280)
- Shores and seams (263), the prompts over things (277), the HUD (281)
- Village layout, new items, pets and monsters
- Faults you find: list them in the pull request, do not repair them.
