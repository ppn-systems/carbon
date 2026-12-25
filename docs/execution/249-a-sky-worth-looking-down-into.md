# 249 — A sky worth looking down into

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 184, 216; beside it lands 254 (the sky and its light in parts)
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/SkyCloudRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Sky/**`
> - `desktop/Carbon.Desktop.Rendering/World/Flight/**` (only what both use, moved or shared)
> - `desktop/Carbon.Desktop.Rendering/Cells/**`
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldEffectsPass.cs`
> - `tools/screenshots/**`
> - `tests/desktop/**`
> - `docs/art/**`
> - `docs/screenshots/**`

## Context

Read on master ffc0319e; nothing was built for this prompt. Check each statement before you act on it. Where the code differs, keep the intent and say so in the pull request.

Skyhaven is the first place a new player walks through, and its islands float over an open sky. All of that sky, and the small life above meadows everywhere else, is one static class, `SkyCloudRenderer` (931 lines):

- Clouds are heaps of smooth radial gradients, up to nine for one puff, in a world made of square pixels.
- The rock below an island is a row of gradient triangles that melt into haze: no outline, no light from one side, no layers.
- A waterfall is three rectangles, one narrower than the other, with moving bars; the rainbow beside it is three short slanted lines.
- Stars are smooth circles with thin crosses; birds are two thin lines; petals are thin lines; motes and fireflies are smooth circles.
- Eight kinds of things with some fifty colours, one long list of ten view parameters handed from method to method, and `SampleTile` of the generator asked anew every frame for each visible tile and for each tile around each cloud, several times over (wash, stars, two layers of clouds, birds, underside, waterfalls).

Prompt 216 drew the same sky for the flight in cells: `CloudBank`, `CloudCluster`, `FloatingIslandPainting`, `CellHash`, `GeometryCellCanvas` and their neighbours. One flies over a pixel sky and lands above a smooth one.

Prompt 254 (branch `refactor/254-the-sky-and-its-light-in-parts`, approved, lands first) splits the light of the sky into `WorldSky`, `SkyLight`, `SceneSky`, `SkyFrame` and others and changes `WorldSceneRenderer` and `WorldEffectsPass`. Look at that branch before you choose where a thing stands; 256 (roofs) follows it in the same two files. Keep your edits there to the calls.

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

The owner's coordinator decided the following; do not ask, and do not widen it. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the pull request.

**One sky**

- The town's sky and the flight's sky are one family: the same cloud shapes, the same palette by hour (day, dawn and dusk, night), the same rock. What both need is one part that both use, not a copy.
- **Depth.** Three layers of clouds far below: the farthest small, pale and slow, the nearest large with three values, lit from the upper left, flat below. They drift with the wind and shift with the camera as today. They come in banks with open sky between them, and never lie over land.
- Between the clouds the view goes down: far below, in one or two muted values, a few shapes of the land one came from (a coast, a river, a wood), so slow against the camera that the height is felt. Nothing there competes with the island.
- **The rock below an island** has a body: a lip of earth with grass or snow hanging over, then two or three steps of broken rock that grow narrower, lit left, shaded blue-violet right, an outline, and at the lowest step a few loose stones that float and rise and sink by one cell. Roots, vines and crystals by biome, in groups. It still follows the edge found from the world and never from the view, also at corners.
- **Waterfalls:** a sheet of cells that breaks up on its way down: closed at the lip with a line of foam, then strands, then drops, then a spray that drifts off with the wind. Neighbouring tiles make one fall, not several beside each other. On a clear day a pale bow of cells stands in the spray.
- **Stars** are single cells in three sizes of light, a few of them twinkle; a band of denser stars crosses the night. Now and then a shooting star as in the menu, with Reduce Motion never.
- **Birds** are figures of a few cells with three pictures of a wing beat, in loose flocks that turn, glide and rest from beating.
- **Above the ground** petals, motes and fireflies become cells: a petal turns over while it falls, a firefly glows and goes dark for a while instead of pulsing evenly. Their places, numbers and lights stay about as they are.

**Who does what**

- One class per thing drawn, each with its own colours; the view (bounds, camera, time, hour, rain, tile size) is one value handed to all. What is computed (where a cloud is, the shape of a rock, the phase of a wing) is a pure function or small value apart from the drawing. `SkyCloudRenderer` goes.
- **Where the sky is open is asked once.** The edge, the open sky and the falls of a chunk are found once when the chunk becomes visible or its tiles change, not each frame; a table of fixed size holds them. No allocation per frame.
- Low draws one layer of clouds, the rock without loose stones, the closed sheet of a fall; no birds, petals and bow. Reduce Motion: clouds drift, stones and vines stand still.

## Tasks

1. Scenarios first, captured on the old code: the town's south edge at 11, 18 and 23 o'clock, a waterfall by day, an edge in snow, a corner of an island, a meadow in the lowlands by day and by night. Names of at most 18 characters, not at the end of the file.
2. Tests first where they can be red: the rock under an edge does not change with the view; a fall of three tiles is one sheet; no cloud over land; everything lies on the pixel grid; a frame of the town allocates nothing; the generator is not asked while the view stands still.
3. The parts one by one, each with a capture that you look at.
4. A film of twelve pictures of the town's edge over six seconds, looked at for jumps and flicker.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111); no type above about 250 lines; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`.
- Zero warnings, no suppression, no new package, no new project or layer edge, no wire change. The world itself and its generator stay as they are.
- The frame: CPU p50 at the town's edge no higher than before, no new draw call, bytes within the budgets of `frame-budgets.json`.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The pull request shows before and after of each scenario, the film, draws, vertices, bytes and CPU p50 before and after, and what was not run.
- [ ] `docs/art/look.md` or its neighbour says in a few lines what the sky is made of.
- [ ] No existing assertion got weaker; each changed test is listed with its reason.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The coast and sea of the lowlands, weather, the flight's own scenes beyond shared parts, new sounds. Faults you find: list them.
