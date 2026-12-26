# 216 — A balloon worth boarding, and the flight between two worlds

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 138, 144, 158, 184
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/AirshipBalloonRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/AirshipFlightCutscene.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Flight/**`
> - `desktop/Carbon.Desktop.Rendering/Cells/**`
> - `desktop/Carbon.Desktop/Menu/Backdrop/**`
> - `desktop/Carbon.Desktop.Hud/WorldExplorationTracker.cs`
> - `tools/screenshots/**`
> - `tests/desktop/**`
> - `docs/art/**`
> - `docs/screenshots/**`

## Context

The balloon stands beside the first path of the Overworld and on the dock of Skyhaven. Everybody boards it, and what follows for 2.15 seconds is the only film of the game. It is the weakest picture in it.

Seen in a capture of `airship_flight` and read on 36de9429 (the branch of prompt 184):

- The sky is three overlapping rectangles (`AirshipFlightCutscene.DrawSkyBackdrop`), which show as three flat bands with hard edges. The sun is a smooth gradient, the wind is eighteen thin vertical lines that read as rain, the land is a green rectangle with two flat ellipses, the island two flat ellipses.
- The balloon (`AirshipBalloonRenderer.DrawAirship`) is made of smooth circles and thin ropes, against rule 1 of the look. Its burner light is a radial gradient that ends in (10, 14, 24, 0) instead of in its own colour, so that at night it stands in a hard disc of green and yellow.
- Nobody is in the basket. The player's own hero is the one thing one would look for.
- The flight begins when the client is already in the new world (`WorldExplorationTracker.TrackWorldTransition`), and the film fades in over 10 % of its time: the place of arrival is seen for about 0.2 s, then the sky, then the place again.
- The caption is a pill of its own with a gold border, although every plate of the HUD is `HudPlate.Draw` since prompt 138.
- It knows neither Reduce Motion nor the Low preset.

The title scene (prompt 158) already has what a film in cells needs: `CellGrid`, `ICellCanvas`, `CellCanvasShapes` (spans, ellipses, ordered dither), layers painted once into cell-sized pictures and composed each frame. It lives in `desktop/Carbon.Desktop/Menu/Backdrop` and is internal to the application project, where the world renderer cannot reach it.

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
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new draw call per frame in the world, at most +0.3 ms CPU p50 on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the pull request.

**The toolkit moves, it is not copied**

- The general parts of the title's toolkit move to `desktop/Carbon.Desktop.Rendering/Cells` and are used from there by the menu: the grid, the canvas and its geometry form, the shapes and the dither, the hash, and the part of `SceneSurfaces` that paints a still picture once, composes pictures into a frame and blows the frame up with hard edges. What knows `TitleScene`, `SceneLayout`, the camp or its figures stays in the menu as a class of its own. The title looks exactly as before: its captures are identical, pixel by pixel.

**The balloon is one picture**

- One class paints the balloon in cells for both uses, the docked landmark and the flight; only the size of a cell differs. It is about 46 cells wide and 78 high: an envelope of eight gores in cream #F2E3BE and crimson #B8323C, each with three values from the upper left to the lower right, a brass band #E0CA98 a third above the skirt, a scalloped skirt, a net of single cells that follows the gores, ropes one cell wide, a wicker basket woven in two browns with a rim, two sandbags, a lantern on each side and a pennant on top. Outline #141824. In solid black it reads as a balloon with a basket, not as a mushroom.
- The burner's flame is prompt 184's `PixelFlame`. It breathes: a burst of 0.5 s every 3 s when docked, longer when rising. While it burns the lower third of the envelope is one value brighter from inside. There is no gradient halo; the light on the ground is the one `PointLight` that is there today.
- The docked balloon bobs by at most 2 cells and leans at most 2 cells with the wind (`WindField`), its mooring ropes hang in steps, its shadow is an ellipse with a hard edge in #121628 that shrinks a little as it rises. It stands still with Reduce Motion and on Low. It is as large as today, and the prompt, the reach and the map icon do not change.

**The flight**

- It lasts 2.15 s as today and begins closed: the first frame is a full bank of clouds, opaque from edge to edge, because the new world already lies beneath it. The bank parts from the middle within 0.25 s, the flight plays, and at the end the nearest clouds sweep past and open on the world within 0.35 s. No frame shows the world before that.
- Everything is drawn in whole cells of `CellGrid.For(width, height)`. The sky has six bands joined by ordered dither, in one set of colours each for day, dawn and dusk, night and rain, chosen by the hour, the night and the rain the call already hands over. A pixel sun with a ring of dither or a pixel moon by its phase, stars at night in groups.
- **Descending:** a strip of land rises from the lower edge in three depths that move at different speeds: far mountains and coast, a winding river between forests, and a village with roofs and paths, whose windows are lit at night. **Ascending:** that land sinks away, and Skyhaven comes down from the upper edge: a floating island with a green rim, a cliff with roots and hanging rock, a thin waterfall that ends in mist, roofs and a tower on top. Both pictures are painted by classes named after what they show, the village of roofs you can tell apart, the island in the colours of `resources/maps/skyhaven.json`'s place.
- Clouds stand in three depths as clusters with a flat base, a lit top and a blue-violet underside; the nearest pass in front of the balloon, large and few. The wind is drawn by what moves: clouds, pennant, ropes and a flock of three birds by day. The vertical lines go. Rain falls as short steps of cells.
- The player's own hero stands in the basket, seen from the front, with the look and the armour they wear, one hand on the rim, eyes blinking as everywhere. The basket's wall covers them to the chest. The hero's picture comes from the same rig painter as the figure in the world; nothing of it is drawn by hand here.
- The balloon moves with weight: when rising it dips 2 cells first, then climbs with ease-in-out from 72 % to 34 % of the height; when descending it comes from 30 % to 66 % and settles. It sways at most 3 cells. The envelope leans against the acceleration by one cell.
- The caption stands on a plate drawn by `HudPlate.Draw` at the lower edge, enters and leaves as rule 8 says, and keeps its two texts `interact.airship_ascending` and `interact.airship_descending`.
- **Reduce Motion:** the same pictures without parallax, dip, sway and sweep; the bank fades instead of parting. **Low:** no parallax and no birds, the clouds of two depths only. **Reduce Flashes:** the burner burns steadily.
- The still pictures are painted once per flight and window size, at most one a frame while the bank is closed, so that no frame of the change of world gets longer than today's by more than 2 ms on the capture machine; say what you measured. They are released when the flight is over. A frame of the flight allocates nothing.

**Who does what**

- One class knows the time line of the flight (a pure function of the time left, the direction and the settings) and draws nothing; one composes; one each paints the sky, the land, the island, the clouds and the balloon. `AirshipFlightCutscene` ends as the composer or goes.
- `HudOverlayRenderer` belongs to prompt 175: only the one call may change, with the arguments the flight now needs. `SkyCloudRenderer` keeps its cloud puffs for the hub.

## Tasks

1. Take the captures named below before you change anything.
2. Move the toolkit first, in a commit of its own, with the title's captures compared.
3. Build the balloon, then the flight, each commit green.
4. Take the captures again at High and Low and film strips of both directions, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/a-balloon-worth-boarding/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
5. Update `docs/art/menu-ui.md` where it names the toolkit, and the art documents that describe the balloon.

Captures:

- `airship_flight`, the docked balloon in both worlds by day, at dusk and at night, `menu_start_out` and one more title capture, before and after: English and Vietnamese at 1280x720, English at 1600x900, with GRAPHICS_QUALITY=high.
- New scenarios with a frame series: the flight up and down, by day and at night, one in rain, one with Reduce Motion, one on Low. A hero in full armour is in the basket in at least one.
- A film page: the balloon docked and in flight, with and without the burner, in solid black, and the bank of clouds at 0, 60, 120 and 250 ms.

## Tests

- The first frame of a flight covers every cell of the window with an opaque colour, at 1280x720, 1600x900, 1920x1080 and 3440x1440, and so does every frame until the last 0.35 s.
- The time line: closed at the start, the balloon's place and the depths at five moments in both directions, everything gone at the end; with Reduce Motion no place changes.
- Neighbouring bands of the sky are joined by dither: no row in the middle of the sky jumps by more than one band.
- The docked balloon and the one in flight are the same cells (compare what both paint into a cell raster).
- The moving parts and the stills allocate nothing per frame after the first (`AllocationProbe`), and at most one still is painted a frame.
- The menu's own tests stay green without change apart from namespaces.
- `TowerHudTests` 92 to 116 stay green: a flight between the hub and the Overworld, none into an arena.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): one effect, one class, named after what it shows. A class that only answers when and how strong is apart from the one that draws. No new partial file of a large type.
- A rule or number stands in one place. No forwarding member, no fallback and no setting for an older version.
- Draw from what the client already receives: no wire, server or balance change.
- No allocation per frame, no new package, no new project, no picture painted by hand.
- Decoration that needs chance takes it from a hash, never from the public world seed.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when the rule it covers is broken; say how you tried it.
- [ ] The title's captures are unchanged after the move of the toolkit.
- [ ] Frame figures before and after are in the pull request, also the longest frame of a change of world.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A flight one can steer, a queue at the dock, a longer film.
- The cut to towers, rifts and arenas.
- The sky of the hub and the sound of the flight.
