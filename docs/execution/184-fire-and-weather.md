# 184 — Warm firelight, rain and snow that fall on the world, and a lamp at every stall

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 136, 138, 146, 149, 155, 158, 193
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/Atmosphere.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/CloudField.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/CloudShade.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/RainField.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/RainSplashes.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/SnowField.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/Precipitation.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/BiomeCrossFade.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/BiomeParticleField.cs`
> - `desktop/Carbon.Desktop.Rendering/PostProcessing/WorldPostPipeline.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldLightingPass.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldEffectsPass.cs`
> - `desktop/Carbon.Desktop.Rendering/World/RiftTorchRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/LightningRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/SkyCloudRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/PixelFlame.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StationFires.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/StationLights.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/PillarLampRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/WaystoneEffectRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/VisibleStructureEffectIndex.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/CampfireRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/TorchFlameRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/FurnaceGlowRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/CookingPotEffectRenderer.cs`
> - `desktop/Carbon.Desktop/Menu/Backdrop/CampFigures.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/FireWeatherSheet.cs`
> - `docs/adr/ADR-041-world-light-map-and-single-post-pass.md`
> - `docs/adr/ADR-068-lunar-cycle-night-darkness-and-blood-moon.md`
> - `docs/art/graphics-quality.md`
> - `docs/weather.md`
> - `tests/desktop/**`
> - `docs/art/**`
> - `docs/screenshots/**`
> - `tools/screenshots/**`

## Context

Fire, rain and night light are on screen in almost every minute of play, and they break the rules of `docs/art/look.md` more than anything else does. Read on commit 3413f824 (master with the approved branches of that hour) and on the heads of prompts 146, 155 and 158 (155 and 158 are on master now); line numbers are from 3413f824.

Fire: in `docs/screenshots/village-and-ledges/spawn_dusk.jpg` the paving around the campfires is salmon pink (measured (214,140,129) and (200,132,130), hue 8 and 2 degrees), because the violet grade of dusk is laid over lamp light as well (`WorldPostPipeline` 72 and 97). `CampfireRenderer`, `TorchFlameRenderer`, `FurnaceGlowRenderer`, `CookingPotEffectRenderer`, `RiftTorchRenderer` and `WaystoneEffectRenderer` each draw their own circles and triangles, with a smooth orange disc round a campfire even at 11 o'clock; in `docs/screenshots/rifts/room-vi.png` a rift torch is such a disc in the air, without a post. They run after figures, roofs and crowns (`WorldSceneRenderer` 550 to 555 against 515 to 522), so a flame burns on top of whoever stands in front of it.

Weather (only the Overworld has any, the hub and caves are always clear, ADR-091): in the capture `spawn_rain` the streaks lean left while they travel right, the splashes are wire boxes up to 18x7 units that also lie on roofs and figures, and all of it is fixed to the camera (`Atmosphere.DrawRain`, 668), so it slides along when the hero walks. The tundra gets grey water instead of snow. The cloud bodies of `CloudField.DrawClouds` (98) are white smears over roofs and the hero (`village_roof_near.jpg`, `village_swamp.jpg`) and in rain blend about 0.9 views of pixels (calculated). In `village_night.jpg` the merchant is nearly black, because only the town hub has lamps on its pillars (`SkyCloudRenderer` 927).

Faults to fix on the way: fireplace, chandelier, star lantern and jack-o'-lantern have a `lightRadius` in structures.json and no light on the client; ordinary rain at noon counts as 0.26 night and thunder as 0.64 (`Atmosphere` 369, `DarknessOf` after prompt 155), so lamps shine by day and a storm calls up the sounds of the night (`WorldGameplayScene` 474); the flicker ignores ReduceFlashes; `Atmosphere.ReduceMotion` is fixed to false (179) and `LightningRenderer.Draw` knows no setting at all; lights are culled at 160 units although a standing torch reaches 176, so they pop at the edge of the view; ADR-068 (D3) gives the hero's lantern 96/0.32 while the code, raised later, has 110/0.40 (37, 38), and ADR-041 (D1, D2) describes two glows per light. An accepted decision is not rewritten: both get an amending note `(amended by prompt N)`, as prompt 155 wrote in ADR-032 D13, and `docs/art/graphics-quality.md` describes lights, rain, snow and cloud shade as they are drawn afterwards. That a base stays dark when one comes home, because `VisibleStructureEffectIndex` does not follow the active chunks, is repaired by prompt 193, which also edits `SkyCloudRenderer`; this package comes after it.

Units: a cell is 1.5 world units, drawn as `WildPixels.Length(1.5f, WildPixels.Of(batch))`, which is one art pixel at 900p and 1080p (1.25 units at the default zoom) and two at 720p (0.83 units each), so that things keep about their size in the world; a tile is 32 units, about 21 cells; alpha is 0 to 255; a light is written radius/strength, such as 155/0.88; `Rain` and `Gloom` are values from 0 to 1 of `Atmosphere`. The hub `WorldSceneRenderer` belongs to the package `blow-and-fall`: what it calls on `Atmosphere` and `WorldEffectsPass` keeps its signature. `Atmosphere` gets no drawing code of its own from this package, it only calls the new classes.

Found by looking at captures and by reading the code of master and of the open branches. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

Notes on the paths:

- `desktop/Carbon.Desktop.Rendering/Atmospherics/CloudField.cs`: deleted
- `desktop/Carbon.Desktop.Rendering/Atmospherics/CloudShade.cs`: new
- `desktop/Carbon.Desktop.Rendering/Atmospherics/RainField.cs`: new
- `desktop/Carbon.Desktop.Rendering/Atmospherics/RainSplashes.cs`: new
- `desktop/Carbon.Desktop.Rendering/Atmospherics/SnowField.cs`: new
- `desktop/Carbon.Desktop.Rendering/Atmospherics/Precipitation.cs`: new
- `desktop/Carbon.Desktop.Rendering/Atmospherics/BiomeCrossFade.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/WorldEffectsPass.cs`: comes with prompt 146
- `desktop/Carbon.Desktop.Rendering/World/Structures/PixelFlame.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Structures/StationFires.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Structures/StationLights.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Structures/PillarLampRenderer.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Structures/CampfireRenderer.cs`: deleted
- `desktop/Carbon.Desktop.Rendering/World/Structures/TorchFlameRenderer.cs`: deleted
- `desktop/Carbon.Desktop.Rendering/World/Structures/FurnaceGlowRenderer.cs`: deleted
- `desktop/Carbon.Desktop.Rendering/World/Structures/CookingPotEffectRenderer.cs`: deleted
- `tools/screenshots/Carbon.ScreenshotTool/FireWeatherSheet.cs`: new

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
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new full-screen pass, no new draw call per frame, at most +0.3 ms CPU p50 per prompt on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change. Edit only your own paths; scenarios.txt, the localization files, catalog.cvg.json and docs/art get only your own appended lines. In this round WorldSceneRenderer.cs belongs to the prompt `blow-and-fall` (185); others may change only the one call line their prompt names. Start from a master that already holds the branches your prompt names. English and Vietnamese at 1280x720 must fit.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the pull request.

- Where a lamp lights a pixel, the grade of the hour steps back: in the composite of `WorldPostPipeline` the lift is multiplied by 1 - 0.6·lit and the gain is mixed 60 % toward 1 by `lit`, the value the shader already computes, without a new pass, texture or fetch. Every fire and pillar lamp shines in #FFC440, so that paving 20 units from a campfire has a hue of 25 to 45 degrees at 19.7 h and at 23 h with a full and with a new moon, while an unlit pixel stays within 1/255 of today.
- A light is one quad instead of two: the 64x64 falloff texture of `WorldLightingPass` holds alpha = (0.40·(1-d) + 0.30·max(0, 1 - d/0.45)) / 0.70, where d from 0 to 1 is the distance as a share of the radius, and is drawn once with the share 0.70 (0.45 on Low), which is within 2/255 of today's sum of two glows and blends 17 % less area. The triangle-fan copies of `DrawLights` and `DrawLightMapLights` in `Atmosphere`, which run only without a sprite batch or a glow texture, are deleted together with their callers, and ADR-041 gets its amending note.
- `Atmosphere.Night` comes from the hour, the moon, the blood moon with its warning and night vision as today, but before rain, thunder and lightning darken it, and thunder gives it a floor of 0.4; `Gloom` (prompt 155), the one value that fires, lamps, the light map and `WorldEffectsPass` already read, follows it. Rain at noon then lights no lamp and a storm by day lights them without calling up the sounds of the night, which start above 0.5, while in clear weather nothing changes and the windows of the roofs go on reading `Night`.
- `PixelFlame` draws every fire as rows of whole cells in three pictures of 90 ms each, from the outside in #C2410C, #FF9A3C, #FBBF24 and #FEF9C3 and without a halo disc: campfire 8x11, torch 5x8, hearth, furnace mouth and pot 6x4, rift torch 8x12 cells on a post of 2x9 in #2B2420, each with its foot at the lower edge of the flame painted in the station's art so that it covers it; the tip leans one cell downwind while `WindField.Gust` is above 0.5, and in rain a flame without a roof is 30 % lower. The smoke of campfire and pot is three squares of 2 to 3 cells, #94A3B8 with alpha 60 to 0, that rise 18 units in 1.6 s, and a campfire has two ember squares #FDE047; a campfire costs at most 19 quads, any other fire 10.
- `StationFires` draws campfires, furnaces, torches, pots and fireplaces, adds their lights and calls `WaystoneEffectRenderer`, which shows a ring of 12 cells #6FC8FF that grows from 8 to 22 units every 2.4 s instead of its disc; `CampfireRenderer`, `TorchFlameRenderer`, `FurnaceGlowRenderer` and `CookingPotEffectRenderer` are deleted with their calls. `Atmosphere.DrawGroundLife` calls it before its early return for dungeons, so that a flame lies over the baked station and under figures, roofs and crowns; `RiftTorchRenderer`, which keeps `Count`, `CopyTorches` and its wide pools of light and is called there too, and `CampFigures` of the title scene draw `PixelFlame` as well, which therefore takes the size of its cell as an argument.
- `VisibleStructureEffectIndex`, which follows the active chunks since prompt 193, gets the structure kinds it tracks in its constructor and starts anew when it is asked about another `ChunkWorld2D`, so that no owner has to reset it. `StationFires`, `PillarLampRenderer` and `WorldEffectsPass` each own one with only their kinds.
- `StationLights` is one table from structure kind to light with today's radius and strength (campfire 155/0.88, standing torch 176/0.88, wall torch 164/0.84, cooking pot 118/0.72, lit furnace 120/0.80, waystone 132/0.80 in #6FC8FF) plus fireplace 120/0.80, chandelier 130/0.60, star lantern 80/0.60 in #FF6A5A and jack-o'-lantern 70/0.60 in #FF9A3C. Fire flickers by 7 % and lamps by 3 %, both stand still with ReduceFlashes, and a light is culled by its own radius, so that none pops at the edge of the view.
- `PillarLampRenderer` replaces the private lanterns of `SkyCloudRenderer` (`DrawSkyBridgeAndHarborLanterns`) and hangs, in the ground pass, a lantern of 3x4 cells (frame #2B2420, glass #FFC66B, core #FFF0C0) on every front pillar of the town hub and of a landmark (`Generator.Landmarks.TryGetAt`, asked only when its index is rebuilt; other worlds without landmarks get none), that is a `StructureKind.RoofPillar` without another one within four tiles to the south in its column; a pillar that a player built stays dark, because light costs a torch there. Two front pillars at most four tiles apart in one row share one light of 140/0.70 that lies one and a half tiles north of their middle, 48 to 68 units from the trader behind the counter, every other one has its own at the lantern, and the light grows from nothing at a `Gloom` of 0.35 to its full strength at 0.55.
- `CloudShade` replaces `CloudField`: there are no cloud bodies any more, only shade on the ground, at most 240 rectangles in rows of 8 cells with stepped ends, #0C1626 with alpha 16 in clear weather and 28 in rain, fading out with `Night` as today's shadows do and drifting (15, 4.5) units a second. The clouds of the airship flight and of the hub's sky are not touched.
- `RainField` holds 180 · Rain streaks that are fixed to the world: each has a home, falls with its own velocity and is wrapped into the view by its world position, so that the hero walks through the rain instead of dragging it along. Near streaks are one art pixel wide and 8 to 12 units long, #B4CBE4 with alpha 110 at 620 units a second, far ones have alpha 55 at 460; every streak lies along its own motion, 8 to 22 degrees off the vertical with the wind, and they stand denser in bands of 200 units where `WindField.Gust` is high.
- `RainSplashes` marks 60 · Rain places on the ground, drawn in `Atmosphere.DrawGroundLife` under everything that stands: on land three cells #BFD4E6 jump 2 cells and are gone after 200 ms, on water four broken runs #9DB7D0 widen from 4 to 12 units in 450 ms. Roofed tiles get none (`BuildingGrid.IsRoofedAt`, which remembers a tile after the first look), and each place comes from a hash of its index and its cycle, so that nothing is stored and nothing is allocated.
- `Precipitation` decides what falls from the biome under the middle of the view, read four times a second and cross-faded in 1.5 s by `BiomeCrossFade`, which is taken out of `BiomeParticleField` and used by both; in FrozenTundra and AlpinePeaks rain is drawn as snow by `SnowField`: 220 · Rain squares of 1 to 2 cells, #EEF4FA with alpha 220, sinking 30 to 55 units a second with a sway of 6 units, without splashes and in place of the biome's own flakes. Every round biome particle (snow, ash, embers, spores, pollen) becomes a square of whole cells; all this is only a picture, the rules of rain stay, and `docs/weather.md` gets one sentence that says so.
- `LightningRenderer`, which runs after the composite, draws with cells of a fixed 1.5 units: the warning is a stepped ring of exactly `LightningWarning.RadiusTiles` whose inside fills as today, and the strike, which the client shows for 0.35 s (`LightningSession.BoltSeconds`), is a stepped bolt of 3 cells in #EBF4FF with a rim #82B4FF and one fork for 160 ms and a dashed square ring from 10 to 48 units in 260 ms, without today's pale disc. `Draw` gets the argument `bool reduceFlashes = false`, with which the bolt has 35 % of its alpha.
- The sky shows what the server said last. `EnvironmentSession` answers `null` while no world is loaded or the link is down, and today `Atmosphere` then falls back to a full moon, to no night event and to a shower cycle of its own (the sine of `_time` in `Update`), so that a lost connection changes the weather over the player's head. From now on `SyncWeather` and `SyncLunarAndEvent` keep the last value when they get `null` (without a moon phase the event stays as well), before the first value the sky is clear under a full moon, and the local cycle is deleted. `CARBON_WEATHER=rain` forces a rain of 1.0 today, while the server sends 0.7 for rain and 1.0 only for thunder (`WorldEnvironmentState.SetWeather`); it shows 0.7, so that a capture looks like the game.
- `Atmosphere.ReduceMotion`, fixed to false today, becomes a property like `ReduceFlashes`, and the two lines in the hub that hand the settings over (the setter of `WorldSceneRenderer.Feel` and the call in `DrawLightning`) are written by whichever of this package and `blow-and-fall` is merged second. With ReduceMotion flames, rings and shade show their first picture, smoke and embers are gone and rain and snow fall straight down, ReduceFlashes holds all lamps steady, and Low shows first pictures without smoke, embers, splashes, bands and shade, where only the rain or snow itself still falls, as rain does today, with 90 streaks or flakes; the budget is 2,700 vertices for rain, splashes and shade in the worst rainy frame plus 76 for a campfire and 40 for any other fire (about 4,660 for all of it today, calculated), no new draw call and 0 bytes.

## Tasks

1. Take the captures named below before you change anything.
2. Build the decisions in an order that keeps each commit green; the old copy goes in the commit that replaces it.
3. Take the captures again from the same scenarios at High and Low, and film strips for every motion, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/fire-and-weather/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update the documents that describe the changed look, and both languages for each new text.

Captures:

- spawn_dusk, spawn_night, spawn_rain, village_night, village_temperate, forest_night, furnace_night, farm_field_rain, frozen_tundra, village_roof_in, rift_room and menu_start_out, before and after: English and Vietnamese at 1280x720, English at 1600x900, with GRAPHICS_QUALITY=high (the default under xvfb is Low), and spawn_dusk, spawn_rain and village_night once more on Low.
- New scenarios: rain_village (the village of village_temperate at 13 h with rain: no lamp burns), dusk_village (the same at 19.7 h in clear weather: stall lamps, warm paving), rain_tundra (FrozenTundra with rain: snow), rain_lake (ShallowWater with rain: rings on the water, drops on the land).
- New scenarios with a frame series (CARBON_CAPTURE_FRAMES=8, frames 1/15 s apart): fire_film (a village at 23 h with campfire and torch) and rain_film (rain while the hero walks, CARBON_AUTO_WALK=1,0: streaks and splashes must stay with the ground).
- New film page fire_weather of tools/screenshots/filmstrip.sh (`FireWeatherSheet`, registered with one line in `ArtShowcaseRunner`): every flame at 0, 90 and 180 ms, smoke and embers, a splash on land at 0, 66, 133 and 200 ms and on water up to 450 ms, snow, the waystone ring, lightning warning and strike at 0, 40, 80, 160 and 260 ms, in three rows: usual, Reduce Motion, Low.

Tests:

- A copy of the composite in C#: hue 25 to 45 at 20 units from a campfire at 19.7 h and at 23 h with full and new moon, and an unlit pixel within 1/255 of the old formula.
- One quad is within 2/255 of the old two at 32 distances, for the light map and for Low.
- An index lists only the kinds it was made for and starts anew for another world with the same revision; the test of prompt 193 for a chunk that becomes active later stays green.
- Every kind in structures.json with a `lightRadius` above 0 has an entry in `StationLights` (read from the file).
- Rain at noon collects no lamp light, thunder does and stays at or below 0.5, and Night at 19.2 h and 23 h in clear weather, under a blood moon and with night vision equals today.
- A streak is parallel to its motion, and moving the view by 40 units keeps the world position of the streaks and splashes that stay in view.
- No splash on a roofed tile or in the two snow biomes, rings only on water, snow only in the two snow biomes; a lantern on the front pillars of a village and of the hub, none on a pillar a player built; the light of a stall lies at most 68 units from its trader in all four turns.
- The vertices of a flame come before those of a figure on the same tile (`GeometryCapture`), and with ReduceFlashes the light of a fire does not change for 2 s.
- `null` for weather, moon phase and event keeps the sky of the frame before, and a forced rain equals the server's 0.7.
- Counts never pass their limits on High, Medium and Low, and ReduceMotion gives the same flame at two times.
- 600 frames of rain at night with 40 stations and 128 lights allocate 0 bytes (`AllocationProbe`), after a warm-up that has looked at every tile of the view once.
- Change on purpose: `AtmosphereClockTests` (RainStreak, Clouds) and `BiomeParticlesTests` where it reads the blend. Unchanged and green: `LightningViewEffectTests`, `LightningSessionTests`, `RiftHudTests` 110 to 124, `ActorPlacementTests` 128 to 140.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): one effect, one class, named after what it shows. A class that only answers when and how strong (a pure function of time, seed and state) is apart from the one that draws. Split a large type into types with names of their own, not into more partial files.
- A rule or number stands in one place. No forwarding member, no fallback and no setting for an older version.
- The server decides outcomes and timing. Draw from what the client already receives: no wire, server or balance change, and nothing on the screen that tells more than the server sent.
- No allocation per frame, no new package, no new project, no picture painted by hand, no new full-screen pass.
- `ReduceMotion` and `ReduceFlashes` are respected as docs/art/look.md rule 8 says. The Low preset draws static shapes only and costs no more than before.
- Decoration that needs chance takes it from a hash of place and time, never from the public world seed as gameplay uses it.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows how many lines of private copies went and which private copies stay, with the reason.
- [ ] Frame figures before and after (`CARBON_FRAME_STATS=360`) are in the pull request.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Wet ground, puddles and lying snow (`TerrainShader`; snow on roofs is prompt 183).
- Shadows thrown by lamps and a warm rim on figures.
- Rules and sound files of the weather, the airship flight and the haze of prompt 149.
- The index that leaves a base dark and the rock teeth under the sky island (prompt 193).
- The hub `WorldSceneRenderer`, which belongs to `blow-and-fall` and is reached only through `Atmosphere` and `WorldEffectsPass`.
