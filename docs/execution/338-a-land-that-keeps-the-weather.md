# 338 — A land that keeps the weather

> **Type:** feat
> **Scope:** desktop, graphics (one method of the chunk mesh), resources (three drawings)
> **Depends on:** 322, 326 part 2 (it gives the sky a view of its own), 327 pull request 2 (`SnowLand`, `graphics-quality.md`), 333 (fires, motes, the chunk baker, the frame's clocks). It waits for neither 317 nor 324; 325 comes before it through 333
> **ADR:** none (no wire, pass, layer or store changes; ADR-026, ADR-043, ADR-051, ADR-091 and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Weathering/**`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/{WindField,FallingLeaves,RainField,BiomeParticles,BiomeParticleField,OverheadSky,SkyFrame,WorldSky}.cs`, new files for the wind beside them
> - `desktop/Carbon.Desktop.Rendering/World/Passes/{FrameClocks,FrameComposer,WorldFrame,CanopyPass,TerrainMeshPass,GroundEffectsPass}.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/{TerrainShader,TerrainPass,ChunkTerrainRenderer,ChunkGeometryBaker}.cs`, `World/Terrain/Roofs/{ChimneyPainter,RectRoofPainter,RoofRenderer}.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/{StationFires,PixelFlame,FireScene,StructureTileBaker}.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Arenas/{FlagCloth,WarFlagPainter,WarFlagPresenter}.cs`, `World/Actors/ActorAnimationTracker.cs`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/CvgShapeDto.cs`, `CompiledVectorShape.cs`, the class of `Compilation/` that fills it, and the one that stamps shapes into a chunk (`Rendering/VectorMeshBaker.cs`, or what 322 made of it)
> - `graphics/Carbon.Graphics.Batching/Procedural/{ChunkMeshBuilder,GroundVertex}.cs`
> - `resources/art/structures/{market_stall,banner,guard_post}.cvg.json` (one word per shape of cloth, no new shape), `resources/art/README.md` (that word)
> - `desktop/Carbon.Desktop.Networking/Replication/EnvironmentSession.cs` and the view of the sky of 326 part 2 (one member, D1)
> - Caller edits only: whoever hands a time to `WindField` today (`World/{Props,Farming,Boats,Flight,Sky}/**`), `World/{WorldSceneRenderer,AirshipBalloonRenderer}.cs`, `World/Actors/{LocalActorPresenter,RemoteActorPresenter}.cs`, `desktop/Carbon.Desktop.Networking/Session/MultiplayerSession.cs`, `desktop/Carbon.Desktop/Menu/Backdrop/CampFigures.cs`, `tools/screenshots/Carbon.ScreenshotTool/Sheets/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/graphics/**`
> - `tools/screenshots/scenarios.txt`, `docs/art/{look,graphics-quality}.md`, `docs/technical/performance.md`, `docs/screenshots/338-a-land-that-keeps-the-weather/**`

## Context

Prompt 304 gave the land a memory of the weather: `GroundWeather` holds how wet the ground is, how full the puddles, how deep the fresh snow; `TerrainShader` darkens and whitens baked ground by a uniform; puddles have rings and gleams at night; snow lies on roofs, rocks and crowns; players leave prints in snow. Section "What the weather leaves" of `docs/art/look.md` describes it. **Do not build any of that again.** What is still missing, read on master 8782eb21e and in the pictures of `docs/screenshots/304-rain-leaves-its-mark/`:

- **Every client has a wind of its own.** `WindField` says of itself "identical on every client". But `FrameClocks.Time` and `DayClock.AnimationTime`, which it is asked with, both start at 0 when the client opens the world. Two players side by side see one tree lean in two directions. They are also two clocks: rain and motes use the second, leaves and grass the first.
- **The gust passes over the meadow unseen.** A crown, a bush, a crop and a flame follow `WindField.Gust`. The grass, reeds and flowers in the chunk mesh have a formula of their own in `TerrainShader` with strength and flutter, without the gust.
- **Smoke and cloth know no wind.** `ChimneyPainter` pushes every puff 7 units to the right and draws it at fractional places. `PixelFlame.DrawSmoke` sways on a sine. `FlagCloth` takes the strength and no gust. A cape's spring knows only the walk (`SecondaryMotion.Target`), so a cape in a storm hangs like a board. The awning of a stall and a banner are baked and still. A flame leans in a closed house too.
- **Wet ground is dark and does not shine.** `wet_village_after.jpg`: the paving after rain looks like paving in shade.
- **A puddle knows only warm light.** `PuddleGleam.TryFindLamp` takes a light when red is above blue and draws it in one fixed colour. The blue of a waystone or a mushroom gives nothing.
- **Sand and mud keep no print**, and neither a mount nor a villager leaves one anywhere: `Walkers` takes only who stands in snow land, players on foot.
- **A print does not last as long as it says.** It is to fill in 25 s. At 180 units a second and one print every 14, a single walker fills the ring of 96 in 7.5 s, four walkers in 2 s, and wipe out each other's tracks.
- **Who arrives in rain finds too little.** `WeatherMemory` assumes 90 s of it: puddles at 0.6, snow at 0.38. A weather lasts 600 s (`weather.json`), so at a random moment of a rain the puddles are full in three of four cases and the snow in three of five. Who comes back from a cave to a land where it rained all along finds it half dry, because the lands one is not in dry under a clear sky.

`WorldEnvironmentSync` tells the present weather, not when it began; the schedule is secret (ADR-091 D2) and its period is a setting of the server. **In a clear sky the client therefore cannot know that it rained a minute ago**, and this prompt does not pretend it does (D7).

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

`docs/art/look.md` holds the ten rules of every look prompt; read it. The ones that decide here:

1. TWO LAYERS, NEVER MIXED. Shine, prints, smoke and cloth are square cells on the world's grid; nothing crawls when the camera moves or the zoom eases.
2. LIGHT COMES FROM THE UPPER LEFT, and shade goes by hue: at most three values per material. The shine is one of the three, not a fourth.
3. EMPTY SPACE IS CALM, DETAIL COMES IN CLUSTERS. A wet street has a few groups of bright runs, not a glitter everywhere.
4. MOTION HAS WEIGHT. One gust comes from the west, and grass, crown, awning, cape and smoke are seen to give way as it reaches each. That is the picture of this prompt.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes, times and colours are where to start from: change one when the picture is better for it, and say so.

- **D1, one wind, by the server's time.** The view of the sky gets one member: the server's time in seconds, or nothing while offline (`ServerClock.Time`; not the hour, which an operator can freeze). A small clock runs on frame time and follows it: a gap of more than a second (entry, journey) is jumped, a smaller one is closed at no more than a twentieth of the frame's time, never backwards. It wraps after an hour, and the waves of `WindField` get the nearest rates that make whole turns in an hour, so the wrap is not seen and a float stays exact. Each frame makes one value, the wind: time and strength. Everybody asks this value for the gust, the lean or the strength at a place; nobody passes a time to it any more (how long ago a puff left its place is an age, not a time), and the static methods that take one go. Other animations keep their clock.
- **D2, the meadow gets the gust.** The shader computes the same gust from the same numbers as the C# rule, which stand in one place, with a test that compares both far from the spawn, as `TerrainShader.SnowCell` has one. Never more than two art pixels, as now.
- **D3, what is light is carried.** One rule of the wind says how far something has been carried that left its place `n` seconds ago; `BiomeParticles` has the core of it today. Smoke of chimneys and pots, steam, breath, leaves and motes ask it. Puffs of a chimney are whole cells. A fire under a roof has no wind: neither flame nor smoke leans there.
- **D4, cloth hangs.** A shape of vector art may say that it `hangs`, as a blade of grass says `bend`: its upper line stays, its hem moves east with gust and strength by at most two art pixels, and what lies on the cloth (stripes, the sign of a banner) goes with it by its height. It is a mark on the baked vertex, like `bend`, and must hold for turned footprints too. The awning's valance, the banner and the cloth of the guard post say it; posts, goods and table cloths do not. Under a roof the mark is 0: indoors a banner hangs still. War flags take the gust of their place. A cape gets a push of at most 9 degrees through its spring, always to the east whichever way its wearer looks; none under a roof, in a cave or in water.
- **D5, wet stone shines.** Floors under the open sky (paving, decks) get a reach of their own in `SkyReach`, baked once like the others. Where the ground is more than a third wet, the shader lays groups of level runs on them, one cell high and 3 to 8 long, from the noise that places the snow: the ground's colour, a third of the way to the light tint of the sky, which comes as a uniform. At full wetness at most one cell in eight. As it dries the runs get shorter from both ends and are gone before the tone is. The joints lie over them. They stand still. The light map does the night: beside a lamp the street gleams, in the dark it does not. Grass, sand and earth only darken, as now. **No weather bakes a chunk**, now as before.
- **D6, a puddle holds the light that is there**: the nearest light that reaches it, in its own colour made paler, weaker with the distance, on the side of the puddle toward the lamp. The moon stays for puddles without one.
- **D7, who arrives, and who returns.** The first word about a land after entering it decides: if it rains, the ground is at least full (wet, puddles, snow); it does not lose what it had. If it is clear, the land is as the memory has it, and dry for one who was never there. Once the rain has filled the ground, which takes 240 s for snow, two players in it see the same; after a rain a newcomer sees dry ground, at most until the others' has dried. Say this in `look.md` in one sentence.
- **D8, prints in snow, sand and mud.** Beach and desert are sand; the swamp is mud. Each soil has its three colours, taken from its own ground, and its time: snow 25 s (8 s while it snows), sand 20 s, wet sand 40 s, mud 40 s; rain washes sand and mud smooth in 10 s. Players on foot, villagers, and riders: a hoof print is 3 x 2 cells every 20 units. Monsters leave none, nor does anyone who swims, wades, jumps, flies or is under a roof. The ring holds 320. One walker makes 13 prints a second, so four who go on fill it in 6 s: when it is full a print out of view goes first, then the one nearest its end. Four who cross the view leave about 190 in it, and those last their time. The soil of a walker is a rule of its own, and the breath keeps asking for snow land only.
- **D9, settings.** Reduce Motion: smoke, steam and leaves rise and fall without being carried; cloth, capes and plants keep their two pixels, as rule 8 of the look allows. Low: no shine, no prints, cloth and capes without wind, smoke straight. Reduce Flashes changes nothing.
- **D10, budget.** Wind and shine: no vertex, no draw call, no byte. Prints: the marks of the weather may add 1,800 quads at 1920x1080 in place of 1,200, reached only with four walkers in snow; without prints 1,200 stays the limit. A chunk has as many vertices as before, a vertex 16 bytes. The scenes of `frame-budgets.json` keep their numbers (10 bytes a frame).

## Tasks

1. On the base: the captures of task 4 that exist, and three runs of `graphics_perf.txt` as `docs/technical/performance.md` says. Then the tests, red first where they name a fault:
   - Two_clients_that_started_apart_see_one_wind
   - The_wind_does_not_jump_when_the_server_time_is_corrected_or_the_hour_wraps
   - A_blade_and_a_crown_at_one_place_feel_one_gust
   - Smoke_leans_with_the_wind_and_stands_straight_under_a_roof
   - The_hem_of_a_cloth_moves_and_its_upper_line_stays (upright and at each quarter turn)
   - A_banner_in_a_house_hangs_still
   - A_cape_is_blown_east_whichever_way_its_wearer_looks
   - Wet_paving_shines_and_grass_and_floors_under_a_roof_do_not
   - A_drying_street_never_gains_a_shining_cell
   - A_puddle_gives_back_the_colour_of_its_light
   - Who_returns_to_a_rainy_land_finds_it_wet
   - Sand_and_mud_keep_prints_and_grass_does_not
   - Four_walkers_who_cross_the_view_keep_their_prints_for_their_time
2. D1 first and alone, with the old signatures gone in the same commit. Then D2 and D3, D4, D5, D6, D7, D8, one per commit.
3. Look at the captures at full size after each commit and go on until they are beautiful, not only correct. For D1 to D4 look at films: a still picture proves no wind.
4. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, `GRAPHICS_QUALITY=high`; the new ones stand beside the `wet_*` group of `scenarios.txt`, names of at most 18 letters:
   - wet_village, wet_village_night, wet_plains, wet_drying, wet_low, snow_fresh, snow_prints, rain_village, desert_night, farm_wind, war_flags_near, village_night, lush_plains (day and dry: only the lean of plants may differ)
   - street_rain (new: RiverVillage, 11:00, rain, past 200,0), street_rain_night (22:00), street_drying (clear, past 200,70)
   - wind_village (new: the stall of RiverVillage, 11:00, clear, sixteen frames) and wind_village_rain (rain)
   - wind_meadow (new: LushPlains, 11:00, clear, sixteen frames: the gust crosses the view)
   - wind_cape (new: a hero whose chest piece has a cape, standing still, rain, sixteen frames)
   - prints_sand (new: DuneDesert, 11:00, clear, `CARBON_AUTO_WALK=1,0`), prints_beach_wet (BeachSand, clear, past 200,10), prints_mud (MistySwamp, clear), prints_ride (a horse in FrozenTundra)
   - puddle_waystone (new: a puddle within the light of a village waystone, 22:00, clear, past 200,20; if none lies there, stage the light in a test picture and say so)
5. `look.md`: the section "What the weather leaves" says what is now true (prints, shine, arrival) and gets a paragraph "One wind". `graphics-quality.md` and `performance.md` follow.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, finished prompts lie in `docs/archive/execution/`, and `docs/screenshots/` holds only a small set of pictures the documents show. Older pictures named here are read with `git show 90913d12d:<path>`. The pictures of this work are for the review: commit them under `docs/screenshots/<this prompt>/`, link them in the pull request by commit, and delete them again in the last commit, so that none stays on `master`. A picture that a document shows is replaced under its own name.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): the wind, its clock, the soil of a print, the life of a print and its painter are different things. When and where are pure functions of time, place and memory; painters only draw. A rule stands once. At most seven parameters per constructor. `WorldSceneRenderer` gets no rule.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation unless a test needs it.
- Nothing on the wire, in the simulation, in a stored form or on the server; no new package, project or render pass. The client neither computes nor guesses the schedule of the weather, and no number of `weather.json` enters it.
- Marks on the ground lie under every shadow, marker, danger zone and figure, and hide none of them.
- Fingerprint tests of baked geometry may take new marks; positions and colours of the vertices stay.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] No method of the wind takes a time from its caller (an age is not one), and no other class of `desktop/Carbon.Desktop.Rendering` computes a gust; the shader takes its numbers from the rule.
- [ ] The count of bakes over dry, rain and dry again on a still view is the same as without rain (`A_change_of_weather_bakes_no_chunk` or its successor).
- [ ] The whole-frame allocation tests hold dry, in rain, after rain and in snow: 0 bytes, no higher ceiling of draw calls, vertices inside D10; one case has four walkers in snow.
- [ ] Reduce Motion and Low do what D9 says, each with a test or a capture.
- [ ] The pull request shows the pictures of task 4 and the frame figures of base and branch, three runs each.
- [ ] No existing assertion got weaker; the ones D7 and D10 change (90 s of rain, 1,200 quads) are named. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A message that says when a weather began: it would close the gap of D7 and needs an ADR of its own
- How rain and snow fall, thunder, sounds of weather and wind, the wind of a flight (`World/Flight/Wind*`)
- Snow in lands that have none, ice, floods, mud that slows, prints of monsters, prints that others left before one came
- Mirrored figures in puddles, shine on roofs and on natural rock, the still water of caves (333), open water and shores
- Faults you find: list them in the pull request, do not repair them
