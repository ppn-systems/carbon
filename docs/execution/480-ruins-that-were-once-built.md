# Prompt 480: ruins that were once built

Depends on prompt 462 (`feat/462-ruins`, pull request #1041), on which this branch begins. Prompt 481 (`feat/481-pieces-of-the-vanished`) runs beside it and draws the tall pieces. This one owns the generator, the kinds, the walls and the floors.

## Goal

The owner looked at the ruins of the underworld and found them ugly. They become buildings that a vanished people made and that fell: joined walls, a laid floor, plans that are not boxes. Where they stand, what their chests hold and what their stones say stays as 462 made it.

## What is wrong now

- `ruined_wall` is category Furniture: one fixed picture with a broken tooth, moss and a fallen stone, stamped on every tile. A wall reads as a saw; a wall that runs north to south is the front stacked on itself. No corner, no end.
- There is no floor. Cracks and tufts of the wild run through the rooms.
- Shelves, chairs, red rugs, a vase and wooden roof pillars are those of a player's home, and look new.
- Every plan is a symmetric box; the great temple is a thin outline round nothing.
- Torches (`StationLights`: radius 176, strength 0.88) wash the stone in yellow.

## Findings

- Structures are baked into the chunk mesh under every actor (`TerrainMeshPass` before `StandingPass`). `StructureTileBaker` picks by kind; `RubbleBaker`, `PavingBaker` and `WallBaker` draw by code and by tile hash.
- Do not make the ruin's wall category Wall: it would close rooms, carry roofs, take wood colours and block the keeper's sight.
- `OutpostGroundBaker` paints ground by place, but with 8 by 8 cells a tile. Over the yard of a great temple (31 by 31) that is about 246,000 vertices. Merge cells into rectangles.
- The client reads `IPlaceWorld.Places`; `RuinLayouts`, `RuinPiece` and the extent of `UnderworldYardSites` are internal to `Carbon.Maps`.
- `DeepLooks` has the stone colours of the four regions.
- `LighthousePlan` places a piece several tiles wide with one shared anchor. A piece cut by a way must be left out whole.
- The broken watchtower of the surface uses `RuinedWall` too, and the codex stamps its art file, not the baker.
- The keeper of 473 (`feat/473-the-keeper-of-the-root-fire`) fights in the great temple. It cannot rise when any structure, even a floor, stands on the middle tile.

## Decisions already made

- **One idea.** They built every house as a hearth: walls bend round a fire and the slabs run towards it. The fire has gone out. At home it is cold, in a miners' camp living people lit one, in a small temple a faint glow lies under ash, in the great temple embers sit in the gates and the keeper stands where the bowl should be. Nothing shows or hints that the fire was taken.
- **Stone.** Large blocks, two or three to a tile, in uneven courses, one dark band at the same height through every wall. About two thirds the colour of the region and one third ash grey, so that a ruin stands out from raw rock. One growth for each region: moss only in the Glowcap Forest, silt on the Sunless Shore, small crystals in the Crystal Forest, soot and a few ember cracks at the Sea of Fire.
- **Walls** join their four neighbours: run, side run, corner, end. The crest falls and rises slowly along the wall and steps down at a free end. Each building fell once, to one side; its blocks lie there. Calm between the clusters: a fixed, small number of details a tile.
- **Floor.** Painted by the client, no structure: worn slabs, a border, missing ones, a path from the opening to the hearth; rings round the bowl of a temple; a round court with two cut rings and the Root Flame in the great temple. Its edge breaks up outside the walls. The camp has trodden earth and a ring of ash.
- **The Root Flame**: a drop-shaped flame over three crossing roots, a dark groove. Never the violet rune.
- **Dark.** No torch in any ruin. If walls are hard to read, raise the tone of the lit crest, not the light.
- **New kinds**, numbers fixed here, each with a row in `structures.json`, its line in the wire manifest and a plain footing as art file (481 draws them):

| Kind | Number | Tiles | Solid | What |
| :--- | :--- | :--- | :--- | :--- |
| `HomeHearth` | 90 | 3 by 1 | yes | a broken gable with a cold hearth, stands in the back wall |
| `RootColumn` | 91 | 1 by 1 | yes | a thick column, tall, snapped or a stump |
| `EmberBowl` | 92 | 3 by 1 | yes | the great bowl of a temple |
| `GatePillar` | 93 | 1 by 1 | yes | stands on each side of a gate of a great temple |
| `MinersShelter` | 94 | 3 by 1 | yes | canvas or hide over poles |
| `LeftThing` | 95 | 1 by 1 | yes | table with bowls, cot, shelf with one jar |
| `KneelingFigure` | 96 | 1 by 1 | yes | a stone figure that kneels towards the fire |

- None has a `lightRadius` in `structures.json`: that keeps monsters away. Client lights are 481's work.
- **Plans**: three homes, three camps, three small temples, two great temples (a square with a colonnade and an octagon), each also mirrored by one bit of the seed. Positions are mirrored, pictures never; the anchor of a wide piece becomes its other end. Sides open, no two alike in outline. The first sketches are below; change them where they read badly.
- Draw four chests and four stones in a great temple and keep the cap of two each.
- **Gates**: where a way cuts the ring of a great temple, the last wall tile on each side becomes a gate pillar.
- The chest, the miner's cache, the campfire and the carved stone stay the kinds they are. The stone gets new looks underground: whole, leaning, split.

## Sketches

`W` wall, `G` hearth, `B` bowl, `S` column, `K` figure, `L` shelter, `x` thing left, `H` chest, `M` cache, `R` carved stone, `C` crates, `c` campfire, `u` rubble.

```
Long room 11x7    Round house 9x9   Two wings 11x9
WWGggWWu...       .WWGggWW.         WWWW.......
W......u...       WW.....WW         W..W.......
W.x.....u..       W.......W         W..WWWGggWW
W.........W       W..x....W         W.x.......W
..........W       ........W         W.........W
W..H...x.RW       u......x.         ...H......u
WW..WWWWWWW       uu..H..R.         W......x.uu
                  .u.....WW         WR....uu..u
                  ..WW.WWW.         WWWW.uu....

Camps
...Lll...         WWW......         ..Lll....
.........         W..Lll...         .......C.
.C..c..M.         W........         .........
C......R.         .....c.C.         M...c....
.........         .x.....CM         .........
                  ..R......         .....x.R.
                  ..u......         .CC......

Small temples
WWWWWWWWW         ...WWWWW...        WWWWWWWWWWW
W.......W         .WWW...WWW.        W.........W
W..Bbb..W         .W.......W.        W.Bbb...H.W
W.......W         WW..Bbb..WW        W.........W
WS.....Su         W.........W        WW.......uu
...H....u         S.........S        .........uu
WS.....uu         ...........        .S..S..S.u.
W......uu         S....H.....        ...........
WS....RSW         ..........u        .S..S..uu..
.........         ..S...R.Suu        .........R.
                  .....uu.u..        ...........
```

Great temples: 23 by 23. Columns near the walls, at each corner of the court (outside 6 tiles of the middle) a kneeling figure that faces it, the court left bare.

## Order of work

1. **First push, at once, within your first hour:** the seven kinds with their data, footings and manifest; a rule `joins a ruin wall` that covers walls, hearth, gate pillars and columns; a small public read of a ruin's plan (footprint, focus tile, opening, fallen side, mirror bit); the stone palette of the four regions in one type. Push with `[skip ci]` and tell the coordinator: 481 merges this commit.
2. Walls and floor on today's first home, in true darkness, in the Glowcap Forest and at the Sea of Fire, each beside the picture of today. Improve twice, push with `[skip ci]`, send the coordinator the head and the names of the pictures, and go on without waiting.
3. The plans, the mirror, the gates.
4. Merge 481 once the coordinator says so; all plans together, spread over the regions.

## Tests

- The tests of 462 keep holding: reached on foot, strength, refilling, no ruin on a way, lake, lava or landing, every layout occurs. Add the new solid kinds to the lists of the reach test.
- Same seed, same plan, also mirrored, on client and server and in any order of chunks. Every wide piece is whole or absent.
- No chest, stone, cache or fire stands in the two tiles north of a tall piece (hearth, column, bowl, gate pillar, figure, shelter). No gap of one tile between solids on the level floor of a great temple.
- Nothing stands within 6 tiles of the middle of a great temple, no campfire in it, and its level walk outside stays 4 tiles wide.
- The mask of a wall tile for each neighbourhood; a wall does not break beside a hearth, pillar or column.
- The floor paints within a stated number of vertices for a great temple, and baking allocates as its neighbours do.

## Declared paths

`contracts/Carbon.Contracts.Maps/Building/StructureKind.cs`, `engine/Carbon.Maps/Underworld/**`, `engine/Carbon.Maps/Landmarks/Places/**`, `engine/Carbon.Maps/Building/**`, `engine/Carbon.Maps/Generators/UnderworldWorldGenerator.cs`, `app/Carbon.App.Rendering/World/Structures/Bakers/**`, `app/Carbon.App.Rendering/Common/Mines/**`, `resources/config/structures.json`, `resources/art/structures/**`, `resources/localization/**`, `docs/world/underworld-ruins.md`, `docs/art/look.md`, `docs/screenshots/480-ruins-that-were-once-built/**`, `docs/execution/480-ruins-that-were-once-built.md`, `tools/screenshots/**`, `tests/**`.

Files of 481, not to be touched: `app/Carbon.App.Rendering/World/Ruins/**`, `SeaPlaces`, `StandingPass`, `WorldSceneRenderer`, `StationLights`, `StationFires`, the codex.

## Out of scope

The tall pieces' pictures, lights and the codex (481). The mines' hidden chambers and crypts. New texts.

## Definition of done

- [ ] The tests above pass, and fail with their change taken out.
- [ ] Pictures of every plan in true darkness, looked at twice, each home, camp and temple also in solid black: they can be told apart by outline.
- [ ] No torch, rug, chair or roof pillar stands in a ruin.
- [ ] The time to fill and to bake a chunk with a ruin is stated, before and after.
- [ ] The broken watchtower of the surface is shown before and after and looks no worse.
- [ ] `CI OK` is green.
