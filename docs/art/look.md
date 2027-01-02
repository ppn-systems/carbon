# The look: warm lantern, night glass

A crisp pixel world under one upper-left light; calm dark glass with one ember accent over it. These rules hold for every screen. The window and menu details are in [hud-ui.md](hud-ui.md) and [menu-ui.md](menu-ui.md); the pixel grid is [ADR-051](../adr/ADR-051-pixel-art-render-mode.md) and night darkness [ADR-068](../adr/ADR-068-lunar-cycle-night-darkness-and-blood-moon.md).

## Rules

1. **Two layers, never mixed.** The world is square art pixels on one grid (one art pixel is `GeometryBatch.MinLineThickness`, about 1.5 world units at 900p): figures, items, plants, tiles, shadows on the ground, hit effects. The smooth layer is panels, text, light map, fog and vignette. No smooth circle or thin vector line on a figure or on the ground; build it from cells, or from an ellipse with a hard edge. The same holds in the interface: every figure and item icon is drawn through `InterfaceArt` on an art pixel of its own, of a size that follows the window and the UI scale ([ADR-188](../adr/ADR-188-figures-on-the-art-pixel-grid.md)); panels, frames, gauges and text stay sharp.
2. **Light comes from the upper left.** Highlight on top and left, shade on bottom and right, also when a figure is mirrored. The ground shadow is blue-violet `#121628`, never pure black.
3. **Shade by hue.** Light bands turn to warm yellow, dark bands to blue-violet. A material has at most 3 values plus outline.
4. **Outline.** Figures, items and props have a one-pixel near-black outline (`#0F172A` or `#141824`). Rarity, forge and element colour never replace it; they sit outside it or in the highlights.
5. **Palette.** UI: glass `UiPalette.GlassWindow`, hairline `UiPalette.Hairline`, ember `UiPalette.Ember` (the action or the active thing), text `UiPalette.TextPrimary`, muted `UiPalette.TextMuted`, brass `UiPalette.TextWarm`, good `UiPalette.ConfirmBorder`, warning `UiPalette.BorderActive`, bad `UiPalette.DangerBorder`. World: saturated focus (fire `#FF9A3C`, waystone `#6FC8FF`) on calm ground. Rarity colours are in `RarityPalette`.
6. **Silhouette first.** Species, armour piece, icon and skill are told apart in solid black at game size. Colour alone never carries meaning.
7. **Empty space is calm, detail comes in clusters.** No evenly scattered marks: groups with bare ground between them. One focal point per screen; the HUD never outshines it.
8. **Motion has weight.** Anticipate, strike, settle. UI enters in 160 to 220 ms (ease-out-back, `UiMotion.BackOvershoot`) and leaves in 110 to 150 ms (ease-in). Positions snap to whole pixels. `ReduceMotion` stops slides, scaling, bounce and kicks and leaves fades; nature's sway of up to 2 art pixels stays. `ReduceFlashes` weakens white flashes (`ImpactFeelOptions.ReducedFlashScale`) and turns pulses into a steady state.
9. **Shape of the UI.** One plate (`HudPlate`), one set of text scales (`UiMetrics`), an 8 px grid, right edges `RightColumnLayout.EdgeMargin` from the edge of the screen. Meaning is a 3 px bar on the left or under a cell, never a coloured full outline; the one coloured ring is the ember one around what is chosen. No ornament.
10. **Budget.** Zero allocations per frame, no new full-screen pass, no new draw call per frame. A frame is budgeted in draw calls, vertices and bytes, which [`frame-budgets.json`](../../tools/screenshots/frame-budgets.json) holds for the scenes CI measures ([how to read them](../technical/performance.md#client-frame-budgets)). Milliseconds only compare two builds on one machine, each run three times. The Low preset draws static shapes only, the air of a land aside: a third of it, without lights.

## Moments

What happens at a figure is shown around it, never on its body, in cells of the world grid. Each moment is a function of its age and the player's settings (`Effects/Moments`, `FireworkShape`, `CastFlash`); a painter only draws it.

1. **A realm breakthrough** plays at the hero and at every player in sight whose realm rises: cells are drawn to the feet (`BreakthroughMoment.GatherSeconds`), a ring of cells opens (`BreakthroughMoment.RingTiles`) and is gone (`BreakthroughMoment.RingGoneAt`), motes rise beside the figure (`BreakthroughMoment.Seconds`), and a light of the realm's colour dies away (`BreakthroughMoment.LightGoneAt`). `BreakthroughWatch.Capacity` of them can play at once. `ReduceMotion` leaves out the draw-in and the ring; `ReduceFlashes` drops the light and halves the cells; Low draws no motes and no light.
2. **A skill cast** flashes at the hand: a small star of cells (`CastFlash.Seconds`) with a small light of the skill's colour. A sprite sheet that would land on the caster is heard and not drawn.
3. **A firework** rises as a short trail of cells and bursts into sparks (`FireworkShape.Sparks`) with tails that fall and go out in clusters; the burst lights the ground for a moment (`FireworkShape.LightSeconds`). `ReduceFlashes` halves the sparks and drops the light; Low has no light.

## Words

One thing has one name on every screen: the catalogue's, in both languages ([quests.md](../gameplay/quests.md#words)).

## Shared parts

The curves are in `UiMotion` and the spring in `UiSpring` (`app/Carbon.App.Ui/Skin`); use them instead of a curve of your own. Items, rows, cards, tabs, scroll bars, fields, dialogs and money have shared parts, listed in [hud-ui.md](hud-ui.md) with the windows that still draw their own; a new window draws none of its own.

## Roofs

A roof carries snow only when the ground in the middle of the house is frozen tundra or alpine peaks, whatever it is built of (a flat clay roof then shows a thin white rim). Elsewhere a stone house has a dark slate roof. Every room has a roof, up to the largest the engine calls a room; a large roof keeps its house's quad budget and gets wider rows and shingles.

A house keeps its roof on (`RoofOpacity`): whole from the street, part way over a hero who stands behind it (`RoofOpacity.OverHero`), gone for the building he stands in, over `RoofFade.Seconds` (at once with reduced motion). The roof and front are sorted with whoever stands there by their foot lines, so a figure before a house is drawn over it. Light of a room and its stove reaches the night only as far as the roof is open; light from a door or window stays. A figure, a construction marker or an act's chips on the floor of a house whose roof shows lie under it (`RoofCover`). From inside, the yard is dimmed with `#0F172A` (`YardShade.Alpha`) from the walls on (one tone on Low), never black; only the half tile next to the walls is a touch lighter (`YardShade.NearAlpha`), so no bright frame stands round the house.

A sloped roof under snow carries it over three quarters of both slopes, lit `#E8EEF8` on the slope to the light and `#C4CEE4` on the other, `#9AA6C8` in its hollows, with a crest along the ridge. The cover ends in broken steps of 2 to 5 art pixels, a tongue here and there hangs over the eave with its shade under it, and the roof material shows at eaves and gables; never a straight lower edge. A flat roof keeps a drift along its rim, thicker in the upper left corner.

A clay roof is flat: on a rectangular house a parapet 4 art pixels wide with its lit crest, 3 art pixels of shade inside it on the top and left, a deck one value darker, beam ends every 8 art pixels under the south edge, and on a house somebody lives in, one cluster of roof things (awning, drying mat, jars or stair hatch) for every 20 tiles, three at most, each of another kind, in different quarters, with bare clay between. A clay room of another shape is the same deck: its parapet runs along every edge no roof lies beyond, and it has no ridge.

## Houses, traces and shrines

- **Who lives there shows on the house.** A smithy, a shop and a home are told apart with the signs covered. The trade is what stands in the rooms, else the anvil or stall on the open floor up to three tiles before the outer door; with neither, a bed or a stove makes a home, and an empty house shows nothing. A house keeps things against its front, one for every four free wall tiles, three a room at most, never over a door, window or sign, and never the same kind twice on one house, though the wall stays bare for it: a home its flower box, maize and garlic, washing, split wood, broom and pail; a smithy tongs, horseshoes and bar iron; a shop its rolled awning and sacks. The drawings are art (`resources/art/houses`), flat rectangles only, and hang still.
- **Work leaves traces** on the ground round it, at most one tile out, in two quiet tones and one of the work: soot and bright scale at the anvil, shavings at the bench, a round ash ring at the fire, straw at the stall, splinters at the stove, coal dust at the furnace, a torn sheet under the board. They are small and irregular, never a dark square. None lies on water, none passes a wall from under a roof into the open, a wreck or a building site has none, and Low draws none.
- **A post stands on its paving:** without a floor of its own it takes the floor that lies beside it on two sides, and a post that holds no roof wears no roof shade.
- **A shrine** is something somebody left and others still come to. It has three bodies (whole, leaning on its step, broken with ivy over the stump), all on the same worn step with moss in the lower right and what people brought before it: a bowl, candle stubs, a few flowers, no two the same. The rune is the one bright thing and lies at the same height in all three, so that the light fits.
- **A spent shrine sleeps** until the next day: its own shapes are drawn at 0.6 of their brightness, the rune with them, and it gives no light and no spark. No disc lies over it.
- **A prop's foot** is the lowest point of its solid shapes. A first shape that is an ellipse one can see through is its contact shadow: it stays flat on the ground while the prop falls.

## Beasts and faces

- **A shape names its view** as `south`, `side`, `north`, `notNorth`, `notSide` or `any`; the compiler draws a shape with any other word in every view.
- **A face at rest stays open:** hood, quiver and horns stop short of the eyes, and the eyes sit on the markers the night glow is drawn at.
- **A tail seen from behind** grows from the middle of the rump and hangs down the spine line; from the front it stays behind the hips, at most its tip showing low.
- **A long face** (a horse) is longer than it is wide, ends in a dark muzzle and keeps its nostrils at the outer edges; a pale round snout reads as a pig's.
- **A face of a few pixels** is drawn as rectangles on the art-pixel grid, so that no eye or nostril falls between two pixels.

## Cliffs, facings and mounts

- **A ledge** reads as a step: the higher ground ends in a lit lip, its face is two courses of broad broken stones with slanted stepped edges, its foot throws a shade that follows each stone, and fallen stones lie below. A side and a corner are built of the same stones.
- **Ground marks** grow in patches of 3 to 7 of one kind, with bare ground between, each mark at a place of its own within its tile.
- **A land's ground stays calm:** its tones are close values, and what is lighter or darker than they are lies in short, broken clusters (sandstone ledges on the mesa, glass shards and crust on the ashland).
- **A piece with a front** (the market stall) has a drawing for each of the four facings; it is never drawn by turning another, and the placement ghost and the building site draw the same picture once.
- **A mount seen from the front or behind** never hides its rider: head, shoulders and at least 4 art pixels of chest stand clear above the animal's head, ears and antlers may frame them, and the legs hang along the flanks. At the gallop the lowest hoof leaves the ground line by at most 3 art pixels, and the shadow shrinks by up to 15 % while all four are up. Seen from the side the gallop keeps its reach.

## Lamps, floors and shade

- **A lantern** lights its own place from its glass (`StationLights.StallLamp`), at most `PillarLampRenderer.MostLit` in a view, nearest first. Every pillar of the hub and of a village carries one, the back pillars of a stall too, so a square's lamps all burn at night. Past dusk (`PillarLampRenderer.DuskGloom`) glass and core are drawn again over the light map, so they shine. On Low the two front lanterns of a stall share one light and no glass shines; with reduced flashes the light holds still.
- **Contact shade** follows the art: as wide as its opaque foot less one art pixel each side, two rows of `#121628` and a paler one; a round foot steps in row by row.
- **Paving** is of one grey, `#7E8490`; one small stone in six is a little warmer (`#828284`) and one in six a little cooler (`#797F8D`), single stones and no blocks. It has a faintly warm ring `#868380` around a waystone, and cracks or moss in groups of 2 to 4 slabs, about one group to forty slabs. Where paving meets open sand or snow at its own height, tongues of the land lie over the curb: sand one to three pixels deep in the ground's own tones, snow up to four and heavier on the north and west. A door without a floor of its own stands on the floor of the room it opens into.

## Field, nodes and signs

- **A crop** is drawn as it looks (`CropDrawings`), a grown or ripe plant about eleven cells square and a young one about eight by ten, with its outline round the outer contour and between its parts only, three plants to a plot.
- **A sprinkler** against a farm plot stands on tilled, damp soil (`SprinklerBedBaker`), and no rim forms between the two.
- **What is left of a destroyed prop that is not a tree** lies flat: chips, splinters, pebbles or flat pieces, with no side under a top face. A stump is drawn only where there is one to dig up, which is a tree's.

  ![The dead tree's old leftover beside a willow stump](../screenshots/451-no-false-stumps/before.png)
  ![The dead tree's litter beside a willow stump](../screenshots/451-no-false-stumps/after.png)

- **An ore node** has an outline of its own and is never mirrored, so the seven are told apart in solid black and each keeps its light on the upper left.
- **A status sign** keeps the face clear: flames stand low, on the shoulders and on the head, bubbles rise beside the head, stars circle above it, and only the blindfold, which is what blindness is, crosses the eyes.
- **A buildable** is built of its material at three values from the upper left, with the marks of how it was joined: straps and rivets, nails, a rope lashing or a rope rail.

## Under the ground

Dark is a colour with an edge: the walls, the floor and the landmark of a place are read by their own tones, and the brightest thing is what one came for. All of it is cosmetic; walking follows the tiles. Code is in `app/Carbon.App.Rendering/World/Underground` and `World/Terrain/Underground`. `UndergroundPlaces` says what a tile is (cave, crypt, rift room, tower arena) from the generator alone, and floor, light, air and landmark ask it.

- **Walls** are `RockPainter.Tall` tall (`RockPainter.Thin` where rock is one tile thick), of large broken blocks under a lit crest two cells high; arenas and crypts are of cut stone courses. A few cells of blue-violet shade lie on the floor at the foot, and the rock behind the crest falls in three tones within two tiles. All baked.
- **Floors**: a cave two calm tones with marks in groups of 3 to 7 and at least three bare tiles between; a crypt worn slabs with a cut border round the great hall, moss and a missing slab; a rift room dark slabs, split from wall to wall by one crack in the colour of the room's number (teal, violet, ember, crimson); a tower clean slabs, with a border cut richer with every band of five floors.
- **One landmark a room**, in a wall or cut into the floor, never solid: in a cave, one to a square of `CaveLandmarks.Square` tiles on its longest south-facing wall of at least `CaveLandmarks.Width` tiles (giant ribs, a crystal vein, roots with glowing caps, a thin fall of water); in the crypt a row of stone wardens in the wall behind the chest; in a rift room a seal with one to four strokes, and in the tower the seal with a stair.
- **A landmark is a thing, not a sign.** Its hollow is broken stone with no ruler-straight side (`RaggedEdge`). The giant ribs are a skull and one back bone with ribs in mirrored pairs, smaller towards the tail; a thin fall pours over a lit lip at the top of its opening in threads that spread as they drop, into rounded foam and a pool on the floor.
- **Light**: a cave is dark ([ADR-068](../adr/ADR-068-lunar-cycle-night-darkness-and-blood-moon.md)) and an arena less so. In a cave one still sees the hero, the crest of every wall and the shape of the landmark: empty hands give a better lantern under the ground, below every light one makes, and crystal, roots and water carry a small light of their own. Warm torches (`ArenaTorches.Count`) stand in every arena; a soul brazier's flame and light have one colour; the crypt chest glows teal. The way out of a cave lets down the light of the hour outside (white at noon, amber at dusk, moon blue at night), and nothing else underground is that pale. An ordinary monster has a small pale light at its feet, without a name plate. Arriving, the dark begins brighter and settles (`ArrivalCurve.Settle`), and the torches catch one after another; after that it never gets darker.
- **One grade** under the ground whatever the hour (`TimeOfDayGrading`): cool shade, less saturation, a vignette.
- **Air**: drops from a cave roof that ring where they land, grave dust and at most three pale wisps in a crypt, sparks rising from a rift crack, dust in the torch light of a tower; about one still puddle to a square of `CavePuddles.Square` cave tiles each way that gives back the nearest light.

With reduced motion the drops, wisps and sparks are half as many and half as fast, bubbles and the fall of water stand still and torches burn from the start. With reduced flashes flames hold their light, no spark carries one, and arriving fades once (`ArrivalCurve.CalmFade`). Low keeps the walls, floors, seals and landmarks, a third of the air, no puddles and no wisps.

## Ruins of the underworld

Buildings of a vanished people that fell, drawn by code from the ruin's plan (`app/Carbon.App.Rendering/World/Structures/Bakers/Ruin*`).

- **Stone** is two thirds the colour of the region's rock and one third ash grey (`RuinStones`), so a ruin stands out from raw rock. Each region has one growth: moss in the Glowcap Forest, silt on the Sunless Shore, small crystals in the Crystal Forest, soot and a few ember cracks at the Sea of Fire.
- **Walls** join their four neighbours: large blocks in uneven courses, one dark band at one height through every wall, a crest that rises and falls and steps down at a free end. At most one detail a tile.
- **Floor** is painted, no structure: slabs that run towards the fire, a kerb along the walls, a path from the opening, a missing slab here and there, loose ones past the walls. A camp has trodden earth and a ring of ash.
- **Fallen stones** are tumbled blocks of the same stone, never grit. The **carved stone** stands whole, leaning or split by its tile, with the Root Flame (a drop-shaped flame over three crossing roots) cut into it as a dark groove, never a violet rune.
- **The surface keeps its own.** The broken watchtower's walls and stones are drawn as before.
- **Dark.** No torch. A wall is read by the tone of its lit crest, never by a light.

The first home before and after, in the Glowcap Forest and at the Sea of Fire:

![A home in the Glowcap Forest, before and after](../screenshots/480-ruins-that-were-once-built/home-glowcap-before-after.png)

![A home at the Sea of Fire, before and after](../screenshots/480-ruins-that-were-once-built/home-sea-of-fire-before-after.png)

The broken watchtower of the surface, before and after:

![The broken watchtower, before and after](../screenshots/480-ruins-that-were-once-built/watchtower-before-after.png)

## Beasts of the underworld

Eight species and a boss (archetypes 146 to 154) are drawn for the four underworld regions and are in the art catalog ahead of `monsters.json`. Each is told apart by its outline first, and what gives light in it declares `lights`. The gloom snapper lies in the silt in its `hidden` clip, with only its fin above, and comes out with `emerge`. The generators are `tools/assets/beast_*.py`.

The wader, the snapper and others draw a neck or a jaw on a limb's bone. In a fall seen from the side a limb's bone is not slid forward (`ProfileLimbs`), so a part carried on one may only turn and drop.

![The nine beside their nearest neighbours, filled black at game size](../screenshots/463-beasts-of-the-deep/silhouettes.png)
![First drafts beside what was delivered](../screenshots/463-beasts-of-the-deep/first-and-last.png)
![Glowcap brute: four views, walk, blows and death](../screenshots/463-beasts-of-the-deep/146-glowcap_brute.png)
![Spore drifter: four views, walk, blows and death](../screenshots/463-beasts-of-the-deep/147-spore_drifter.png)
![Gloom snapper: four views, walk, blows and death](../screenshots/463-beasts-of-the-deep/148-gloom_snapper.png)
![Pale wader: four views, walk, blows and death](../screenshots/463-beasts-of-the-deep/149-pale_wader.png)
![Shard stag: four views, walk, blows and death](../screenshots/463-beasts-of-the-deep/150-shard_stag.png)
![Prism weaver: four views, walk, blows and death](../screenshots/463-beasts-of-the-deep/151-prism_weaver.png)
![Magma tortoise: four views, walk, blows and death](../screenshots/463-beasts-of-the-deep/152-magma_tortoise.png)
![Kiln hound: four views, walk, blows and death](../screenshots/463-beasts-of-the-deep/153-kiln_hound.png)
![Keeper of the Root Fire: four views, walk, blows and death](../screenshots/463-beasts-of-the-deep/154-root_fire_keeper.png)

## Shores and seams

Where two grounds or ground and water meet, the drawn line is not the tile edge. Both are drawn in art pixels on a grid fixed to the world, so a line is the same across chunks, after a rebake and in any order of baking. All of it is cosmetic: walking and wading follow the tiles. Code is in `app/Carbon.App.Rendering/World/Terrain/Shores` and `Seams`.

The waterline is one function of world position (`ShoreLine`): two waves of about four tiles and one and a half, and a jitter, at most `ShoreLine.Bound` art pixels into land or water, never a step of more than one. A convex corner that is not cut is rounded inside the same bound, and by deep water the line never leaves the land. The land's bands, the water's and the foam all ask it. The inner end of a wide band and the outer end of the shallows swing on longer waves of their own.

| Land | Bank | Water | Extras | Foam |
| :--- | :--- | :--- | :--- | :--- |
| Sand (beach, desert) | wet and damp bands; no bank, no lip | clear shallows | none | yes, leaving the wet band darker |
| Grass (plains, savanna, blossom, forest, jungle) | where the water lies south, turf hangs over an earth face; else a thin sunlit rim in clumps with gaps | shade under the face; else clear shallows, about half as strong as at sand | turf clumps, blades over the water | thin, half strength |
| Swamp | mud, no edge line | murky | puddles, scum, reeds | none |
| Snow and ice | white lip, blue shade | ice rim | cracks, a few floes | none |
| Rock (mesa, cavern) | ledge pieces in the cliff colours with a lit top and a dark side, on every other tile | dark foot | stones in the water in twos and threes before a ledge | at the stones |
| Volcanic | basalt, lit crust | dark, no turquoise | rare ember cracks | grey, sparse |

`ShoreStyles` is that table. Every lip, stone and floe takes its light from the upper left. Foam is a broken line one art pixel wide, at most `ShoreFoamSpots.RectsPerTile` rectangles a tile a frame, one wave travelling along the coast; on `Low` and with `ReduceMotion` it lies still and sparser.

A seam between two land biomes at one height goes up to `SeamLine.Bound` art pixels into either side; `SeamStrength` says which lies on top. Beyond it lie loose patches of the other ground, three to seven together within 10 pixels, with bare stretches of at least a tile between, and each side's own flora reaches over in clusters. `Low` keeps the line alone. Snow over a green land has a lip of its own: lit where it faces up or left, a blue shade where it faces down or right, a half tone beyond the line, and its patches are small mounds.

## Water

A body, a boat and the light stand on the water in whole art pixels. All of it is cosmetic. Code is in `app/Carbon.App.Rendering/Water` and `World/Boats`.

- **A body** keeps its own picture: what lies under the water line is cut there and tinted toward the water's colour, more the deeper it is (`WaterTint.Shallow` to `WaterTint.Deepest`). Nothing outside the body is tinted. The line itself is one art pixel high, two cells wider than the body on each side, with one gap that wanders.
- **Rings** are broken 2:1 ellipses, one every `BodyRings.MovingEvery` seconds moving and `BodyRings.RestingEvery` at rest, two at most.
- **A diver** is tinted all over, never framed, and lets out a few small bubbles. Under a diver, faint clusters of light drift on the sea bed. Nothing is drawn over the screen for water.
- **The sky** leaves short stepped glints on open water. A full night moon lays one broken lane toward the upper left.
- **A boat** has a dark row and a broken foam row where its hull meets the water, following the hull in each facing, and a V of foam that opens `WakeFoam.OpeningDegrees` to each side and leaves the middle calm. On ground that is not water neither is drawn.
- **Moonlight pools** lie only on open dry ground: not on water, under a close stand of trees or in a cave.

Under `ReduceMotion` rings, bubbles and glints stand still at half strength. Under `ReduceFlashes` there are no glints and no moon lane. `Low` keeps the water line and the tint only.

## The smithy's stage

The forge and repair windows show one small place: a dark back wall, one warm light from the hearth on the left, an anvil on a stump and the item lying on it, all on one grid of 2 px cells. The hammer has a few fixed poses and hangs a moment before it falls; on the hit the item dips a cell and the stage shakes a cell. An outcome is read from what happens to the item itself: heat that fills its shape, a ring and a new sheen, one grey puff, a jagged crack, pieces cut from its own picture. `ReduceMotion` keeps the hammer's poses and takes away the shake, the rise, the sparks and the flight of pieces; `ReduceFlashes` halves the forge light and drops the burst; Low throws only a few sparks a blow (`StageStyle.Sparks`), with no burst, rain or flicker. Code is in `app/Carbon.App.Rendering/Effects/Forge`.

## The balloon and the flight

One painter (`BalloonPainter`) draws the airship balloon in cells, moored and in flight; only the size of a cell differs. A moored cell is the whole number of art pixels nearest `AirshipBalloonRenderer.CellWorldSize`, so the envelope keeps about the same size in the world at any window size and zoom. Its burner is the one light; while it burns, the lower envelope and the ropes are brighter, in two steps toward the mouth.

The flight between worlds (`app/Carbon.App.Rendering/World/Flight/`) is a film in cells of the window's grid. `FlightTimeline` alone says when and how far, in small values (`FlightMoment`); where a thing stands is a pure function (`FlightBankDrift`, `LandPlacement`, `VesselSwing`, `CelestialPath`, `FlockPath`, `WindPath`) and a class named after the thing paints it. Still pictures are painted once, one a frame, behind the closed bank of clouds. Look at `balloon.png` and the `flight_*.png` pages from `tools/screenshots/filmstrip.sh` before changing one.

- **One sky.** The moon (`MoonDisc`, with its phase) and the three star sizes (`StarCells`) are the title's too; the banks come from `CloudBankShapes` and the birds from `BirdFlight` and `BirdPainter`.
- **The clock places the lights.** The sun rises on one side, stands high at noon and sets on the other, wider and warmer near the horizon; the moon does the same through the night. Stars and twinkles belong to the night, and rain hides all of them.
- **Depth.** Three layers of banks, each at its own speed, all going one way with the birds; the far layer takes the colour of the sky. One or two small islands hang in the far layer. The land grows to at most `LandPlacement.Largest` on the way down, about the column under the basket, and shrinks on the way up. No bank covers the hero for more than a moment.
- **The vessel** swings as one body, its ropes sagging and its sandbags and lanterns a step behind. While the burner burns the flame is taller and lights the envelope, the ropes and the passenger's face. The passenger leans on the rail toward the side the land or island comes from. Before the closing sweep the balloon slows and settles by one cell.
- **Room for the hero.** The ropes are long enough that sky shows between the burner and the head of whoever stands in the basket, whatever they wear; the moored balloon, the same shape, stands nine cells taller with them.
- **A cloud's base** is scalloped and drawn in at its ends, never a straight slab much over twenty cells; every cloud of the bank, lying on its own body colour, is shaded with the soft tones between that colour and the light and the shade; one low in the bank has two of them alone (`CloudCluster.PaintDeep`), with the shade as one cell of its base.
- **Wind** is a few short lines when it does not rain.
- **Settings.** Reduce motion keeps still pictures and the fading bank; reduce flashes keeps the burner steady; low moves the middle and near banks as one and drops the far islands, birds, wind and the land's growth.
- **Moored at night** the burner throws a soft warm pool that breathes and does not turn the grass lime.

## The cloud of a flyer

Whoever flies in Creative Mode (ADR-078) stands on a small cloud, the own hero and every other player alike. The flyer keeps the idle clip and leans into the way it goes, further the faster; its legs never walk and it never tucks as in a jump. Code is in `app/Carbon.App.Rendering/World/Actors/Clouds`; every length, time and colour is in `FlightCloudLook`.

- **Shape.** Overlapping puffs of different sizes with a curled end at each side, a little wider than the figure, in the art pixels of the figures and as large on every preset. Four values and a dark rim that tells it from snow: the brightest edge toward the upper left, the lit body, shade, and a deep shade under the base. Three shapes, one to a figure (`FlightCloudPainter`).
- **Light.** It takes the light of the hour as the sky's clouds do (`SkyPalette`): warm at dusk, blue by night, grey in rain; the night darkens it further with the rest of the world, but a faint light of the moon stays under each cloud, or it would be as dark as the ground. Wisps and a gathering cloud keep their blue underside, which tells them from snow.
- **Footing.** The part behind is drawn before the figure and a lip over its soles after it, so the feet stand a pixel or two in the cloud. It bobs with the figure, and the shadow on the ground is the cloud's.
- **Take-off.** Wisps spiral in, a ring of mist runs out over the ground, and the cloud swells under the feet a little too far and settles. Figure and cloud dip and rise, and the knees give.
- **Hover.** The puffs swell and sink one after another and roll slowly over each other, and the curls turn.
- **Flight.** The leading end rounds up and the rest draws out into two or three curling streams; small puffs break off behind and fade. Faster, as at a sprint, the streams are longer and the puffs more. Cape and tail flutter.
- **Turn and stop.** The tail swings round behind the figure with a little overshoot and the cloud banks; on a stop the tail runs on and bumps into it. A sharp turn or a stop also throws a puff on ahead, the way the cloud was going.
- **Landing.** The cloud flattens under the feet and bursts into puffs that roll away and fade, and the knees give.
- **Another's flight** is read from the replicated height resting at `CreativeColliders.FlightVisualHeight` (`FlightClouds.ReadFlight`). A jump only passes that height, so it never shows a cloud; another's cloud therefore starts a tenth of a second after the flight. One who flies on after a long frame, a moment out of view or a leap keeps the gathered cloud, with no second take-off.
- **Nobody else.** A rider, a sailor, the fallen and whoever only looks on have none.
- **Settings.** Reduce motion keeps a still cloud that fades in and out, with none of the motion above; Low draws fewer puffs, without streams, curls, ring or wisps.

Five flights by day, on the move, over snow, by night and over water, first as they are drawn with no cloud and then with it:

![Flyers drawn without a cloud](../screenshots/450-a-cloud-to-fly-on/before.png)

![Flyers on their clouds](../screenshots/450-a-cloud-to-fly-on/after.png)

Both human bodies, still and in eight directions, and the cloud gathering, parting, with Reduce motion and on Low (`flight_cloud_*.png` of the filmstrip):

![Body 0 on its cloud](../screenshots/450-a-cloud-to-fly-on/sheet-body0.png)

![Body 1 on its cloud](../screenshots/450-a-cloud-to-fly-on/sheet-body1.png)

![The cloud gathering and coming apart](../screenshots/450-a-cloud-to-fly-on/sheet-moments.png)

The motion frame by frame (`flight_cloud_film_*.png`):

![Take-off](../screenshots/450-a-cloud-to-fly-on/film-takeoff.png)

![Hover](../screenshots/450-a-cloud-to-fly-on/film-hover.png)

![Flight, at cruise and at a sprint](../screenshots/450-a-cloud-to-fly-on/film-flight.png)

![Turn and stop](../screenshots/450-a-cloud-to-fly-on/film-turn.png)

![Landing](../screenshots/450-a-cloud-to-fly-on/film-landing.png)

## The air of a land

What drifts over a land lives in the world, not on the lens: `BiomeParticles` places each mote from a hash of its square (`BiomeParticles.GridSize`) and the time, so it keeps its path while the camera moves. A mote is one art pixel (four in ten), two (four in ten) or three, and never larger, and stands out against the ground of its land: snow is white, its far flakes one cell; a spore carries a faint darker cell under it. Snow falls with a shade cell under it, ash and embers rise from the ashland, spores hang over swamp and jungle, petals and leaves tumble, and over sand the wind runs low streaks (`SandStreaks`): short runs of cells in one row, broken once. Birds (`AmbientLife`, `LandBirdPainter`) cross plains, beach and savanna in small groups (`AmbientLife.MaxBirds`), one group every `AmbientLife.Seconds`, with their shadows on the ground; there are none at night, under water or in a cave. `ReduceMotion` halves the count and the speed and removes the birds; `ReduceFlashes` holds the light of an ember still.

Under a crown lie three steps of shade in `#121628` with an uneven edge and three small holes of light (`CanopyShade`, `CrownShadeShape`), never a star; Low draws one step.

A prop may have more than one body: `groundVariants` beside `groundShapes`, picked by the hash of the prop (the boulder is flat, tall or split, the dead tree upright, snapped or forked).

## One wind

One wind blows over a world, the same for everyone in it: it comes from the server's clock and the rain, its gusts run over the land as fronts, and nothing else computes one (`WindField`, `WindClock`). What is light moves with it, toward the east: blades and crowns lean, chimney, campfire and pot smoke bows as a gust passes over its fire, falling leaves are carried, the loose hem of a banner or a stall's valance swings while its upper line stays, war flags fill and a cape lifts a few degrees whichever way its wearer looks. Under a roof, in a cave and in water the air is still. `ReduceMotion` leaves smoke and leaves to rise and fall where they are and keeps the 2 px of plants, cloth and capes; on `Low` cloth and capes hang still and smoke rises straight.

## What the weather leaves

The land remembers rain and snow and gives them back slowly. All of it is cosmetic, lives on the client and follows one memory per world (`app/Carbon.App.Rendering/World/Weathering`). It keeps to the [rules](#rules): square art pixels on the world's one grid, no smooth circle or thin line on the ground, light from the upper left, shade by hue in at most three values, clusters with calm ground between them, and every mark under shades, markers, danger zones and figures.

- **The clock.** Ordinary rain wets the ground (`GroundWeather.WetSeconds`), stands puddles and fills them (`GroundWeather.PuddleSeconds`), and covers a snow land (`GroundWeather.SnowSeconds`); a storm is faster in proportion. A dry day takes the wet (`GroundWeather.WetDrySeconds`), the puddles (`GroundWeather.PuddleDrySeconds`) and settles the snow (`GroundWeather.SnowSettleSeconds`); night is slower (`GroundWeather.NightPace`). The first word about a land after you enter it decides: in rain it is found full (wet, puddled, snowed), and in clear weather it is as you left it, or dry if you have never been.
- **Wet ground** is the ground multiplied toward `#BCC6DB` before its brightness steps, so it stays three values. Sand darkens as much and dries faster (`GroundWeather.SandDrySeconds`). Floors under a roof and open water stay as they are. Roofs take the same tone. Wet paving in the open also gives the sky back: level runs of 3 to 8 cells on even rows, in a pale blue turned toward the hour, that shrink from both ends as it dries. A run shorter than 3 cells is gone, so long runs last longest, nothing ends as a dot and none is left at a third wet.
- **Puddles** lie only on open level land, one at most in each 4 × 4 tiles, about half of them, more in the swamp, none in snow, desert, beach or ashland. Each is three flat ovals of its own shape with an uneven edge, in the sky's tint turned to water, a value above the wet ground, with a lighter upper band, a dark bank two cells deep above, a lit lip below and two broken runs that sway; on grass two tufts stand over the edge. After dark a puddle gives back a run in the colour of the nearest light that reaches it, a little paled, on the side toward the lamp and fainter the further it stands, else two pale runs of the moon. It fills from its deepest cell and dries back the same way. A drop in it makes a ring no wider than five cells, cut at the edge.
- **Drips** leave a front eave every 1.5 tiles and each crown, a second or so apart in rain, then ever more seldom: crowns stop after `DripTimetable.CrownSeconds`, eaves after `DripTimetable.EaveSeconds`. At most `Drips.Most`.
- **Fresh snow** pales the whole of a snow land into one calm sheet (`#BAC9E0`) and grows soft drifts of `#EEF4FC` on it, with a half tone between the two. A dark translucent shade on the ground, a joint of paving above all, turns into a pale blue groove. Its cells are 1.5 units fixed to the world, so nothing moves with the zoom. Rocks, stumps, bushes and crowns get one or two rows along their upper edge, deeper on the left. A snow pine wears its own.
- **Prints** stay in snow, in the sand of beaches and deserts and in the mud of swamps, behind players, villagers and mounts, never behind monsters or whoever swims, wades, jumps, flies or walks under a roof or on a laid floor. A foot leaves a dent with a lit edge under it every `PrintTrail.Stride`, left and right in turn; a hoof leaves a shoe every `PrintTrail.HoofStride`. Over snow it is a darker blue than the snow; over sand and mud it is thin, so it takes the colour of the ground under it. Snow, sand and mud each fill a print in their own time, snow faster while it snows, and rain washes sand and mud smooth (`PrintClosing`). At most `PrintTrail.Most`; a full ring gives up one out of view first.
- **Breath and steam** are a few faint cells: a puff at each mouth in the cold every 2.6 to 3.8 s, and broken rows rising from puddles while the sun is new on wet ground.

`Low` keeps the wet tone, still puddles and fresh snow, with no shine and no prints. `ReduceMotion` holds the water still, drops the drips and lets breath and steam fade where they are.

## The sky under a town

`app/Carbon.App.Rendering/World/Sky/` paints what surrounds Skyhaven in cells: an air colour by hour and weather, the land far below in muted tones, stars with a pin of light, three layers of cloud banks, birds, the rock hanging under every edge and the falls; petals, motes and fireflies go over the figures. It shows only where the tile is open sky with no floor on it. The island is shaped on the art pixel of the resting zoom. `TownSky` sets the order, one class draws each thing, and what hangs from the island is found once a chunk (`SkyAtlas`), never from the view. Low draws one layer of clouds and no birds, petals or bow.

## A cast

A line in the water is read from across the screen, moment by moment ([fishing](../world/fishing.md#what-one-sees)). The code is in `app/Carbon.App.Rendering/World/Fishing`.

- **One story, many painters.** `CastStory` turns the server's phase and its age into a moment; the pose, float, line, water, shadow and catch read that moment and keep no clock of their own. Sounds follow the server's phase and take their delays from `CastStory`.
- **A picture of the client's own is never a sign.** A nibble has no sound and no mark, and is smaller than a bite in every way.
- **Loud only once.** The bite is the one moment with a mark over it; every other one stays on the water.
- **The rod keeps clear.** It crosses the face in no direction, resting or cast, and its line starts at its drawn end, bent or straight.
- **The float keeps off the head.** A cast up the screen that would end on the angler is drawn above them, rings and shadow with it, and the line passes beside the head. The room kept is the head and as far to either side of it as the widest thing on the water reaches (`HeadClearance`, `FisherFigure`).
- **The catch is the fish's picture**, held above the head large enough to tell the species, with its name; rarity is said by the word and a 3 px bar, never by colour alone.
- The contest on the own line is drawn on square cells of its own, over the world (`FishFightRenderer`); its figure of a fish is one for every species.
- A cast keeps to a vertex budget besides the figure, the rod and the plate (`FishingStoryTests`), adds no draw call and allocates nothing in a frame; its line is one quad for each straight run of cells.

## Shots and spells

A shot is told apart from another in solid black by its form, and by whose it is: a hero's has a dark outline and a whole tail, a monster's a red leading edge and a broken one. Its element's colour says what it does, the same colour its danger zone and burst have. The table is in [combat-animation.md §3.12](combat-animation.md#312-shots).

## What a hero carries

- A tool carried on the shoulder goes behind the head, and in profile a hammer or hoe wound up passes behind the ear; neither crosses the eye.
- The hand on a grip is as round as the free one, with a crease for its thumb.
- A cape is told from behind by its hem and its work, another for each chest style (`CapeHem`, `CapeTrim`).
- Short hair from behind has an ear at each side, a nape in locks and shade on the side away from the light; cropped hair shows its crown too.
- An arrow has a steel or bone point ahead and feathers that open backward, so its way is read in all eight directions.
- An item icon shows the thing itself, never what it grows into or what a button does: a seed is a tied pouch with an emblem of its crop, a hide is a spread skin, a gem is a cut stone.

## Nothing on the hero

The player's whole figure, the catch plate or cast arc over them, the head of their target and the mast and sail of their boat are kept clear (`OverlayReserve`) by plates and loot names alike, and in a fight the player's own name leaves. A heap on the player's figure is named below their feet. A heap's names stack, at most `LootLabelStack.MostNames` and then `+n`, in their rarity's colour. Numbers that start together on one target stand in a column, each a line over the last; damage the player takes stands beside their head, never over it. A prompt goes under the thing it names, or over it when that would cover the player, their name or the thing's, in canvas units at every UI scale. Who says what and where it goes is in [combat-animation.md §3.9](combat-animation.md#39-combat-numbers-and-plates). A tree crown or a balloon drawn over the player's figure, and a trunk in front of their feet, fade to about a third, a crown's blobs a little further (`HeroSight`).

## Titles

A language's titles come from one face. Titles (`fonts.display`) and rare names (`fonts.arcane`) are Cinzel and Uncial Antiqua in English and Playfair Display SC Bold in Vietnamese, because neither English face draws every Vietnamese letter. The game's name is Cinzel in every language (`wordmark` in `locales.ini`). `LocalizationTests` fails when a letter of a language is missing from the first face of a stack.

## Villagers

A keeper is read from the outline before the colour: the merchant's belly and feathered hat, the wanderer's pack, the ore broker's helmet lamp and pick, the pointed hood, the two-tipped cap. Each rig carries its trade in its hands and works at it inside one idle loop, borrows the merchant's stroll, wears a lamp at the belt at every hour, turns to a player within talking reach, exchanges a look with a standing neighbour now and then, and otherwise faces south (`VillagerAttention`). Between its rare steps it rests a while, and a step never turns its eyes. Look at `villagers.png` from `tools/screenshots/filmstrip.sh` before changing one: its last rows show every villager in solid black.

## Great figures from every side

- **A profile is a drawing of its own,** never the front with a feature taken away: a narrower trunk, one eye, a jaw past the skull, the near arm over the trunk but under the head (a raised fist never covers the face) and the far one a sliver behind it, wings, pack or spikes trailing. Its shapes face `side`, its joints are the rig's `sideBonePivots`, and what front and back share but a profile draws another way faces `notSide`.
- **A back view shows nothing of the front** (no face, gem, breastplate, mouth or belly plates) and has marks of its own: wing roots, a spine, a mane, a cloak's lining, a wing case.
- **A head is read by its shape:** a muzzle or snout that narrows, eyes under a brow, teeth against a dark mouth; two bars on a ball are no face.
