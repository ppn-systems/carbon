# 304 — Rain leaves its mark

> **Type:** feat
> **Scope:** desktop, graphics (the baked vertex only)
> **Depends on:** 278, 279, 285, 293 (both parts), 299
> **ADR:** none (no new pass; ADR-026, ADR-051, ADR-091 and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Weathering/**` (new)
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/{WorldSky,SkyFrame,SkyReport,Precipitation,RainSplashes,GroundSky,BiomeParticles}.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/{TerrainShader,ChunkGeometryBaker,RoofSnow,RoofSnowPainter}.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/{Roofs,Shores,Seams,Cliffs}/**` (roofs: how much snow lies and how wet they are; the others: the mark they bake)
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StructureTileBaker.cs` (the mark of what is under a roof)
> - `desktop/Carbon.Desktop.VectorArt/Rendering/VectorPropRenderer.cs` (the upper edge of a prop as drawn)
> - `graphics/Carbon.Graphics.Batching/Procedural/{GroundVertex,ChunkMeshBuilder}.cs`
> - `desktop/Carbon.Desktop.Abstractions/Configuration/DesktopOptions.cs` (one capture word)
> - Caller edits only: `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs`, `World/GroundPass.cs`, `World/Actors/WorldActorRenderer.cs`, and the class that sets the terrain shader's uniforms (299 may have moved it out of `ChunkTerrainRenderer`)
> - `tests/desktop/**`, `tests/graphics/**`
> - `tools/screenshots/scenarios.txt`, `tools/screenshots/README.md`
> - `docs/art/look.md`, `docs/art/graphics-quality.md`, `docs/performance.md`, `docs/screenshots/**`

## Context

It rains for ten minutes and the land does not notice. `RainField` and `SnowField` fall, `RainSplashes` jump off the ground for 0.2 s, `SkyLightRule` dims the light; when the rain ends, the next frame's ground is the ground of a dry week. In `FrozenTundra` and `AlpinePeaks` the same rain falls as snow (`Precipitation.IsSnowBiome`) on a ground that is as white after it as before, and nobody leaves a print.

What the code gives, read on master 72d1d054:

- **The client knows the present weather only.** `WorldEnvironmentSync` carries the weather, the intensity (0.7 rain, 1.0 storm) and the tick at which the message was made, not the tick the weather began. The schedule comes from a secret key and is meant not to be guessed (ADR-091 D2, ADR-026), and `weather.json` with its period of 600 s stays on the server. Past weather cannot be computed; a late joiner has the present.
- **One sky for the whole Overworld.** Rain or snow is a question of the land. Skyhaven and caves are always clear unless somebody types `/weather`. Travel keeps the same `WorldSceneRenderer` and `WorldSky`; another server gets new ones.
- **The ground is one mesh per chunk** drawn by `TerrainShader`. `GroundVertex` has 16 bytes; its `Mark` says land (-1), open water (-2), drawn as baked (0) or bends in the wind (above 0). Decals, floors, walls and furniture are 0, inside a house and outside alike, so the mark cannot yet say what the sky reaches. A uniform changes every frame without a bake and without a draw call.
- **Roofs, props and crowns are drawn each frame** into the one geometry batch of the scene; snow on roofs is a yes or no (`HousesInView.IsSnowed`). At the resting zoom a 1280x720 window shows about 20 x 12 tiles, 1920x1080 about 31 x 17.
- **"Does snow lie on this land" stands twice** with the same two biomes: `Precipitation.IsSnowBiome` and `RoofSnow.LiesOn`.
- `CARBON_WEATHER` knows `rain` and `clear`, and a capture is taken some seconds after the start: no picture can show the time after a rain.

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
10. BUDGET. Zero allocations per frame, no new full-screen pass, no new draw call per frame; a frame is counted in draw calls, vertices and bytes. Low draws static shapes only. Only cosmetic, no wire change.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes, times and colours are where to start from: change one when the picture is better for it, and say so.

- **D1, a memory of the weather.** `GroundWeather` (new) holds three values from 0 to 1: how wet the ground is, how full the puddles are, how much fresh snow lies. It is stepped with seconds, rain and daylight, knows no graphics, and one large step gives what many small ones give. In rain of 0.7 the ground is wet in 40 s, puddles stand after 30 s and are full after 150 s, snow is full after 240 s; a storm is faster in proportion. By day the ground dries in 120 s, puddles in 240 s, fresh snow settles in 300 s; at night all take twice as long. It runs on real frame time, not on the hour of the day.
- **D2, a late joiner.** The first word about the sky decides: if it rains, the ground is as after 90 s of that rain; if it is clear, dry. The first word is the first message of the server about the world the hero stands in (or a forced weather). It is not what `SkyReport` says before that message: there the sky of the world just left goes on, and the clear sky of Skyhaven would make a rainy Overworld dry. A lost connection changes nothing. Each kind of world has its own memory; those the hero is not in go on under a clear sky, so a short visit to a cave does not dry the land outside. No message, no guess at the schedule.
- **D3, the baker says what the sky does to a place, the frame says how much.** Baked once per vertex: rain wets it, snow covers it, or the sky does not reach it (under a roof, open water, cliff faces and wall fronts for snow). The vertex stays 16 bytes. Wetness and fresh snow are uniforms of `TerrainShader`; a change of weather never bakes a chunk. A roof built or torn down bakes its chunk today already, and with it the new answer. A fingerprint test that holds marks may take new marks; positions and colours of the vertices stay.
- **D4, wet ground** is multiplied toward `#BCC6DB` (about a quarter darker, hue to blue-violet), before the brightness steps, together with the decals, paving and furniture that lie on it. Sand soaks: it darkens as much and dries in half the time. A roof under rain takes the same tone from the same function. Dry ground is the picture of today, bit for bit.
- **D5, puddles** are quads in the scene's batch, not baked, drawn after the ripples and waterfalls and before `SkyShadows`, so that every shade falls on them; the prints of D10 lie there too. The splashes and the rings of D7 stay where the splashes are drawn today. A world grid of 4 x 4 tiles gives each square at most one, from its hash, on about half of them: 1 to 3 tiles wide, flat (height 0.42 of width), two overlapping ovals with an uneven edge. It lies only where its whole box is open, level land without roof, structure other than paving, solid tile or water; none in snow lands, desert, beach and ashland, twice as many in the swamp. A puddle fills from its deepest cell outward and dries back the same way: a cell once wet stays wet until the level falls. The places are asked once per square and again when the buildings change; the rows of cells are kept until the level moves by a sixteenth.
- **D6, what a puddle shows.** `AmbientAnimator.SkyTint` of the hour, half mixed with the wet ground; one dark row under its upper edge (the bank mirrored), and one or two runs of 2 to 5 lighter cells that drift with the wind like a cloud. At night the light map does the rest; no lights of its own, no mirrored figures.
- **D7, drops.** `RainSplashes` asks what lies at the place of a drop: roof, open water, puddle or ground. In a puddle it draws a ring of at most 5 cells in width, cut at the edge of the puddle.
- **D8, drips.** From the front eave of a house one place in 1.5 tiles, from a crown in view one place: a drop of 1 x 2 cells falls to the ground in 0.35 s and ends in the splash of D7. During rain each place drips every 0.9 to 1.6 s; after it the pauses grow, crowns stop after 45 s and eaves after 90 s. None in snow lands, none from a roof that is faded for the hero, at most 24 places a view.
- **D9, fresh snow.** In snow lands the shader lays it over ground, decals, paving and the top of furniture: cells of `#EEF4FC` in clumps that grow together, from a noise fixed to the world grid, up to 85 % of the ground. Rocks, stumps, bushes and crowns get one or two rows of the same colour along the upper edge of their drawn shape, left side deeper, at most 6 quads each, found once per drawing and kept by an instance (`ClientStaticStateTests` allows no static cache); `SnowPine`, which is painted white, gets none. On roofs the bare runs at eaves and gables close. Without fresh snow all of it looks as today.
- **D10, prints.** A player on foot in a snow land leaves a print of 2 x 1 cells in `#AEBBDA` with a lit lower edge every 14 units, left and right in turn. A print fills in 25 s, in 8 s while it snows. One fixed ring of 96 for all players in view, nearest first; none when riding, jumping, wading, aboard or under a roof; a jump of more than 48 units between two frames leaves no line.
- **D11, breath and steam.** In snow lands the mouth of each player and villager in the open lets out a puff of 3 to 5 cells every 2.6 to 3.8 s (each at their own moment), alpha 90 at most, gone in 0.9 s, 12 a view, none for the fallen. When the sun (07:00 to 17:00) returns to wet ground, at most 8 wisps rise from puddles for the first 90 s: broken rows of cells, alpha 40 at most, 3 s each, drifting with `WindField`.
- **D12, presets.** Low: tone, still puddles, fresh snow; no rings, drips, prints, breath or steam. Reduce Motion: nothing drifts in a puddle, no drips, breath and steam only fade where they are. Reduce Flashes changes nothing.
- **D13, one question, one place.** `RoofSnow` goes; roofs, precipitation, particles and D9 ask the same rule. Tables that choose between more than two looks by biome stay as they are, and so does `CrystalRaster`, which asks about the look of a stone.
- **D14, one class, one thing**: the memory, the place of a puddle, its shape, its painter, the drips' timetable, the prints, the breath, the steam. When and where are pure functions of time, place and memory; painters only draw. `WorldSceneRenderer` gets one new field and calls, no rules.
- **D15, budget**, at 1920x1080 in the heaviest scene: 1,200 quads more than today (7,200 vertices as `[FrameStats]` counts them), no draw call of its own, 0 bytes; on dry ground 0 quads. The batch flushes at 32,768 vertices: if a heavy scene fills it once more, that one call is allowed and the pull request names the scene. The numbers of `frame-budgets.json` do not change.

## Tasks

1. On the base: captures of today, the bake time and vertices per chunk that `[Terrain]` prints, and three alternating runs of `rain`, `day` and `village` from `graphics_perf.txt` as `docs/performance.md` says. Then the tests, red first where they name a fault:
   - Rain_wets_the_ground_and_the_sun_dries_it
   - One_long_step_equals_many_short_ones
   - A_late_joiner_in_rain_finds_wet_ground_and_in_the_clear_dry_ground
   - A_visit_to_a_cave_does_not_forget_the_rain
   - A_change_of_weather_bakes_no_chunk
   - Dry_ground_is_drawn_as_before
   - The_floor_under_a_roof_stays_dry
   - A_puddle_lies_on_open_level_land_only
   - A_drying_puddle_never_gains_a_cell
   - A_drop_in_a_puddle_makes_a_ring_inside_it
   - Eaves_drip_after_the_rain_and_then_stop
   - Prints_fill_faster_in_snowfall_and_a_teleport_leaves_none
   - The_marks_of_the_weather_stay_in_their_budget_and_allocate_nothing
2. The capture word: `CARBON_WEATHER_PAST=<seconds of rain>,<seconds since>` sets the memory before the first frame, through `DesktopOptions`; a line in the table of the README.
3. D1, D2 and D13, then the ground (D3, D4), then D5 to D7, D8, D9, D10 and D11, one per commit, each with the old code deleted in it. Take captures often, look at them at full size, and go on until they are beautiful, not only correct.
4. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, `GRAPHICS_QUALITY=high` (without it a capture runs on Low). New ones stand beside the group "fire, rain and snow" in `scenarios.txt`, never at its end, names of at most 18 letters:
   - rain_village, rain_tundra, rain_lake, sh_sand_rain, farm_field_rain, village_snow, lush_plains (the last two must not change)
   - wet_plains (new: LushPlains, 11:00, rain, past 200,0) and wet_plains_after (clear, past 200,40)
   - wet_village (new: RiverVillage, 11:00, clear, past 200,20) and wet_village_dusk (18:30), wet_village_night (22:00)
   - wet_drying (new: LushPlains, 11:00, clear, past 200,150), wet_low (wet_plains_after on Low)
   - snow_fresh (new: SnowVillage, 11:00, rain, past 240,0) and snow_fresh_night
   - snow_prints (new: FrozenTundra, 11:00, clear, `CARBON_AUTO_WALK=1,0`, eight frames)
   - wet_film (new: wet_village with sixteen frames: drips, steam and a puddle's drift)
5. The rules in `look.md` (a section "What the weather leaves") and `graphics-quality.md`; the measured rows in `performance.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. At most seven parameters per constructor; a record that only carries the values of a frame (`SkyFrame`) is not meant by this. The soil of farm plots keeps its own two looks, dry and watered: rain does not water a field.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation unless a test needs it.
- Cells of the 1.5 unit art grid, fixed to the world: nothing crawls when the camera moves or the zoom eases. A noise the shader and C# both need stands beside `TerrainShader.DitherCell`, with a test far from the spawn as that one has.
- Nothing on the wire, in the simulation, in a stored form or on the server; no new package, project or render pass. Sprinklers, crops and fishing go on by the server's word, not by what the ground shows.
- The marks lie under every shadow, marker, danger zone and figure, and hide none of them.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] A count of bakes over dry, rain, dry again on a still view is the same as without rain; a baked vertex has 16 bytes; bake time and vertices per chunk are within the spread of the base.
- [ ] The whole-frame allocation test, whose still world rains already, also runs dry, after rain and in snow: 0 bytes, no more draw calls than its ceiling of today (6).
- [ ] Reduce Motion and Low do what D12 says, each with a test or a capture.
- [ ] The pull request shows the pictures of task 4 and the frame figures (draws, vertices, bytes, `cpu_ms` p50) of base and branch, three runs each, inside D15.
- [ ] `git grep -n "RoofSnow.LiesOn" -- desktop tests` finds nothing. No new type has more than 200 lines.
- [ ] No existing assertion got weaker. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- How rain and snow fall, thunder, light and sounds of the weather; the picture of the land seen from a flight
- Snow or frost in lands that have none, ice, floods, mud that slows, prints outside snow, hoof prints
- Mirrored figures or lamps in puddles; open water, shores and wading (263, 279)
- The drawing of roofs (278, 285) and when chunks are baked (299)
- Faults you find: list them in the pull request, do not repair them
