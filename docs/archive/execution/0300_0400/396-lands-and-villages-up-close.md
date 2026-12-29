# 396 — Lands and villages up close

> **Type:** `feat`
> **Scope:** lands and villages up close
> **Depends on:** nothing
> **Declared paths:** `resources/art/`, `desktop/Carbon.Desktop.Rendering/World/`, `tests/desktop/`, `docs/art/`

## Context

The owner asks for a better UI and UX, and for more beautiful and more detailed pictures. What follows was seen at master f1ee48c04 in captures of the running game at 1280x720 (scenario name and pixel box in brackets), enlarged where it was small.

## Decisions

- **D0, the measure.** Every rule of [look.md](../art/look.md) holds: one grid, light from the upper left, at most three values and an outline, calm ground with detail in clusters. The numbers are a start: draw, look at it enlarged beside its neighbours, and change it until it is beautiful.
- Everything is cosmetic: footprints, walking, light and rules do not change. No new draw call a frame, no allocation a frame; the frame budgets hold.

### D1, Market stall seen from the side reads as a striped flag on a fruit shelf, not a stall

- **Seen:** world/village_desert.bmp box (370,228)-(442,394), enlarged x4. The same drawing is in village_snow.bmp (835,228)-(908,394), village_swamp.bmp (370,228)-(442,394) and village_night.bmp. The front view in river_trunk/smithy-side shots (stall at (68,228)-(216,320) of sky_meadow_day.bmp) reads well.
- **Why:** Every village square shows this view. The awning is a flat vertical sheet that stands taller than the merchant and hides half the counter. No counter top, back posts or depth are visible, so the trade place looks broken next to the good front stall.
- **Do:** Redraw eastShapes and westShapes in the 32x64 footprint as a roof seen from above and slightly from the side. Make a canopy about 22 wide x 40 long whose stripes (stripeA #DC2626, stripeB #FEF3C7) run across the roof, lit on the west half and shaded #9F1D3C / #D9BFA8 on the east half. Give it a 4-unit scalloped valance on the open long side, two visible posts at each end, and under it a 10-wide counter top (counterLight #C8871A) with the three crates seen from above. The highest point should be no more than 14 units above the north tile edge. The rules require four hand-drawn facings, so keep them separate.
- **Where:** `market_stall.cvg.json`

### D2, Paving ends as a hard grey rectangle on sand and snow

- **Seen:** world/home_desert.png (0,398)-(755,552) and (140,242)-(832,322); village_desert.bmp (295,93)-(600,478) and (680,0)-(908,720); village_snow.bmp (0,170)-(600,320); home_snow.png (525,398)-(1280,600). Grass villages (village_temperate.bmp) have tufts leaning over the curb; these have none.
- **Why:** In desert and snow villages the roads and squares look like UI panels pasted on the ground. The warm sand and white snow make the cold grey edge very harsh. These two lands look poorer than their green neighbours.
- **Do:** In PavingBaker.BakePavingEdge, add the counterpart of BakeTufts for other grounds, on the same clumped hash with bare stretches between. On sand: tongues 6-14 art px long and 1-3 px deep over the curb, in the land's own two sand tones, with 1 px of #121628 at about 25% under the lower lip. On snow and tundra: drifts 3-4 px deep in #EEF4FC with a #BAC9E0 lower row, heavier on the north and west edges. Keep all of it in the baked mesh so frames cost no draw call.
- **Where:** `PavingBaker.cs`

### D3, The crypt chest, the reward of the dungeon, is a flat blue box

- **Seen:** world/cave_crypt.png (724,310)-(793,362), enlarged x3: a square with two vertical bars and a teal square. The blueprint is 6 shapes, with no lid shape, no ground shadow and openShapes empty.
- **Why:** This is what the player came for, and it reads as a crate or a locker. It is much poorer than old_chest.cvg.json (arched lid, lit wood, gold lock, shadow). An empty openShapes means the blueprint draws nothing different once it is opened.
- **Do:** Redraw on 32x32. Add a contact ellipse in #121628. Make a plinth and a body 26x13 in #1E293B with a #334155 lit left side. Add an arched or coped stone lid as a polygon from y=5 to y=15 with a #475569 lit top. Add two iron straps #64748B with 1-unit #94A3B8 highlights, a soul gem 4x6 #2DD4BF with a #99F6E4 pixel in its upper left, and two small skull or candle details at the foot. Add openShapes with the lid slid back and a teal interior. Use a 1 px #0F172A outline.
- **Where:** `crypt_chest.cvg.json`

### D4, Every dead tree is the same three-stick fork

- **Seen:** crops of world/misty_swamp.bmp at (330,235)-(470,400), (30,420)-(160,580) and (650,475)-(780,610); red_mesa.bmp (915,335)-(1005,468) and (690,500)-(780,605); dune_desert.png (898,480)-(1010,620). All show the same silhouette: a straight trunk and two straight arms ending in blunt sticks.
- **Why:** Swamp, mesa and desert share it, and two or three are often on screen at once. It looks like a signpost or a placeholder next to the rich willows and cacti, and it is the clearest repeated prop in the scenes.
- **Do:** Add groundVariants (as boulder.cvg.json does) with two more bodies: one leaning and broken-topped, with a jagged snapped trunk and one long low limb; one twisted, with a split trunk and four tapering crooked branches. On all three, build branches from 3 segments that thin from 3.4 to 2.0 to 1.2, add 2-3 twigs, a hollow of 4x6 in $barkDark, lit $barkHi on the upper left of each limb, and roots that spread unevenly.
- **Where:** `dead_tree.cvg.json`

### D5, Rain puddles look like pale clouds lying on the paving

- **Seen:** crops of world/spawn_rain.bmp (408,252)-(568,318), enlarged x6, and (728,455)-(865,520). The fill is a light grey-blue, much brighter than the wet slabs. The dark bank is a broken one-cell row, and two long straight white bars lie in the middle.
- **Why:** In the hub in rain these are the brightest ground shapes on screen. They read as holes to the sky or as speech clouds, and they draw the eye away from people and stations.
- **Do:** In PuddlePainter raise Depth from 0.08 to about 0.35 and lower Blue from 0.65 to 0.45, so the water sits one value above the wet ground instead of three. Make the bank 2 cells high along the upper edge (#121628 at alpha 150). Break each glint into 2-3 short runs of 3-5 cells with 2-cell gaps, at alpha about 170 instead of 240. Keep the lit lip on the lower edge only.
- **Where:** `PuddlePainter.cs`

### D6, The same broom and pail stands two or three times along one house front

- **Seen:** world/village_swamp/home_swamp.png: identical broom_pail at (245,190)-(288,240), (690,190)-(732,240) and (928,190)-(968,240). home_snow.png: (670,190)-(714,240) and (957,190)-(1000,240).
- **Why:** Houses look stamped out, and the repeat is the first thing seen at the door. The look rules say who lives there shows on the house.
- **Do:** HouseFrontLayout calls HouseShelf.Pick once per room, so rooms of one building can draw the same kind. Keep a mask of the kinds already placed in this building and skip them until all suited kinds are used; leave the wall bare rather than repeat. Alternatively, add 2 more home wall drawings (bench with a pot, hanging herbs or a lantern hook) so the pool for plaster walls is larger.
- **Where:** `HouseFrontLayout.cs`, `HouseShelf.cs`, `houses`

### D7, Snow meets green forest as a raw cut-out edge

- **Seen:** world/frozen_tundra.png (0,100)-(330,430), enlarged x2: flat dark green against pale blue-white along a stair-stepped line, with no lip, no shade and almost no loose patches. The straight green-to-snow contrast is the strongest edge on screen.
- **Why:** It reads as a tile seam or a lake of green paint, not as snow lying on grass. It pulls the eye off the hero.
- **Do:** In SeamBaker, when the stronger side is FrozenTundra or AlpinePeaks over a green biome, add a snow lip: 1 art px of #E8EEF8 on edges that face up or left, and 1-2 px of #9AA6C8 shade on edges that face down or right. Also lay 3-7 snow patches of 2-5 px within 10 px into the green, plus a half-tone row (snow colour at 50%) along the line. The seam is baked, so there is no frame cost.
- **Where:** `SeamBaker.cs`, `SeamPatches.cs`

### D8, Red mesa ground is banded so strongly that it looks like terraces

- **Seen:** world/red_mesa.bmp (0,0)-(560,720): wide diagonal bands from light orange to deep brown with hard contour steps, filling the whole screen. The surface uses pattern strata with six colours from #8B4130 to #CD875B.
- **Why:** Real ledges in this game are steps that block walking, so the player reads false cliffs on flat ground. The bands are also louder than the props and the hero.
- **Do:** In red_mesa.cvg.json narrow the strata colours to three close values around the ground colour #B05C46 (about #A85642, #B05C46, #BC6A4C). Keep the light sandstone #CD875B only as short broken streaks of 6-14 px in clusters. Lower the pattern scale so a band is about 1 tile wide instead of several.
- **Where:** `red_mesa.cvg.json`, `TerrainSurface.cs`

### D9, Volcanic ground is sprinkled evenly with identical chips and specks

- **Seen:** world/volcanic_ashland.bmp (0,80)-(640,560), enlarged x2: the same grey obsidian chip about ten times at even spacing, the same black squiggle, and single grey and orange pixels all over. Ash decals have chance 0.3 per tile.
- **Why:** This breaks the rule of calm ground with detail in clusters. The chips have a full outline and look like items one could pick up.
- **Do:** Lower the ash decal chance from 0.3 to about 0.1 and give each variant 5-7 specks close together. Draw the obsidian mark as a cluster of 3 shards of different sizes (8x6, 5x4, 3x2) without the full #1C191E outline, with a lit upper-left pixel and a #121628 foot shade. Add a second shard cluster and a cooled lava crust plate variant so the chips do not repeat.
- **Where:** `volcanic_ashland.cvg.json`

## Definition of done

- [ ] Before and after of every picture, enlarged at least six times, in the pull request: each reads in solid black, from every side it can be seen from, and in motion.
- [ ] Nobody can tell from the style which pictures are new: beside their neighbours they are neither poorer nor louder.
- [ ] Tests that hold what could break again (a view that is missing, a shape on the wrong side, something over a face), red without the change.
- [ ] look.md says what is new as a rule, in a sentence each, where there is one.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

The stations, chests, fences, ores and crops of 383; the sky and boats of 384; what the generator places. Faults you find: list them in the pull request, do not repair them.
