# 383 — A field worth tending

> **Type:** `feat`
> **Scope:** a field worth tending
> **Depends on:** nothing
> **Declared paths:** `desktop/Carbon.Desktop.Rendering/World/`, `resources/art/structures/`, `resources/art/props/`, `tests/desktop/`, `docs/art/`

## Context

The owner asks: find what is not drawn beautifully yet and make it more beautiful and more detailed. The pictures below were seen at master f1ee48c04 on the sheets that `tools/screenshots/filmstrip.sh` writes (page and pixel box in brackets) and enlarged four to eight times.

## Decisions

- **D0, the measure.** Every rule of [look.md](../../../art/look.md) holds: one grid, light from the upper left, shade by hue, at most three values and an outline, silhouette first. The numbers below are a start, not a law: draw, look at it enlarged beside its neighbours, and change it until it is beautiful. What is already good stays as it is.
- Hit boxes, sizes in the world, anchors of hands and effects, names and ids do not change. No new draw call a frame, no allocation a frame, and the frame budgets hold.

### D1, Crops are tiny icon blobs: ripe stages do not read as their plant

- **Seen:** crops.png box 18,80,627,690 (crops at 3x in; crops_field.png 32,46,224,240
- **Why:** Farming is watched for a long time. Ripe wheat is a yellow mushroom on a stick. Ripe tomato is three loose red squares with no vine. Ripe potato is two tan bricks under a leaf. Ripe carrot is an orange bar. Seed mounds are a flat brown brick, the same for all six. Young and taller stages differ by one cell. The outline is often more area than the colour, so the field looks like UI icons.
- **Do:** Redraw the CropPicture tables; about 11x11 cells for grown and ripe, young 7x8, outline only on the outer contour. Wheat ripe: 3 separate stalks leaning right, each with a 2x4 ear of alternating Straw and StrawLight cells and one awn cell above, StrawShade at the base. Tomato ripe: stake to row -10, a leaf mass 9x7 (Leaf with LeafLight upper left, LeafShade lower right), three 2x2 round fruits set inside the leaves with 1 TomatoLight cell upper left. Potato ripe: low bush 9x5 over a soil hump with three rounded tubers (3x2 with corners cut), staggered. Carrot ripe: feathery 3-frond top and a 3-wide orange shoulder tapering to 1 above the soil. Mounds: rounded 5x2 heap with one darker furrow cell and one seed cell tinted per crop.

### D2, Status glyphs cover the face and read as holes, candy blocks and an exclamation mark

- **Seen:** actors_loot.png box 115,475,1225,710
- **Why:** Poison bubbles are big dark squares that land on the eyes and look like a hole in the head. Burning flames are striped red, orange and cream blocks over the eyes. Weakness is a white bar with a violet underline that reads as '!' rather than a broken blade. These show on every fight.
- **Do:** ActorStatusPainter: keep the face clear. Poison bubbles: put the third bubble outside the head (x = +-1.25 radius), no centre lane; bubble 3x3 green ring with a lit cell upper left, no filled dark square. Flames: move FlameY 0.82 to the top of the head (>=1.0) and x .45/-.35 to the shoulders; flame as a teardrop 3x5 (red base 3 wide, orange, 1 yellow tip), outline #141824 only below and sides. BrokenBlade: draw it at 45 degrees: grip 2 cells, gold crossguard 5 wide, blade 2x4 ending in a jagged step, detached tip 2x2 offset one cell down-right.

### D3, Seven ore nodes are the same hexagon with four dots

- **Seen:** places.png box 368,200,1072,255 and 528,472,752,525
- **Why:** Copper and iron are nearly indistinguishable (orange against tan dots on the same grey). Coal looks like a bowling ball with finger holes. All share one silhouette with a symmetric dot layout, far poorer than the boulders and crystals beside them. Players hunt these by sight.
- **Do:** Give each its own outline and ore shape within the same 30x24 box. Copper: two stacked rocks with a diagonal 3-wide orange band and 2 green patina cells. Iron: square-shouldered blocky rock with 3 rust-red horizontal strata, steel highlight. Coal: a cluster of 3 angular black chunks with blue-violet top facets and one white glint each. Silver: tall split rock with 3 thin zigzag white veins. Gold: rounded rock with irregular nuggets of 3 sizes bulging past the outline. Emberite: cracked dome with glowing orange fissures. Starfall: small crater rim with a violet shard at 30 degrees.

### D4, A sprinkler leaves a bright square of grass in the middle of the tilled field

- **Seen:** crops_field.png box 1088,112,1152,176 and 128,560,192,624
- **Why:** A hard green rectangle cut out of the soil, with furrows and rim stopping dead at it, reads as a missing tile. FarmPlotRenderer draws soil only for StructureKind.FarmPlot tiles.
- **Do:** For a sprinkler tile with plot neighbours, draw the same furrows and clods under it (treat it as a plot in NeighboursOf so no rim forms) and add a 14x6 art-pixel damp dark ellipse with a hard edge under the post.

### D5, Core buildables are 3-5 flat rectangles beside far richer neighbours (judged from JSON, not rendered)

- **Seen:** resources/art/structures/spike_trap.cvg.json (3 shapes), wood_chest (4), wood_fence (4), barricade (4), wood_bridge (5); compare furnace 58, market_stall 359. None of my sheets shows them.
- **Why:** These are what a player builds first and most. A chest is two boxes, a line and a lock. A spike trap is a plank and two triangles. A barricade is two grey slabs with two posts. None has a lit edge, shade side, grain or fittings.
- **Do:** Each to about 14-20 shapes with 3 values from the upper left. Chest: arched lid in 3 steps, two iron straps over lid and body with 2 rivets each, lit top and left edge, shaded right 4px, plank seam, feet. Fence: pointed post caps, grain nicks, nail cells at rail joints. Barricade: crossed sharpened logs with end-grain rounds and a rope lashing. Spike trap: 5 stakes in two depth rows with shade faces, on a framed base. Bridge: nail heads, uneven plank ends, one crack, rope rails at the sides. Render them before and after.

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

How crops grow, what a node yields, prices, footprints; the sky and boats of 384. Faults you find: list them in the pull request, do not repair them.
