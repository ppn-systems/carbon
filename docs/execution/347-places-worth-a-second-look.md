# 347 — Places worth a second look

> **Type:** feat
> **Scope:** desktop, resources (art)
> **Depends on:** 285, 304, 322, 333, 338. 340 edits some of the same art files: whoever comes second merges
> **ADR:** none (ADR-027, ADR-051, ADR-111 and docs/art/look.md keep their rules)
> **Declared paths, part 1 (feet and shrines):**
> - `desktop/Carbon.Desktop.VectorArt/Rendering/{PropBody,VectorPropRenderer}.cs`, `desktop/Carbon.Desktop.Rendering/World/Props/{PropsPainter,PropsInView}.cs`
> - `resources/art/props/ancient_shrine.cvg.json`
>
> **Declared paths, part 2 (houses and the ground before them):**
> - `resources/art/houses/**` (new), `resources/art/catalog.cvg.json`
> - `resources/art/structures/{forge_anvil,workbench,campfire,market_stall,stove,furnace,bounty_board}.cvg.json` (their traces only, D7)
> - `desktop/Carbon.Desktop.VectorArt/Dtos/{CvgStructureBlueprintDto,CvgJsonContext}.cs`, `desktop/Carbon.Desktop.VectorArt/Dtos/Catalogs/**`, `desktop/Carbon.Desktop.VectorArt/{CompiledStructureArt,IVectorArtLibrary,VectorArtLibrary}.cs`, `desktop/Carbon.Desktop.VectorArt/Compilation/{ArtKind,StructureArtCompiler,VectorArtCatalogLoader,VectorArtValidator}.cs`, new files beside them
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/{HouseFrontLayout,FacadeRenderer,ChunkGeometryBaker}.cs`, `desktop/Carbon.Desktop.Rendering/World/Terrain/Roofs/**`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StructureTileBaker.cs` and new files beside it
> - `tools/audit/art_entries.py`, `resources/art/README.md`, `docs/world/villages-and-traders.md`
>
> **Both:** `tests/desktop/Carbon.Desktop.Tests/**`, `tools/screenshots/scenarios.txt`, `tools/screenshots/Carbon.ScreenshotTool/Sheets/**` (one new sheet), `docs/art/look.md` (one section), `docs/screenshots/347-places-worth-a-second-look/**`
> **Caller edits only:** whoever builds `Houses`, `HouseFrontLayout` or `FacadeRenderer`

## Context

An earlier study listed faults of places. Read on master 90913d12d and seen in `docs/screenshots/285-props-and-roofs/`, these are **repaired: leave them alone**: snow on sloped roofs, the stall in four facings, the peach and the kumquat, ledges, the wolf that hid its rider, the shadow of the stag. The world holds no ruin and no well: `PointOfInterestKind` has four villages and a mountain shrine, and a building broken in a battle leaves nothing the client is told of. What is left:

1. **Eight props have a wrong foot.** `PropBody.Measure` adds half the height of a rectangle, which hangs from its upper left corner, and half the end of a line. It also takes the first ellipse for the contact shadow only below alpha 64; five props draw theirs with 69 to 80, so the shadow counts as their body. Computed from the art, in design units, foot today and true:

   | shrine | basalt | bone pile | stalagmite | brazier | spike trap | mushrooms | palm |
   | --- | --- | --- | --- | --- | --- | --- | --- |
   | 21.5 / 15 | 16.5 / 10 | 10 / 6.7 | 13.5 / 6 | 17 / 12 | 5 / 9 | 3.1 / 7 | 25 / 19.4 |

   A prop leans, is pressed and falls about this foot: the palm turns about a point under the ground, and where the shadow is not known as one it falls over with the prop. `CompiledVectorShape.Grow` already knows the extent of every kind of shape.
2. **The old shrine is a plain sign.** `ancient_shrine` is one grey obelisk of eight shapes with a smooth thin ring round its top, the same in every grove. Once prayed at, `PropsPainter.DimSpentShrine` lays a smooth dark disc over it and the grass beside it, and its blue light burns on. No scenario shows a shrine.
3. **Nobody lives in the houses.** Look at `village_temperate`, `village_desert`, `sign_desert` and `docs/screenshots/village-and-ledges/house_front.jpg`: a front is plaster, posts and up to six equal windows, whoever lives behind it. The four `village_*` scenarios all show the market stall; none shows a front whole.
4. **A smithy hangs out no sign.** `RoomFinder` gives the anvil sign when the anvil stands *in* the room. `VillageBuildingFurnisher` puts it in the yard, and indoors only if the yard has no place. So a village smithy has neither the sign nor the orange light of a forge (`HouseLights` asks the same emblem). The ore exchange and the food market sell at a stall before their door, have one shelf inside and get no sign either.
5. **The clay roofs are still a brown field** (`village_dsrt_macro`, `sign_desert`): one cluster of 14 x 10 px lies on a deck of up to ten tiles, and a room that is not a rectangle is two flat halves with a ridge line, which a flat roof cannot have (`RunsRoofPainter`; `look.md` admits it).
6. **Work leaves no trace.** Anvil, bench, fire and stall stand on spotless slabs (`village_meeting`).
7. **Every post stands in a dark square** (`village_temperate`, `village_swamp`, `wet_village`): `StructureTileBaker` lays a roof's shade on the tile of a post that holds no roof, and leaves it out only in snow. Below it the grass shows, a hole in each corner of the paving.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

`docs/art/look.md` holds the ten rules of every look prompt; read it. The ones that decide here:

1. TWO LAYERS, NEVER MIXED. All of this is square art pixels on the world's grid. No smooth ring, disc or thin line.
2. LIGHT COMES FROM THE UPPER LEFT, at most three values per material and the outline `#0F172A`.
3. SILHOUETTE FIRST. A string of maize, a pair of tongs and a flower box are told apart in black at game size.
4. EMPTY SPACE IS CALM, DETAIL COMES IN CLUSTERS. One telling thing between two windows, a bare wall beside it. A village where every wall is full is as dead as an empty one.

And one of this prompt: **the picture promises nothing false.** Nothing that looks solid lies on a tile one can walk on, and nothing looks like a station or loot that is none. Things hang on or lean against a wall inside the strip of the front (30 units, a wall tile), lie on a roof, or are flat marks on the ground.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so. "px" is an art pixel.

- **D1, one measure of a shape.** The foot of a body is the lowest point `Grow` gives for its solid shapes; the arithmetic in `PropBody` goes. A first shape that is an ellipse one can see through is the contact shadow, whatever its alpha. The cactus keeps its foot at 0, and no other prop moves by more than half a unit.
- **D2, a shrine somebody left.** Three bodies through `groundVariants`: whole, leaning on its step, and broken with ivy over the stump. All have the same worn step, moss in the lower right, and before it what people brought: a bowl, two candle stubs, a few flowers, no two bodies with the same. The rune stays the one bright thing and lies in all three at the same height, so that the light fits. About 30 shapes a body, no ring.
- **D3, a spent shrine sleeps.** Its own shapes are drawn at 0.6 of their brightness, the rune with them, and it gives no light until the next day. The disc goes.
- **D4, the things of a house are art.** A new section `houses` in the art catalogue lists small drawings in `resources/art/houses/`. Each says where it belongs (wall or clay deck), to whom (home, smithy, shop) and on which walls (plaster, stone, clay). Only flat rectangles with shade 0, at most 14 a drawing, so one shape is one quad; the compiler refuses others by name. The four clusters of `RoofThingsPainter` move there and their code goes. To start with, on walls: flower box under a sill, maize and garlic on a string, a line with two cloths, split wood stacked against the wall, a fishing net, a broom and pail; at a smithy tongs, horseshoes, a rack of bars; at a shop a rolled awning and sacks. Choose the ten best in the picture; fewer good ones beat all.
- **D5, who lives there decides.** A pure function gives each house its things from its place, trade and style. A building with a trade (D6) shows the things of that trade; one with a bed or a stove and no trade is a home; any other gets nothing. A house has two kinds of wall thing and repeats them, one for every four free wall tiles, three a room at most, and never over door, window or sign. `HouseFrontLayout` says where, `FacadeRenderer` draws, the quads count in `CountFront`. The rule asks what stands in the world, not who owns it, so a player's home has them too.
- **D6, a trade is read before the door.** The emblem of a house comes from what stands in its rooms, as now, and else from the open floor before its outer door: an anvil says smithy, a stall says goods. At most three rows out, on whichever side the door is, in one rule that sign, light and D5 all ask. A smithy whose front does not face south still has its forge light and hangs its sign on the south wall, if it has one.
- **D7, traces.** The art of a structure may carry `traces`: flat marks on the ground around it, up to one tile out, at most 12 rectangles in two tones of the floor and one of the work: scale and soot at the anvil, shavings at the bench, an ash ring at the fire, leaves and straw at the stall, splinters at the stove, coal dust at the furnace, a torn sheet under the board. A tile draws, cut to its own square, what the things within one tile of it left there; so chunk borders and the order of baking do not show. None on water. A ghost and a building site have none. A changed tile already bakes the chunks one tile around it anew (`TileDrawing.ReachTo`).
- **D8, a post stands on its paving.** A post without a floor of its own stands on the floor that lies beside it on at least two sides, else on the ground. The shade of a roof is left out under a post that holds none, in every land.
- **D9, a clay roof is a deck.** A clay room of any shape has the parapet, lit crest and inner shade of the rectangular one, along every edge where no roof lies beyond (`RoofSpans` knows them), and no ridge. A deck carries one cluster for every 20 tiles, three at most, each of another kind, in different quarters, with bare clay between.
- **D10, settings and budget.** Everything here stands still, so Reduce Motion and Reduce Flashes change nothing; Low draws no traces (by `ChunkGeometryBaker.DrawsSeamDetail`, which Low already turns off) and one deck cluster. A house keeps its 500 quads (`QuadBudget.PerHouse`), its things at most 60 of them. A chunk has at most 1.05 times the vertices and bake time of the base; no new draw call, 10 bytes a frame, `frame-budgets.json` not raised.

## Tasks

1. Captures and tests on the base. New scenarios, not at the end of the file; choose offsets so that the subject is in the middle and no window covers it:
   - `home_river`, `home_night`, `home_desert`, `home_snow`, `home_swamp` (a front with its door; `RiverVillage:House` and its kin), `smithy_yard`, `square_ash` (the fire of the square), `clay_corner` (a desert house that is no rectangle), `grove_shrine`, `sanctuary` (`MountainShrine`)
   - a sheet `places`: all props with their foot line, the three shrines awake and spent, every thing of a house in colour and in black

   Then read the scenarios that name a place (`village_*`, `roof_*`, `sign_*`, `hub_people`, `stall_night`). One whose picture does not show what its name and comment say gets a better place. Tests, red first where they name a fault:
   - `The_foot_of_every_prop_is_its_lowest_solid_point` (every body and palette of the shipped catalogue)
   - `A_contact_shadow_stays_flat_when_its_prop_falls` (every prop that has one)
   - `A_spent_shrine_gives_no_light`
   - `A_smithy_with_its_anvil_in_the_yard_hangs_out_the_anvil` (all four turns; a south front where the sign needs one)
   - `A_post_that_holds_no_roof_throws_no_square`
   - `A_clay_roof_of_any_shape_has_no_ridge`
   - `An_empty_house_shows_nobodys_things`, `No_thing_of_a_house_covers_a_door_window_or_sign`
   - `Traces_are_the_same_whichever_chunk_is_baked_first`
2. Part 1: D1, D2, D3, one commit each. Its own pull request.
3. Part 2: D8, D6, D9, D4 with D5, D7, one commit each, the old code deleted in it. Take captures often, look at them at full size, and go on until a stranger could say who lives in which house.
4. Captures for the pull requests, before and after side by side, Vietnamese client, 1280x720, `GRAPHICS_QUALITY=high`: the scenarios of task 1, `village_temperate`, `village_dsrt_macro`, `village_snow_macro`, `village_meeting`, `roof_stone`, `wet_village`; `home_river` also on Low.
5. Documents: a section "Houses, traces and shrines" in `look.md`, and its sentence on clay rooms of another shape; the catalogue section and `traces` in `resources/art/README.md`. `villages-and-traders.md` speaks of a well three times: it is the square with its fire.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, finished prompts lie in `docs/archive/execution/`, and `docs/screenshots/` holds only a small set of pictures the documents show. Older pictures named here are read with `git show 90913d12d:<path>`. The pictures of this work are for the review: commit them under `docs/screenshots/<this prompt>/`, link them in the pull request by commit, and delete them again in the last commit, so that none stays on `master`. A picture that a document shows is replaced under its own name.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): which thing hangs where, which trade a house has and what a tile shows of a trace are pure functions, apart from the classes that draw; a rule stands once; at most seven constructor parameters; more partial files are not a split.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation, no word in the art format that no shipped file uses.
- Nothing under `engine/`, `server/` or `contracts/` changes: no layout, furniture, collision, wire or stored form.
- `RoofFingerprintTests` and `StructureQuadRecordTests` change on purpose: record them anew in the commit that changes the picture, and only the cases that decision draws. `VillageLookTests`, `RoofSnowTests`, `TerrainBakeTests`, `VectorArtCatalogTests` and `ArtKeyTests` hold as they are, but `ArtKeyTests` learns that `houses/` is a kind of its own (an unknown folder counts as a rig there).
- What waits: caves, brazier art and prop lights by variant are 333's; the wind in cloth, smoke and wet stone are 338's, so cloth of D4 hangs still unless 338's word for hanging cloth fits without new code. 340 also edits `Dtos/` and `Compilation/`: whoever comes second merges.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] The eight props of the table have their true foot; the pull request lists the foot of all props before and after.
- [ ] `git grep -n "DimSpentShrine\|RoofThingsPainter"` finds nothing under `desktop/`.
- [ ] In the captures a home, a smithy and a shop are told apart without their signs, and no post stands in a dark square.
- [ ] The pull requests show every picture of task 4, and quads per house, vertices and bake time per chunk and frame figures (`CARBON_FRAME_STATS=360`, `village_temperate` and `village_dsrt_macro`) of base and branch.
- [ ] No existing assertion got weaker. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/art_entries.py
tools/ci/verify.sh --merge-master
```

## Out of scope

- A well, ruins in the wild, furniture for the smithy's hall or stools at the square: they are things of the world and need the generator, not a picture.
- Sloped roofs, stalls, ledges, mounts, trees (285), lamps and roof opacity (278), villagers (293), names and signs of villages (312)
- Windows and the HUD
- Faults you find: list them in the pull request, do not repair them.
