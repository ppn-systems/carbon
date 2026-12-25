# 243 — The anvil is worth watching

> **Type:** feat
> **Scope:** desktop, resources
> **Depends on:** 177 (the forge and repair windows with their larger stage)
> **ADR:** none (ADR-024 keeps its rule: the picture shows a result and never decides one)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Effects/ForgeEnhancementVfx.cs`, `desktop/Carbon.Desktop.Rendering/Effects/RepairVfx.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/Forge/**`
> - `desktop/Carbon.Desktop.Hud/Crafting/**`, `desktop/Carbon.Desktop.Hud/Repair/**` (the stage and its calls only)
> - `resources/art/**` (hammer and anvil only)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`, `docs/art/look.md`, `docs/screenshots/243-*/**`

## Context

Forging is the moment for which a player has collected for hours, and it has the oldest picture of the game (captures `forge_charge`, `forge_success`, `forge_nochange`, `forge_downgrade`, `forge_destroyed`, `repair_work`, `repair_done`). `ForgeEnhancementVfx` (469 lines) draws a hammer from two lines and a polygon, sparks as thin lines, a success as smooth yellow circles with twelve rays, a loss as a flat red square over the stage with smooth cracks, a broken item as spinning triangles that have nothing to do with the item. One class keeps the time, decides the phases, raises the sounds and paints. `RepairVfx` (258 lines) borrows its static methods.

Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

## The rules of the look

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

- **The stage is a small place, not a box:** the dark back wall of a smithy with one warm light from the forge on the left, an anvil on its stump, the item lying on it. Everything stands on the pixel grid of the item art.
- **The hammer is art** with an outline and three values, drawn in few fixed poses: raised, falling, struck, lifted. It hangs a moment before it falls. On the hit the item dips one cell and the stage shakes one cell.
- **The charge tells the tension:** three blows, each brighter. The item heats from its edge inwards (dark red, orange, pale yellow) inside its own shape. Sparks are single cells that fly in an arc, bounce once on the anvil and go out.
- **Success:** the heat bursts into a ring of cells, the item rises four cells and turns to its new sheen, a short rain of gold cells, and the new level appears at the stage in the text of the window. At +10 and above the light takes the colour of the item's forge sheen.
- **No change:** the item cools to its colour, one puff of grey smoke, the hammer rebounds.
- **One level down:** a jagged crack of dark cells runs through the item in three steps with a glow inside, then closes; the item loses its old sheen. The stage darkens at its edge; no red square.
- **Broken:** the item bursts into six to ten pieces cut from its own picture, which fall on the anvil and the floor and stay until the effect ends. Smoke and one last ember.
- **Repair** uses the same place: short quick blows, no heat, the scratches of the item close; done is one cool glint along its edge.
- **Timing and sounds stay:** three blows of 0.3 s, 1.6 s for the outcome, the same sound cues at the same moments, the same events for the window (`IsActive`, `HidesItem`, `PlayingOutcome`, the serial of the server's answer).
- **Reduce Motion:** no shake, no rise, no flying pieces; the item changes in place. **Reduce Flashes:** no bright burst, half the light. **Low:** fixed poses and at most eight sparks.
- **Classes:** one that knows the phases and the time and nothing of drawing; one for the hammer's pose; one painter each for the place, the sparks and every outcome; repair and forge share them by composition, not by static methods of each other.

## Tasks

1. Take the captures named above before you change anything.
2. Tests for the phases on the old code, then take the timeline out of the painter.
3. The place, the hammer, the charge, the four outcomes, repair. Look at a film strip of each (`tools/screenshots/filmstrip.sh`) and improve.
4. Tests: at every step of time everything stays inside the stage; the pieces of a broken item cover its shape once; no allocation in a frame; Reduce Motion and Low do what is written.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111); more partial files are not a split. Old code goes in the commit that replaces it.
- Only cosmetic: no wire change, no server change, no new package.
- `scenarios.txt`: put new lines beside their kind, never at the end of the file; names have at most 18 letters.
- Beside this prompt may run 240 (crafting windows) and 237 (texts): keep your edits in the windows small.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Captures before and after of all seven scenes in English and Vietnamese, and a film strip of each outcome, looked at.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows frame time and draw calls of `forge_success` before and after, what differs from this prompt and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The windows around the stage (177), enchanting, gems, new sounds, odds.
