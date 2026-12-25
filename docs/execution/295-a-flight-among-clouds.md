# 295 — A flight among clouds

> **Type:** feat
> **Scope:** desktop
> **Depends on:** 249, 260 (both on master)
> **ADR:** none (ADR-050, ADR-111 and docs/art/look.md keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Flight/**`
> - `desktop/Carbon.Desktop.Rendering/World/Sky/**` (what the flight shares; the picture under the islands does not change)
> - `desktop/Carbon.Desktop.Rendering/World/AirshipBalloonRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/Cells/CellSurfaces.cs`
> - `desktop/Carbon.Desktop/Menu/Backdrop/MoonPainter.cs`, `StarSky.cs`, `StarTwinkle.cs`, `TitleScene.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/FlightSheet.cs`
> - `tests/desktop/Carbon.Desktop.Tests/AirshipFlightTests.cs`, `Fakes/FlightRaster.cs`, new `Flight*Tests.cs` and `Sky*Tests.cs`
> - `docs/art/look.md`, `docs/screenshots/**`

## Context

The journey between the worlds is a film of 2.15 s (`FlightTimeline`), composed by `FlightScene` in cells of the window's grid. It is the one sky of the game that stands apart:

- `SkyPainting` puts the sun at 17 % of the width and 20 % of the height (46 % at dawn and dusk) at every hour, a moon at one place and 16 groups of stars.
- `FlightClouds` is 11 clouds at places written in a table. They move up or down only, all of one layer together, the far ones faded by alpha. Nothing passes sideways, so the air has no depth and the balloon no way.
- `FarShorePainting`, `RiverForestPainting` and `VillagePainting` slide up or down; the land never gets larger or smaller.
- `BirdFlock` is three birds of its own drawing beside `BirdFlight` of 249. `CloudPlacement` and `CloudBankShapes` of 249 already give banks in cells from a hash, in three layers with parallax; the flight uses only `CloudCluster` and `SkyPalette` of that folder. `StarPainter` there draws the town's own, larger stars.
- The title (`Menu/Backdrop`) has its own moon (`MoonPainter`) and stars in three sizes (`StarSky.Draw`), which are better than the flight's. That moon is always full.
- The passenger is the idle rig with one arm turned (`FlightPassenger`). `BalloonPainter` draws the same runs at every moment: the balloon only stands aside by `Sway` (3 cells) and shears by `Lean` (1 cell). The flame is `FlameShape.Torch` (8 rows) while it burns and `Hearth` (4) between; the lower third of the envelope is already a value brighter then.
- `FlightRequest` already carries the hour; `FlightView` does not. `FlightMoment` has 13 constructor parameters.
- `CARBON_FRAME_STATS` counts windows of 120 frames, most of them after so short a film, so it cannot judge one. `FrameStatsSampler` takes any window and the capture tool can use it.
- `AirshipBalloonRenderer.DrawMoored` adds a light of radius 130 to 190 and strength up to 1.1: at night a hard yellow-green disc on the grass.

The light of a film is taken at its first frame and kept (`AirshipFlight.Light`), from the hour of the world one lands in. `CARBON_DEBUG_START_HOUR` winds the clock of the world one starts in only, so a capture that starts at 23 and flies down shows day and lands about 10:20. That is the capture, not the flight (the comment above the `flight_*` scenarios says so); night, dusk and rain films are the pages of `FlightSheet` (`--showcase`, `tools/screenshots/filmstrip.sh`).

The names in brackets are capture scenarios of `tools/screenshots/scenarios.txt`; take them first, on the base, and look at them.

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
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new draw call per frame, at most +0.3 ms CPU p50 on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

- **D1, one sky.** The title, the islands and the flight share their things, not their composition. The moon (with its phase) and the three sizes of star are drawn by one class each in `World/Sky`, taken from the title (`StarPainter` stays the town's); the title paints the same cells as before. The flight takes its banks from `CloudPlacement` and `CloudBankShapes`, with layers and offsets of its own, and its birds from `BirdFlight` and the figure of `BirdPainter`. The pictures of the title and under the islands do not change. No common "sky renderer" over the three.
- **D2, the clock says where the lights stand.** A pure function of the hour gives the place of sun and moon: they rise on one side, stand high at noon or midnight, set on the other, lower and warmer near the horizon. Moon by its phase; stars only in the night palette, a few twinkle. Rain shows neither.
- **D3, three layers of banks**, far to near, each with its own speed sideways and up or down, so that the balloon travels: the direction of the journey is one and the same for every layer and every bird. The far layer takes the colour of the sky behind it, in opaque cells. No bank covers the hero for more than a moment; the closing bank and the sweep stay.
- **D4, far things.** One or two small floating islands pass in the far layer, two values and the hour's haze. A flock of 3 to 5 birds by day and twilight.
- **D5, the land below.** It grows on the way down and shrinks on the way up: the three land pictures go from 1.0 to at most 1.35 of their size on the way down and back on the way up, about the column under the basket and their own lower edge, the near one the most, never under 1.0, in whole cells of the frame. They are still painted once, one a frame.
- **D6, the vessel is alive.** It sways as one body with a slow swing; the ropes follow with a cell of sag; the sandbags and lanterns hang behind the motion by a moment. The burner's flame is taller than today while it burns (`FlameShape.RiftTorch` has 12 rows) and lights the lower envelope, the ropes and the hero's face from below, in steps of cells.
- **D7, the passenger leans on the rail**, both forearms on it, and looks down to the side the land or the island comes from. The hero's own look and armour, the game's bones, no new art. `FlightSheet` films one journey by day and one by night with a hero aboard, so that the lean and the light on the face can be judged.
- **D8, the air.** Without rain: short wind lines of 4 to 10 cells, a few at a time, in groups, along the journey. With rain: the rain as now and no wind lines.
- **D9, arrival.** The balloon slows over the last 0.35 s before the sweep and settles by one cell. The film stays 2.15 s: the player already stands in the new world behind it.
- **D10, the moored burner at night** is a soft warm pool: radius about 120, strength at most 0.6, breathing with the burner, the grass under it not turned lime. Try colour and numbers in the capture; do not change the light map.
- **D11, ReduceMotion** keeps the still pictures and the fading bank: no parallax, scaling, sway, wind lines or birds in flight. **ReduceFlashes**: the burner burns steadily. **Low**: banks of the middle and near layer move as one, no far islands, birds, wind lines or land scaling.
- **D12, budget.** 0 bytes a frame in steady state. No more draw calls than today (every still picture is one: paint new moving things into the film's cells). Vertices of a film frame at most today's highest plus a fifth, the repository's rule for a budget (docs/performance.md). CPU p50 at most +0.3 ms on a film frame, base and branch in turn, at least three runs each, measured by `FlightSheet`: whole films in a loop through `FrameStatsSampler`, its pictures painted beforehand. One still picture a frame, all behind the closed bank.

## Tasks

1. Before anything: captures of today [flight_down_day, flight_down_rain, flight_down_still, flight_down_low, flight_up_day], `dock_over_night`, `menu_start_out`, the showcase pages, and the figures of the film as D12 says (the measuring code is a commit of its own, put on the base for its figures). A test that records the cells of the title's moon and stars; it passes before and after. Then the tests named here, red first where they name a fault:
   - The_title_paints_the_same_moon_and_stars
   - The_sun_stands_higher_at_noon_than_at_dawn
   - Every_layer_of_a_flight_travels_the_same_way_at_its_own_speed
   - The_land_grows_on_the_way_down_and_never_shows_an_edge
   - A_film_without_rain_has_wind_and_no_drops
   - A_still_film_moves_nothing
   - The_burner_light_at_night_stays_soft
   - A_frame_of_a_flight_allocates_nothing
2. D1 first, then the decisions one per commit, each with the old code deleted in it. Take captures often, look at them at full size and as a strip, and go on until they are beautiful, not only correct.
3. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720: the five flight scenarios of task 1, the showcase films (night up and down, dusk, rain), the moored balloon by night (`dock_over_night`, `dock_hub_night`) and the title (`menu_start_out`).
4. `docs/art/look.md`, "The balloon and the flight", says what holds now.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): where a thing stands is a pure function of time and state, apart from the class that draws it; a rule stands once; more partial files are not a split.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation unless a test needs it, no constructor over seven parameters: `FlightMoment` becomes small values, and the hour reaches the sky without repainting a picture while a film plays.
- No wire, stored-form or server change; no new package, project or art file.
- The light of a film is still taken once: a change of hour or weather repaints nothing while it plays.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] `SkyPainting`'s own moon and stars, the cloud tables of `FlightClouds` and the bird drawing of `BirdFlock` are gone.
- [ ] Reduce Motion, Reduce Flashes and Low do what D11 says, each with a test or a capture.
- [ ] The test that covers every cell of the film before the sweep still passes at its four window sizes.
- [ ] The pull request shows the pictures of task 3 and the frame figures of base and branch, and says what was not run.
- [ ] No existing assertion got weaker, except those that pin a number a decision changes, each listed. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The birds, air and plants of the lands, and `resources/art/structures/airship_balloon.cvg.json` (280)
- Fireworks, moments of death and breakthrough, `WorldEffectsPass` (282)
- A longer or skippable flight, new sounds, the caption, the clocks of the worlds
- The light map. Faults you find: list them in the pull request, do not repair them.
