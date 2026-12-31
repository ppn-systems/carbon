# 333 — Dark places worth entering

> **Type:** feat
> **Scope:** desktop, resources, engine (one tile)
> **Depends on:** 318 (it edits the sound cues); 325; 326 part 1; 327 pull request 2 (it edits the audio table)
> **ADR:** none (ADR-041, ADR-051, ADR-068, ADR-076, ADR-111 and docs/art/look.md keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Underground/**` (new)
> - `desktop/Carbon.Desktop.Rendering/World/{RiftTorchRenderer,RiftPoolRenderer,CavePortalLights}.cs` (they move there or go)
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/{ChunkGeometryBaker,CliffBaker}.cs`, new files under `desktop/Carbon.Desktop.Rendering/World/Terrain/Underground/`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/{PixelFlame,FlameShape,FlameBlock,StationLight,StationLights,StationFires}.cs`, `desktop/Carbon.Desktop.Rendering/World/Actors/{MonsterRankLight,FiguresInView}.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/{SkyLightRule,SkyConditions,WorldSky,SceneSky,GroundSky,BiomeParticles,AmbientParticleKind,BiomeLook,LandAir}.cs`, `desktop/Carbon.Desktop.Rendering/World/Weathering/BiomeParticleField.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Props/{PropsInView,PropsPainter}.cs`, `desktop/Carbon.Desktop.VectorArt/{CompiledPropLight,CompiledPropArt,Compilation/PropArtCompiler,Dtos/CvgPointLightDto,Dtos/CvgPropBlueprintDto,Rendering/VectorPropRenderer}.cs` (the soul brazier: its flame, and a light for each variant)
> - `desktop/Carbon.Desktop.Rendering/PostProcessing/TimeOfDayGrading.cs`, `desktop/Carbon.Desktop.Rendering/World/WorldLightingPass.cs`
> - `engine/Carbon.Maps/Generators/TowerGenerator.cs` (the tile around an arena)
> - `resources/art/biomes/cavern.cvg.json`, `resources/art/props/{soul_brazier,stalagmite_spire,cobweb_cluster,bone_pile}.cvg.json`, `resources/art/structures/{cave_exit,crypt_chest}.cvg.json`
> - `desktop/Carbon.Desktop.Audio/{WorldSoundCues,AudioCueIds}.cs`, `resources/audio/audio.json`, `resources/audio/ATTRIBUTION.txt`, `resources/audio/ambience/cave.ogg`, `tools/audio/build_audio_assets.py`
> - Caller edits only: `WorldEffectsPass.cs`, `WorldSceneRenderer.cs`, `Passes/{GroundEffectsPass,FrameClocks,FrameComposer,WorldFrame}.cs` (all in `desktop/Carbon.Desktop.Rendering/World/**`), `desktop/Carbon.Desktop.Rendering/Overlays/{NameplateLayout,WorldEntityOverlayRenderer}.cs` (D8)
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/engine/Carbon.Maps.Tests/**`, `tests/server/Carbon.Host.Tests/**`
> - `tools/screenshots/scenarios.txt`, `tools/screenshots/Carbon.ScreenshotTool/**` (the sheets of task 4, one driver), `tools/screenshots/README.md`
> - `docs/art/{look,graphics-quality}.md`, `docs/technical/audio.md`, `docs/screenshots/333-dark-places-worth-entering/**`

## Context

Beside a village at night (`docs/screenshots/304-rain-leaves-its-mark/lamp_night_after.jpg`), where a lamp makes a place, the ground beneath the world is one dark carpet. The pictures are `docs/screenshots/282-a-fall-and-a-breakthrough/rift_room.jpg`, `rift_boss.jpg` and `docs/screenshots/each-land-has-its-own-air/night_and_rift.jpg`. **No scenario and no picture of a cavern, a crypt or a tower floor exists**, so nobody has judged them.

- **An arena is a slab in blue water.** `TowerGenerator` lays floor of the biome `Cavern` at height 1 into `SkyAbyss` at height 0, whose ground is `#79B4F6`. `TownSky` paints the sky over that tile in a town only. In a rift one sees a flat blue field, and the room ends in a kerb that goes down, not in a wall.
- **Six lamps make one grey.** `RiftTorchRenderer` adds six pools of radius 360 at 0.85 to a room 640 units wide, 160 to 352 units apart: nearly every spot lies in several of them. The dark itself is `(0.045, 0.052, 0.082)` for a cave and an arena alike, so a smaller pool alone would leave the fight unreadable.
- **The tower has no light at all.** The torches ask `RiftView.IsRunning`, so a climber fights on 20 x 20 tiles with their own lantern of radius 110 at 0.40.
- **A cave wall is 14 units high** (`TopographyRules.CliffFaceHeight`), less than half a tile and a third of the hero, with the stones of a garden ledge. The rock behind it is flat: `(8, 10, 15)` in a chunk of rock only, the same colour at alpha 165 over the ground in every other chunk, so two tones can meet at a chunk edge.
- **The floor is a scatter.** Pebbles, cracks, bones, dark blood, glowing cracks and webs lie with their own chance on every tile. The crypt, where the warden and his chest are, has the same floor as a tunnel.
- **Nothing moves.** `BiomeLook.Has` is false for a dungeon, so there are no particles. The flame of the soul brazier is a painted polygon. One brazier in four burns violet and still throws teal light.
- **The chest of the crypt** has a teal lock and gives no light. No row of `StationLights` names it.
- **Dark on dark.** The floor is `#1F222A` to `#303542`, the outlines of bat, spider, stalker and gazer lie between `#020617` and `#09070C`. Only elites and bosses carry a light (`MonsterRankLight`). A normal bat, spider or stalker is a smudge until it bites.
- **The hour shines through the rock.** `WorldLightingPass` grades a cave with `TimeOfDayGrading.Sample(clock.Hour, ...)`: golden at 17:30 and blue at night, in a place no sun reaches.
- **The poison pools** are smooth circles with two smooth rings in lime, against rule 1 of the look, and brighter than the boss.
- **The way out**, `cave_exit`, is a ladder in a pale beam with a light of radius 135, the same at noon and at midnight.
- **The first second** is a cut: `WorldSky.Enter` calls `SceneSky.Forget` and the dark is there at once.
- A cave sounds like a volcano: `WorldSoundCues.AmbienceCue` gives `Cavern` the lava of `amb_volcanic`. The music is right (`MusicDungeon`).

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

The ten rules of `docs/art/look.md` hold: square cells on the world's grid, light from the upper left, shade by hue in at most three values, clusters with calm ground between, budgets. For places under the ground one sentence is added: **dark is a colour with an edge.** One sees where a wall stands, where the light ends and what is alive, and the brightest thing on the screen is what one came for.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

- **D1, four kinds of place, told once.** A pure function answers which place a tile lies in: cave, crypt (within 9 tiles of the two tiles `ICavernPocketSites.TryGetPocketGrandHall` gives), rift room (with its number) or tower arena. The generator and the layouts are the only source; no painter compares world ids. Floor, light, air and landmark ask it, and each kind is one row of a table.
- **D2, walls with a height.** Solid cavern rock north of a floor stands 40 units high: the 32 of the tile itself and 8 on the rock tile behind it. Where the rock is one tile thick it stands 28. It has three bands: a lit crest of two cells, a face of large broken blocks (an arena and the crypt: courses of cut stone), and a dark foot that throws six cells of blue-violet shade on the floor. Behind the crest the rock falls into the dark in three stepped tones within two tiles, so the flat fast path of a solid chunk stays right. Sides and the south edge show the top of the rock with a two-cell lip. All of it is baked; each tile draws only its own square, so no order of baking matters. The surface's ledges and the inner ledges of a cave do not change by one vertex.
- **D3, an arena stands in rock.** The tile around the arenas of tower and rift becomes the solid cavern rock of `CavernWorldGenerator` (height 2). The blue is gone and D2 gives the room its walls. Which tiles can be walked stays exactly the same; a test compares where a body stops and what blocks sight before and after, and if the higher rock moves either (today the step from height 1 to 0 has a lip and cut corners, `CliffLipCollision` and `CliffSurface`; rock of height 2 has other ones), say by how much and keep server and client alike; a shift of up to 14 units at the edge is accepted. The warfield keeps its own void.
- **D4, floors that belong.** A cave: bare rock in two calm tones, marks only in groups of 3 to 7 with at least three bare tiles between, more of them along the walls than in the middle. The crypt: worn slabs, a cut border round the hall, moss and a missing slab here and there. A rift room: dark slabs split by one crack that glows in the colour of its number. The tower: clean slabs, their cut border richer with every band of five floors (`TowerView.Floor` is already on the client; it is drawn over the baked slabs, so a new floor bakes nothing again). No floor tone under a figure is darker than `#2C313D` before the light.
- **D5, pools of light.** Caves keep the darkness of ADR-068. An arena's dark is `(0.17, 0.19, 0.28)`; its torches hang on the place and not on a run, so the tower has them too, six of radius 200 at 0.75, warm `#FFB766` near the flame. Between them the floor is dim and readable, and the corners are dark. The soul brazier's flame is a `PixelFlame` of its own soul colours, and flame and light have one colour in both variants. The colours of `FlamePalette` stay the only ones the composite pass leaves alone. The chest of the crypt gives a teal light of radius 90 at 0.6 at all times: the client is not told whether it is locked or empty.
- **D6, the air of each place**, through `BiomeParticles` and inside its 250 quads: a cave drips (ten drops a screen, one cell falling 40 units, a ring of at most five cells where it lands), the crypt has slow dust and at most three pale wisps, a rift has sparks that rise from its crack, the tower dust in the light of its torches. In a cave one shallow still puddle in about every 12 x 12 tiles, drawn from `PuddleShape`, gives back the nearest light; it is no water for the rules, and it lies on no ledge, trap, vein or portal.
- **D7, one landmark a room.** It hangs on or stands in the wall or is cut into the floor, never something solid the server does not know. Caves: in each square of 24 tiles, on the longest north wall of at least four tiles, one of four by hash: the ribs of a giant beast in the rock, a vein of crystal, roots with glowing caps, a thin fall of water down the face. The crypt: a row of stone wardens in the wall behind the chest. A rift room: a seal four tiles wide in the floor at the middle of the room, with one, two, three or four strokes for its number. The tower: the same seal with a stair. A seal is two tones from its floor, so that a boss on it reads.
- **D8, what lives there is seen.** Under the ground a normal monster has a light of radius 44 at 0.22 in `#9FB4D6` at its feet, without a bright middle: enough for its outline to stand on lit floor, not enough to show what is behind it. Elites and bosses keep theirs. This light does not bring up a name plate: `NameplateLayout.ShouldShowMonsterOverlay` counts a monster near any light of the frame as lit (ADR-068). The pools of poison are cells: two greens, a broken rim of one cell exactly on the radius of `RiftArenaLayout`, slow bubbles; alpha low enough that a figure in it stays the brighter thing.
- **D9, the way out is daylight.** The beam of `cave_exit` and its light take the colour of the hour outside (the clear light of `SkyLightRule`): white at noon, amber at dusk, moon blue at night. Its light reaches 240 units, dust turns in it, and nothing else under the ground is that pale. The mark on the rim of the minimap stays the sign for far away.
- **D10, the first second.** On entering, and in each new room of a rift, the dark begins three times as bright as it ends and settles in 1.2 s, as eyes do; it is never darker than afterwards, so nothing dangerous is hidden. In an arena the torches catch one after another from the entry on, between 0.15 and 0.9 s. A pure function of the age says both.
- **D11, one grade under the ground**, whatever the hour: cool in the shade, saturation 0.85, vignette 0.45. No sky, moon or rain reaches it.
- **D12, a cave has its own sound.** `amb_cave`: a low wide breath, drops with a long echo at uneven times, made by `tools/audio/build_audio_assets.py` like its neighbours and as loud as they are. If the tool cannot run in your environment, leave D12 out and say so; do not lend another land's sound.
- **D13, settings.** Reduce Motion: drops, wisps and sparks at half count and speed, bubbles and the fall still, torches of D10 all lit from the start. Reduce Flashes: flames hold their light, no spark carries one, D10 has no stagger but one fade of 0.6 s. Low: walls, floors, seals and landmarks stay (they are baked), a third of the air, no puddles, no wisps.
- **D14, budget.** A chunk of cave holds at most a quarter more vertices than today, what moves at most 1,500 a frame, no new draw call, at most 24 added lights in a view (where there would be more, the foot lights of the monsters farthest from the hero go first, a torch never), 10 bytes a frame.

## Tasks

1. The eyes first, on the base: the scenarios of task 4 with a driver that opens a tower floor at the Tower Keeper by the real request (who stands in the tower without a run is sent home). Find the tiles of a vestibule, a grotto, a tunnel and a crypt for the seed of `worlds.json` once, and write them into the lines. Take all of them, look at them, and correct this prompt's sizes by what you see.
2. Tests, red first where they name a fault:
   - A_tower_arena_is_lit_without_a_rift
   - No_blue_sky_lies_around_an_arena, and every tile that could be walked still can, no other
   - A_cave_is_graded_alike_at_every_hour
   - A_wall_is_the_same_across_chunks_and_in_any_order_of_baking
   - The_ledges_of_the_surface_did_not_change (the fingerprints there are)
   - The_edge_of_a_poison_pool_is_the_servers_radius
   - A_landmark_stands_on_no_walkable_tile, or is flat
   - A_soul_flame_and_its_light_have_one_colour
   - A_normal_monster_has_a_light_only_under_the_ground, and that light shows no name plate
   - The_first_second_is_never_darker_than_the_place
   - A_cave_does_not_sound_like_a_volcano
   - Reduce Motion, Reduce Flashes, Low, and no allocation in a frame of each kind of place
3. The decisions, D1 to D3 first, one per commit, each with the old code deleted in it. Take captures often, look at them at full size, and go on until one wants to walk in, not only until they are correct.
4. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, high quality unless named otherwise:
   - `cave_vestibule`, `cave_exit_night`, `cave_grotto`, `cave_tunnel`
   - `cave_crypt`, `cave_warden` (the boss before the chest), `cave_monsters` (bat, spider, stalker and gazer in the dark)
   - `rift_room`, `rift_boss`, `rift_fallen` (they exist); the pools of poison as a sheet with a staged `RiftView`, because the server draws the rules of a rift with its secret key and no variable forces one
   - `tower_floor`, `tower_boss`
   - `cave_grotto_low`, `cave_grotto_still` (Reduce Motion)
   - one sheet of the first second, eight pictures from 0 to 1.2 s, for a cave and an arena
   - one sheet of the four cave landmarks and the seals, and of each dweller of the cavern table on each floor, also in solid black
5. `docs/art/look.md` gets a section "Under the ground", and its sentence on the rift torch goes; `graphics-quality.md` and `audio.md` say what is now true.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, finished prompts lie in `docs/archive/execution/`, and `docs/screenshots/` holds only a small set of pictures the documents show. Older pictures named here are read with `git show 90913d12d:<path>`. The pictures of this work are for the review: commit them under `docs/screenshots/<this prompt>/`, link them in the pull request by commit, and delete them again in the last commit, so that none stays on `master`. A picture that a document shows is replaced under its own name.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): what is shown where and when is a pure function of place, time and settings, apart from the class that draws it; a rule stands once; partial files are no split; at most seven constructor parameters.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation.
- Cosmetic only (D3 aside): no wire, stored-form, config or server change; the props, traps, chests and births of a pocket stay where the seed puts them. No new package, project, shader pass or full-screen effect.
- The dark still costs something: a cave outside every light stays as dark as ADR-068 has it, and night vision and a better lantern stay worth carrying.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist, a recording) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 2 pass, and those that name a fault failed before.
- [ ] In the captures at full size one can name the kind of place, the walls, the landmark and every monster in view without the HUD.
- [ ] `git grep -n "IsRunning" desktop/Carbon.Desktop.Rendering/World/Underground` finds only the pools of poison.
- [ ] The pull request shows the pictures of task 4 and `CARBON_FRAME_STATS=360` of base and branch for `cave_grotto`, `rift_room` and `tower_floor`: draws equal, bytes at most 10, vertices inside D14.
- [ ] The scenes of `tools/screenshots/frame-budgets.json` keep their budgets, and no surface fingerprint moved.
- [ ] No existing assertion got weaker; the ones the decisions change are listed (a rift room without a run now has torches, `RiftHudTests`). Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The shape of pockets, rooms and arenas, what is born or found in them, their odds, traps and rewards.
- The mouth of a cave on the surface, the warfield, houses and cellars, deep water.
- The rigs, blows and shots of monsters (318, 325), names and plates (317), the windows of rift and tower, the minimap.
- New music, sounds of single drops placed in the world.
- Other faults you find: list them in the pull request, do not repair them.
