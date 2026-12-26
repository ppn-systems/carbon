# The look: warm lantern, night glass

A crisp pixel world under one upper-left light; calm dark glass with one ember accent over it. These rules hold for every screen. The window and menu details are in [hud-ui.md](hud-ui.md) and [menu-ui.md](menu-ui.md); the pixel grid is [ADR-051](../adr/ADR-051-pixel-art-render-mode.md) and night darkness [ADR-068](../adr/ADR-068-lunar-cycle-night-darkness-and-blood-moon.md).

## Rules

1. **Two layers, never mixed.** The world is square art pixels on one grid (one art pixel is `GeometryBatch.MinLineThickness`, about 1.5 world units at 900p): figures, items, plants, tiles, shadows on the ground, hit effects. The smooth layer is panels, text, light map, fog and vignette. No smooth circle or thin vector line on a figure or on the ground; build it from cells, or from an ellipse with a hard edge.
2. **Light comes from the upper left.** Highlight on top and left, shade on bottom and right, also when a figure is mirrored. The ground shadow is blue-violet `#121628`, never pure black.
3. **Shade by hue.** Light bands turn to warm yellow, dark bands to blue-violet. A material has at most 3 values plus outline.
4. **Outline.** Figures, items and props have a one-pixel near-black outline (`#0F172A` or `#141824`). Rarity, forge and element colour never replace it; they sit outside it or in the highlights.
5. **Palette.** UI: glass `#0B0F18`, hairline white alpha 30, ember `#D67A3E` (the action or the active thing), text `#ECF0F5`, muted `#98A3B4`, brass `#E0CA98`, good `#60A880`, warning `#BE9C62`, bad `#BC4C52`. World: saturated focus (fire `#FF9A3C`, waystone `#6FC8FF`) on calm ground. Rarity: `#5CB868`, `#4C92E6`, `#B068E2`, `#EEA034`.
6. **Silhouette first.** Species, armour piece, icon and skill are told apart in solid black at game size. Colour alone never carries meaning.
7. **Empty space is calm, detail comes in clusters.** No evenly scattered marks: groups with bare ground between them. One focal point per screen; the HUD never outshines it.
8. **Motion has weight.** Anticipate, strike, settle. UI enters in 160 to 220 ms (ease-out-back, s = 1.4) and leaves in 110 to 150 ms (ease-in). Positions snap to whole pixels. `ReduceMotion` stops slides, scaling, bounce and kicks and leaves fades; nature's sway of up to 2 art pixels stays. `ReduceFlashes` scales white flashes to 35 % and turns pulses into a steady state.
9. **Shape of the UI.** One plate (`HudPlate`), one set of text scales (`UiMetrics`), an 8 px grid, right edges at viewport width minus 16. Meaning is a 3 px bar on the left or under a cell, never a coloured full outline; the one coloured ring is the ember one around what is chosen. No ornament.
10. **Budget.** Zero allocations per frame, no new full-screen pass, no new draw call per frame. A frame is budgeted in draw calls, vertices and bytes, which [`frame-budgets.json`](../../tools/screenshots/frame-budgets.json) holds for the scenes CI measures ([how to read them](../performance.md#client-frame-budgets)). Milliseconds only compare two builds on one machine, each run three times. The Low preset draws static shapes only, the air of a land aside: a third of it, without lights.

## Moments

What happens at a figure is shown around it, never on its body, in cells of the world grid. Each moment is a function of its age and the player's settings (`Effects/Moments`, `FireworkShape`, `CastFlash`); a painter only draws it.

1. **A realm breakthrough** plays at the hero and at every player in sight whose realm rises: cells are drawn to the feet for a quarter of a second, a ring of cells opens to 2.5 tiles and is gone at 0.7 s, motes rise beside the figure until 1.6 s, and a light of the realm's colour dies away by 1.2 s. At most four play at once. `ReduceMotion` leaves out the draw-in and the ring; `ReduceFlashes` drops the light and halves the cells; Low draws no motes and no light.
2. **A skill cast** flashes at the hand: a star of seven cells for 90 ms with a small light of the skill's colour. A sprite sheet that would land on the caster is heard and not drawn.
3. **A firework** rises as a trail of five cells and bursts into 28 sparks with tails that fall and go out in clusters; the burst lights the ground for 0.4 s. `ReduceFlashes` halves the sparks and drops the light; Low has no light.

Captures, before on the left and after on the right: [death](../screenshots/282-a-fall-and-a-breakthrough/death_screen.jpg), [death at night](../screenshots/282-a-fall-and-a-breakthrough/death_screen_night.jpg), [breakthrough banner](../screenshots/282-a-fall-and-a-breakthrough/levelup_banner.jpg), [achievement](../screenshots/282-a-fall-and-a-breakthrough/achievement_banner.jpg), [rift room](../screenshots/282-a-fall-and-a-breakthrough/rift_room.jpg), [rift boss](../screenshots/282-a-fall-and-a-breakthrough/rift_boss.jpg), [fallen in a rift](../screenshots/282-a-fall-and-a-breakthrough/rift_fallen.jpg), [skill cast by day](../screenshots/282-a-fall-and-a-breakthrough/skill_cast_day.jpg), [by night](../screenshots/282-a-fall-and-a-breakthrough/skill_cast_night.jpg), [firework](../screenshots/282-a-fall-and-a-breakthrough/season_firework.jpg). New: [the fall](../screenshots/282-a-fall-and-a-breakthrough/fall_first.jpg), [breakthrough at 0.3 s](../screenshots/282-a-fall-and-a-breakthrough/break_early.jpg), [at 1.0 s](../screenshots/282-a-fall-and-a-breakthrough/break_late.jpg).

## Words

One thing has one name on every screen: the catalogue's, in both languages ([quests.md](../quests.md#words)).

## Shared parts

The curves are in `UiMotion` and the spring in `UiSpring` (`desktop/Carbon.Desktop.Ui/Skin`); use them instead of a curve of your own. Items, rows, cards, tabs, scroll bars, fields, dialogs and money have shared parts, listed in [hud-ui.md](hud-ui.md) with the windows that still draw their own; a new window draws none of its own.

## Roofs

A roof carries snow only when the ground in the middle of the house is frozen tundra or alpine peaks, whatever it is built of (a flat clay roof then shows a thin white rim). Elsewhere a stone house has a dark slate roof. Every room has a roof, up to the largest the engine calls a room; a large roof keeps its house's quad budget and gets wider rows and shingles. Captures: [prompt 183](../screenshots/the-world-as-it-is/).

A house keeps its roof on (`RoofOpacity`): whole from the street, 35 % over a hero who stands behind it, gone for the building he stands in, in 180 ms (at once with reduced motion). The roof and front are sorted with whoever stands there by their foot lines, so a figure before a house is drawn over it. Light of a room and its stove reaches the night only as far as the roof is open; light from a door or window stays. A figure, a construction marker or an act's chips on the floor of a house whose roof shows lie under it (`RoofCover`). From inside, the yard is dimmed with `#0F172A` to alpha 150 from the walls on (one tone on Low), never black; only the half tile next to the walls is a touch lighter (142), so no bright frame stands round the house. Pairs, before left and after right: [from the street](../screenshots/278-a-house-keeps-its-roof-on/village_roof_near.jpg), [behind a house](../screenshots/278-a-house-keeps-its-roof-on/roof_behind.jpg), [inside](../screenshots/278-a-house-keeps-its-roof-on/village_roof_in.jpg), [a smithy](../screenshots/278-a-house-keeps-its-roof-on/village_forge_in.jpg), [a stall at night](../screenshots/278-a-house-keeps-its-roof-on/stall_night.jpg), [the hub's paving](../screenshots/278-a-house-keeps-its-roof-on/hub_people.jpg).

A sloped roof under snow carries it over three quarters of both slopes, lit `#E8EEF8` on the slope to the light and `#C4CEE4` on the other, `#9AA6C8` in its hollows, with a crest along the ridge. The cover ends in broken steps of 2 to 5 art pixels, a tongue here and there hangs over the eave with its shade under it, and the roof material shows at eaves and gables; never a straight lower edge. A flat roof keeps a drift along its rim, thicker in the upper left corner.

A clay roof is flat: on a rectangular house a parapet 4 art pixels wide with its lit crest, 3 art pixels of shade inside it on the top and left, a deck one value darker, beam ends every 8 art pixels under the south edge, and one cluster of roof things (awning, drying mat, jars or stair hatch) chosen by where the house stands. A room of another shape is still two flat halves with a line between them.

## Cliffs, facings and mounts

- **A ledge** reads as a step: the higher ground ends in a lit lip, its face is two courses of broad broken stones with slanted stepped edges, its foot throws a shade that follows each stone, and fallen stones lie below. A side and a corner are built of the same stones.
- **Ground marks** grow in patches of 3 to 7 of one kind, with bare ground between, each mark at a place of its own within its tile.
- **A piece with a front** (the market stall) has a drawing for each of the four facings; it is never drawn by turning another, and the placement ghost and the building site draw the same picture once.
- **A mount seen from the front or behind** never hides its rider: head, shoulders and at least 4 art pixels of chest stand clear above the animal's head, ears and antlers may frame them, and the legs hang along the flanks. At the gallop the lowest hoof leaves the ground line by at most 3 art pixels, and the shadow shrinks by up to 15 % while all four are up. Seen from the side the gallop keeps its reach.

Before above and after below, or after alone for a new sheet: [prompt 285](../screenshots/285-props-and-roofs/).

## Lamps, floors and shade

- **A lantern** lights its own place: `#FFB766`, radius 112, strength 0.55, at its glass, at most 24 in a view, nearest first. Every pillar of the hub and of a village carries one, the back pillars of a stall too, so a square's lamps all burn at night. Past dusk (gloom above 0.35) glass and core are drawn again over the light map, so they shine. On Low the two front lanterns of a stall share one light and no glass shines; with reduced flashes the light holds still.
- **Contact shade** follows the art: as wide as its opaque foot less one art pixel each side, two rows of `#121628` and a paler one; a round foot steps in row by row.
- **Paving** is of one grey, `#7E8490`; one small stone in six is a little warmer (`#828284`) and one in six a little cooler (`#797F8D`), single stones and no blocks. It has a faintly warm ring `#868380` around a waystone, and cracks or moss in groups of 2 to 4 slabs, about one group to forty slabs. A door without a floor of its own stands on the floor of the room it opens into.

## Shores and seams

Where two grounds or ground and water meet, the drawn line is not the tile edge. Both are drawn in art pixels on a grid fixed to the world, so a line is the same across chunks, after a rebake and in any order of baking. All of it is cosmetic: walking and wading follow the tiles. Code is in `desktop/Carbon.Desktop.Rendering/World/Terrain/Shores` and `Seams`.

The waterline is one function of world position (`ShoreLine`): two waves of about four tiles and one and a half, and a jitter, at most 3 art pixels into land or water, never a step of more than one. A convex corner that is not cut is rounded inside the same bound, and by deep water the line never leaves the land. The land's bands, the water's and the foam all ask it. The inner end of a wide band and the outer end of the shallows swing on longer waves of their own.

| Land | Bank | Water | Extras | Foam |
| :--- | :--- | :--- | :--- | :--- |
| Sand (beach, desert) | wet 2 to 4, damp 3 to 10; no bank, no lip | clear shallows 4 to 10 | none | yes, leaving the wet band darker |
| Grass (plains, savanna, blossom, forest, jungle) | where the water lies south, turf hangs 1 to 2 over an earth face 3 over 1; else a sunlit rim 1 to 2 wide in clumps of 3 to 6 with gaps | shade under the face; else clear shallows 2 to 6, half as strong as at sand | turf clumps, blades over the water | thin, half strength |
| Swamp | mud 3 to 9, no edge line | murky | puddles, scum, reeds | none |
| Snow and ice | white lip 2, blue shade 1 | ice rim 2 to 5 | cracks, a few floes | none |
| Rock (mesa, cavern) | ledge pieces 9 to 14 in the cliff colours with a lit top and a dark side, on every other tile | dark foot | stones in the water in twos and threes before a ledge | at the stones |
| Volcanic | basalt 3 to 8, lit crust | dark, no turquoise | rare ember cracks | grey, sparse |

`ShoreStyles` is that table. Every lip, stone and floe takes its light from the upper left. Foam is a broken line one art pixel wide, at most 8 rectangles a tile a frame, one wave travelling along the coast; on `Low` and with `ReduceMotion` it lies still and sparser.

A seam between two land biomes at one height goes up to 7 art pixels into either side (`SeamLine`); `SeamStrength` says which lies on top. Beyond it lie loose patches of the other ground, three to seven together within 10 pixels, with bare stretches of at least a tile between, and each side's own flora reaches over in clusters. `Low` keeps the line alone.

Captures, before above and after below: [sand](../screenshots/263-a-shore-worth-walking-along/sand.jpg), [grass](../screenshots/263-a-shore-worth-walking-along/grass.jpg), [swamp](../screenshots/263-a-shore-worth-walking-along/swamp.jpg), [snow](../screenshots/263-a-shore-worth-walking-along/snow.jpg), [rock](../screenshots/263-a-shore-worth-walking-along/rock.jpg), [volcanic](../screenshots/263-a-shore-worth-walking-along/volcanic.jpg), [diagonal coast](../screenshots/263-a-shore-worth-walking-along/diagonal.jpg), [islet](../screenshots/263-a-shore-worth-walking-along/islet.jpg), [river](../screenshots/263-a-shore-worth-walking-along/river.jpg), [grass seam](../screenshots/263-a-shore-worth-walking-along/seam_grass.jpg), [snow seam](../screenshots/263-a-shore-worth-walking-along/seam_snow.jpg), [night, rain and Low](../screenshots/263-a-shore-worth-walking-along/sand_conditions.jpg), [wading](../screenshots/263-a-shore-worth-walking-along/wading.jpg), [eight foam frames](../screenshots/263-a-shore-worth-walking-along/foam_frames.jpg), [grass, diagonal and rock at dusk](../screenshots/263-a-shore-worth-walking-along/dusk.jpg).

## Water

A body, a boat and the light stand on the water in whole art pixels. All of it is cosmetic. Code is in `desktop/Carbon.Desktop.Rendering/Water` and `World/Boats`.

- **A body** keeps its own picture: what lies under the water line is cut there and tinted toward the water's colour, more the deeper it is (alpha 110 to 190). Nothing outside the body is tinted. The line itself is one art pixel high, two cells wider than the body on each side, with one gap that wanders.
- **Rings** are broken 2:1 ellipses, one every 0.9 s moving and 2.4 s at rest, two at most.
- **A diver** is tinted all over, never framed, and lets out a few small bubbles. Under a diver, faint clusters of light drift on the sea bed. Nothing is drawn over the screen for water.
- **The sky** leaves short stepped glints on open water. A full night moon lays one broken lane toward the upper left.
- **A boat** has a dark row and a broken foam row where its hull meets the water, following the hull in each facing, and a V of foam that opens 14 degrees to each side and leaves the middle calm. On ground that is not water neither is drawn.
- **Moonlight pools** lie only on open dry ground: not on water, under a close stand of trees or in a cave.

Under `ReduceMotion` rings, bubbles and glints stand still at half strength. Under `ReduceFlashes` there are no glints and no moon lane. `Low` keeps the water line and the tint only.

Captures, before above and after below: [swimming and wading](../screenshots/279-a-body-in-the-water/body.jpg), [diving](../screenshots/279-a-body-in-the-water/dive.jpg), [boats](../screenshots/279-a-body-in-the-water/boats.jpg), [the moon on the sea](../screenshots/279-a-body-in-the-water/moon.jpg), [a bite](../screenshots/279-a-body-in-the-water/bite.jpg).

## The smithy's stage

The forge and repair windows show one small place: a dark back wall, one warm light from the hearth on the left, an anvil on a stump and the item lying on it, all on one grid of 2 px cells. The hammer has a few fixed poses and hangs a moment before it falls; on the hit the item dips a cell and the stage shakes a cell. An outcome is read from what happens to the item itself: heat that fills its shape, a ring and a new sheen, one grey puff, a jagged crack, pieces cut from its own picture. `ReduceMotion` keeps the hammer's poses and takes away the shake, the rise, the sparks and the flight of pieces; `ReduceFlashes` halves the forge light and drops the burst; Low throws at most eight sparks a blow, with no burst, rain or flicker. Code is in `desktop/Carbon.Desktop.Rendering/Effects/Forge`. Captures, before above and after below: success ([English](../screenshots/243-the-anvil-is-worth-watching/en_forge_success.jpg), [Vietnamese](../screenshots/243-the-anvil-is-worth-watching/vi_forge_success.jpg)); the outcomes frame by frame: [charge and success](../screenshots/243-the-anvil-is-worth-watching/strip_charge_success.jpg), [the failures](../screenshots/243-the-anvil-is-worth-watching/strip_nochange_downgrade_broken.jpg), [repair](../screenshots/243-the-anvil-is-worth-watching/strip_repair.jpg).

## The balloon and the flight

One painter (`BalloonPainter`) draws the airship balloon in cells, moored and in flight; only the size of a cell differs. A moored cell is the whole number of art pixels nearest 1.55 world units: whole pixels let its envelope stand between 57 and 96 world units across at any window size and zoom ([720p beside 900p](../screenshots/a-balloon-worth-boarding/dock_sizes.jpg)). Its burner is the one light; while it burns, the lower envelope and the ropes are brighter, in two steps toward the mouth.

The flight between worlds (`desktop/Carbon.Desktop.Rendering/World/Flight/`) is a film in cells of the window's grid. `FlightTimeline` alone says when and how far, in small values (`FlightMoment`); where a thing stands is a pure function (`FlightBankDrift`, `LandPlacement`, `VesselSwing`, `CelestialPath`, `FlockPath`, `WindPath`) and a class named after the thing paints it. Still pictures are painted once, one a frame, behind the closed bank of clouds. Look at `balloon.png` and the `flight_*.png` pages from `tools/screenshots/filmstrip.sh` before changing one.

- **One sky.** The moon (`MoonDisc`, with its phase) and the three star sizes (`StarCells`) are the title's too; the banks come from `CloudBankShapes` and the birds from `BirdFlight` and `BirdPainter`.
- **The clock places the lights.** The sun rises on one side, stands high at noon and sets on the other, wider and warmer near the horizon; the moon does the same through the night. Stars and twinkles belong to the night, and rain hides all of them.
- **Depth.** Three layers of banks, each at its own speed, all going one way with the birds; the far layer takes the colour of the sky. One or two small islands hang in the far layer. The land grows from 1.0 to at most 1.35 on the way down, about the column under the basket, and shrinks on the way up. No bank covers the hero for more than a moment.
- **The vessel** swings as one body, its ropes sagging and its sandbags and lanterns a step behind. While the burner burns the flame is taller and lights the envelope, the ropes and the passenger's face. The passenger leans on the rail toward the side the land or island comes from. Before the closing sweep the balloon slows and settles by one cell.
- **Wind** is a few short lines when it does not rain.
- **Settings.** Reduce motion keeps still pictures and the fading bank; reduce flashes keeps the burner steady; low moves the middle and near banks as one and drops the far islands, birds, wind and the land's growth.
- **Moored at night** the burner throws a soft warm pool that breathes and does not turn the grass lime.

Before on the left, after on the right: [down by day](../screenshots/295-a-flight-among-clouds/down_day.png), [up by day](../screenshots/295-a-flight-among-clouds/up_day.png), [night, down](../screenshots/295-a-flight-among-clouds/down_night.png) and [up](../screenshots/295-a-flight-among-clouds/up_night.png), [dusk](../screenshots/295-a-flight-among-clouds/down_dusk.png), [rain](../screenshots/295-a-flight-among-clouds/up_rain.png), [moored at night](../screenshots/295-a-flight-among-clouds/moored_night.png) and [at the hub](../screenshots/295-a-flight-among-clouds/moored_hub_night.png), [the title, whose sky the flight shares](../screenshots/295-a-flight-among-clouds/title.png).

## The air of a land

What drifts over a land lives in the world, not on the lens: `BiomeParticles` places each mote from a hash of its 160-unit square and the time, so it keeps its path while the camera moves. A mote is one art pixel (four in ten), two (four in ten) or three, and never larger, and stands out against the ground of its land: snow is white, its far flakes one cell; a spore carries a faint darker cell under it. Snow falls with a shade cell under it, ash and embers rise from the ashland, spores hang over swamp and jungle, petals and leaves tumble, and over sand the wind runs low streaks (`SandStreaks`): runs of 3 to 9 cells in one row, broken once. Birds (`AmbientLife`, `LandBirdPainter`) cross plains, beach and savanna in groups of 3 to 5, one group a minute, with their shadows on the ground; there are none at night, under water or in a cave. `ReduceMotion` halves the count and the speed and removes the birds; `ReduceFlashes` holds the light of an ember still.

Under a crown lie three steps of shade in `#121628` with an uneven edge and three small holes of light (`CanopyShade`, `CrownShadeShape`), never a star; Low draws one step. A rift torch lays a broad pale pool (`#DCE8DC`, radius 360 at 0.85), so a room keeps dark corners, not a dark middle.

A prop may have more than one body: `groundVariants` beside `groundShapes`, picked by the hash of the prop (the boulder is flat, tall or split).

## What the weather leaves

The land remembers rain and snow and gives them back slowly. All of it is cosmetic, lives on the client and follows one memory per world (`desktop/Carbon.Desktop.Rendering/World/Weathering`). It keeps to the [rules](#rules): square art pixels on the world's one grid, no smooth circle or thin line on the ground, light from the upper left, shade by hue in at most three values, clusters with calm ground between them, and every mark under shades, markers, danger zones and figures.

- **The clock.** Ordinary rain wets the ground in 40 s, stands puddles after 30 s and fills them in 150 s, and covers a snow land in 240 s; a storm is faster in proportion. A dry day takes the wet in 120 s, the puddles in 240 s and settles the snow in 300 s; night is half as fast. A player who joins in rain finds the land of 90 s of it.
- **Wet ground** is the ground multiplied toward `#BCC6DB` before its brightness steps, so it stays three values. Sand darkens as much and dries in half the time. Floors under a roof and open water stay as they are. Roofs take the same tone.
- **Puddles** lie only on open level land, one at most in each 4 × 4 tiles, about half of them, more in the swamp, none in snow, desert, beach or ashland. Each is three flat ovals of its own shape with an uneven edge, in the sky's tint turned to water, with a lighter upper band, a dark bank above, a lit lip below and two light runs that sway; on grass two tufts stand over the edge. After dark a puddle gives back a warm run toward the nearest warm light that reaches it, else two pale runs of the moon. It fills from its deepest cell and dries back the same way. A drop in it makes a ring no wider than five cells, cut at the edge.
- **Drips** leave a front eave every 1.5 tiles and each crown, 0.9 to 1.6 s apart in rain, then ever more seldom: crowns stop after 45 s, eaves after 90 s. At most 24.
- **Fresh snow** pales the whole of a snow land into one calm sheet (`#BAC9E0`) and grows soft drifts of `#EEF4FC` on it, with a half tone between the two. A dark translucent shade on the ground, a joint of paving above all, turns into a pale blue groove. Its cells are 1.5 units fixed to the world, so nothing moves with the zoom. Rocks, stumps, bushes and crowns get one or two rows along their upper edge, deeper on the left. A snow pine wears its own.
- **Prints** are a dent of 2 × 2 cells with a lit edge under it, every 14 units, left and right in turn, filled in 25 s (8 s while it snows): a darker blue than the snow they lie in, so that a track reads at a glance.
- **Breath and steam** are a few faint cells: a puff at each mouth in the cold every 2.6 to 3.8 s, and broken rows rising from puddles while the sun is new on wet ground.

`Low` keeps the wet tone, still puddles and fresh snow. `ReduceMotion` holds the water still, drops the drips and lets breath and steam fade where they are.

Captures at 1280x720: a village after rain, [before](../screenshots/304-rain-leaves-its-mark/wet_village_before.jpg) and [after](../screenshots/304-rain-leaves-its-mark/wet_village_after.jpg); at night, [before](../screenshots/304-rain-leaves-its-mark/wet_village_night_before.jpg) and [after](../screenshots/304-rain-leaves-its-mark/wet_village_night_after.jpg); plains in rain, [before](../screenshots/304-rain-leaves-its-mark/wet_plains_before.jpg) and [after](../screenshots/304-rain-leaves-its-mark/wet_plains_after.jpg); a puddle beside a lamp by day, [before](../screenshots/304-rain-leaves-its-mark/lamp_day_before.jpg) and [after](../screenshots/304-rain-leaves-its-mark/lamp_day_after.jpg); by night, [before](../screenshots/304-rain-leaves-its-mark/lamp_night_before.jpg) and [after](../screenshots/304-rain-leaves-its-mark/lamp_night_after.jpg); a track in the snow, [before](../screenshots/304-rain-leaves-its-mark/snow_track_before.jpg) and [after](../screenshots/304-rain-leaves-its-mark/snow_track_after.jpg). Fresh snow [before](../screenshots/304-rain-leaves-its-mark/snow_before.jpg), then after [60 s](../screenshots/304-rain-leaves-its-mark/snow_60s_after.jpg), [150 s](../screenshots/304-rain-leaves-its-mark/snow_150s_after.jpg) and [240 s](../screenshots/304-rain-leaves-its-mark/snow_240s_after.jpg).

## The sky under a town

`desktop/Carbon.Desktop.Rendering/World/Sky/` paints what surrounds Skyhaven in cells: an air colour by hour and weather, the land far below in muted tones, stars with a pin of light, three layers of cloud banks, birds, the rock hanging under every edge and the falls; petals, motes and fireflies go over the figures. It shows only where the tile is open sky with no floor on it. The island is shaped on the art pixel of the resting zoom. `TownSky` sets the order, one class draws each thing, and what hangs from the island is found once a chunk (`SkyAtlas`), never from the view. Low draws one layer of clouds and no birds, petals or bow. Before above and after below: [edge by day](../screenshots/a-sky-worth-looking-down-into/sky_edge_day.jpg), [dusk](../screenshots/a-sky-worth-looking-down-into/sky_edge_dusk.jpg), [night](../screenshots/a-sky-worth-looking-down-into/sky_edge_night.jpg), [falls](../screenshots/a-sky-worth-looking-down-into/sky_falls_day.jpg), [snow](../screenshots/a-sky-worth-looking-down-into/sky_snow_edge.jpg), [a bridge](../screenshots/a-sky-worth-looking-down-into/sky_bridge.jpg); [twelve pictures over six seconds](../screenshots/a-sky-worth-looking-down-into/film.jpg).

## A cast

A line in the water is read from across the screen, moment by moment ([fishing](../fishing.md#what-one-sees)). The code is in `desktop/Carbon.Desktop.Rendering/World/Fishing`.

- **One story, many painters.** `CastStory` turns the server's phase and its age into a moment; the pose, float, line, water, shadow and catch read that moment and keep no clock of their own. Sounds follow the server's phase and take their delays from `CastStory`.
- **A picture of the client's own is never a sign.** A nibble has no sound and no mark, and is smaller than a bite in every way.
- **Loud only once.** The bite is the one moment with a mark over it; every other one stays on the water.
- **The rod keeps clear.** It crosses the face in no direction, resting or cast, and its line starts at its drawn end, bent or straight.
- **The catch is the fish's picture**, held above the head large enough to tell the species, with its name; rarity is said by the word and a 3 px bar, never by colour alone.
- A cast is at most 700 vertices besides the figure, the rod and the plate, adds no draw call and allocates nothing in a frame; its line is one quad for each straight run of cells.

Captures, before on the left and after on the right: [waiting](../screenshots/294-a-line-in-the-water/wait.jpg), [a bite](../screenshots/294-a-line-in-the-water/bite.jpg), [a catch](../screenshots/294-a-line-in-the-water/catch.jpg), [a rod at rest](../screenshots/294-a-line-in-the-water/rest.jpg). The new moments: [a nibble, a lift, a bare hook and a snapped line](../screenshots/294-a-line-in-the-water/new.jpg). Film pages, every moment in four directions: [before](../screenshots/294-a-line-in-the-water/film_before.jpg), [after](../screenshots/294-a-line-in-the-water/film.jpg), [ends, rarities and Low](../screenshots/294-a-line-in-the-water/film_ends.jpg).

## Nothing on the hero

The player's whole figure, the badge or cast arc over them, the head of their target and the mast and sail of their boat are kept clear (`OverlayReserve`) by plates and loot names alike, and in a fight the player's own name leaves. A heap on the player's figure is named below their feet. A heap's names stack, at most four and then `+n`, in their rarity's colour. Numbers that start together on one target stand in a column, each a line over the last; damage the player takes stands beside their head, never over it. A prompt goes under the thing it names, or over it when that would cover the player, their name or the thing's, in canvas units at every UI scale. Who says what and where it goes is in [combat-animation.md §3.9](combat-animation.md#39-combat-numbers-and-plates). Before above, after below: [heap](../screenshots/317-names-over-the-heads/heap_at_feet.jpg), [crowd](../screenshots/317-names-over-the-heads/name_crowd.jpg), [party fight](../screenshots/317-names-over-the-heads/party_fight.jpg), [numbers](../screenshots/317-names-over-the-heads/ticks_two.jpg), [village](../screenshots/317-names-over-the-heads/village_meeting.jpg), [loot at night](../screenshots/317-names-over-the-heads/loot_row_night.jpg). A tree crown or a balloon drawn over the player's figure, and a trunk in front of their feet, fade to about a third, a crown's blobs a little further (`HeroSight`). Before left, after right: [boat](../screenshots/277-nothing-stands-on-the-hero/boat_up.jpg), [cast](../screenshots/277-nothing-stands-on-the-hero/cast_badge.jpg), [crown](../screenshots/277-nothing-stands-on-the-hero/crown_over_hero.jpg), [numbers](../screenshots/277-nothing-stands-on-the-hero/ticks_two.jpg), [prompts](../screenshots/277-nothing-stands-on-the-hero/prompt_over.jpg), loot by [day](../screenshots/277-nothing-stands-on-the-hero/loot_row.jpg) and [night](../screenshots/277-nothing-stands-on-the-hero/loot_row_night.jpg), [boat facing south](../screenshots/277-nothing-stands-on-the-hero/boat_down.jpg).

## Captures

The first screens on these rules, before above and after below, at 1280x720: [title](../screenshots/one-skin/en_menu_start_out.jpg), [title, Vietnamese](../screenshots/one-skin/vi_menu_start_in.jpg), [server list](../screenshots/one-skin/en_menu_server.jpg), [inventory](../screenshots/one-skin/vi_inventory_open.jpg), [trade](../screenshots/one-skin/vi_trade_merchant.jpg), [quest book](../screenshots/one-skin/vi_quest_book.jpg), social guild ([English](../screenshots/one-skin/en_social_guild.jpg), [Vietnamese](../screenshots/one-skin/vi_social_guild.jpg)), options ([English](../screenshots/one-skin/en_settings_options.jpg), [Vietnamese](../screenshots/one-skin/vi_settings_options.jpg)).

## Titles

A language's titles come from one face. Titles (`fonts.display`) and rare names (`fonts.arcane`) are Cinzel and Uncial Antiqua in English and Playfair Display SC Bold in Vietnamese, because neither English face draws every Vietnamese letter. The game's name is Cinzel in every language (`wordmark` in `locales.ini`). `LocalizationTests` fails when a letter of a language is missing from the first face of a stack.

## Villagers

A keeper is read from the outline before the colour: the merchant's belly and feathered hat, the wanderer's pack, the ore broker's helmet lamp and pick, the pointed hood, the two-tipped cap. Each rig carries its trade in its hands and works at it inside one idle loop, borrows the merchant's stroll, wears a lamp at the belt at every hour, turns to a player within talking reach, exchanges a look with a standing neighbour now and then, and otherwise faces south (`VillagerAttention`). Between its rare steps it rests 5 to 12 seconds, and a step never turns its eyes. Look at `villagers.png` from `tools/screenshots/filmstrip.sh` before changing one: its last rows show every villager in solid black. Pairs from the first pass, before above and after below: [village](../screenshots/villagers-by-trade/village.jpg), [hub](../screenshots/villagers-by-trade/hub.jpg), [night](../screenshots/villagers-by-trade/night.jpg), [trades](../screenshots/villagers-by-trade/trades.jpg).
