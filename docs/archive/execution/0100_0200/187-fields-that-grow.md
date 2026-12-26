# 187 — A field of soil and crops instead of a wall of crates

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 134, 149
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/FarmPlotRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Farming/FieldSoil.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Farming/CropArt.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Farming/CropPainter.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Farming/SprinklerSpray.cs`
> - `desktop/Carbon.Desktop.Abstractions/World/Farming/FarmPlotView.cs`
> - `desktop/Carbon.Desktop.Abstractions/World/Farming/FarmPlotStore.cs`
> - `resources/art/structures/farm_plot.cvg.json`
> - `tools/screenshots/Carbon.ScreenshotTool/CropSheet.cs`
> - `tests/desktop/**`
> - `docs/farming.md`
> - `docs/art/**`
> - `docs/screenshots/**`
> - `tools/screenshots/**`

## Context

A field is 10 to 60 plots that a farmer looks at for hours, and in the capture `farm_field_sun` it is a wall of 24 crates: `resources/art/structures/farm_plot.cvg.json` draws a brown box (#8B5E34 with an edge #4A3120) round every tile. Read on commit 3413f824 (master with the approved branches). Prompts 134 and 149 are on master, so this package can start now.

`FarmPlotRenderer` draws crops from circles and thin lines without an outline, at the three places (9,16), (23,17) and (16,27) of the tile. The first stage is the same green V for all six crops (wheat, carrot, potato, tomato, pumpkin, moonflower), so a player cannot see what was sown where. `FarmingRules.StageOf` has three growing stages, each a third of the growing time, and nothing changes on screen in between. The plants sway on a sine of 0.6 units that no pixel shows, while trees and grass move with the wind.

A watered plot shows a blue dot at (27,6) and a slightly darker inner box: water is a sign on the crate, not wet earth, and a field half watered must be read tile by tile. A sprinkler throws 24 smooth circles. This breaks rule 1 of docs/art/look.md (square art pixels, no smooth circle on the ground), and a plot of ripe moonflowers costs about 259 vertices, pumpkins 181, wheat 130 (calculated).

Fault to look at on the way: docs/screenshots/farm_field_sun_vi.png and farm_field_rain_vi.png are almost black-red; the cause is unknown, so take them again and look.

What the client knows and this package may use: crop, stage, watered, minutes to harvest, minutes of water, rain, roof and sprinkler (`FarmPlotView`) and, in `FarmPlotStore`, the seconds grown. The rules of farming, the plates over a plot and the sounds stay, and `FarmPlotRenderer.Draw` keeps its signature, because the hub that calls it belongs to the package `blow-and-fall`: Low is known from `GeometryBatch.MinLineThickness`, which is 0 there. One art pixel is `WildPixels.Of(batch)`, about 1.5 world units; a tile is 32 units; alpha is 0 to 255.

Prompts 139, 144, 146, 183 and 185 land while this one runs: keep to your own files and merge `origin/master` before the last gate.

Found by looking at captures and by reading the code of master and of the open branches. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

Notes on the paths:

- `desktop/Carbon.Desktop.Rendering/World/Farming/FieldSoil.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Farming/CropArt.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Farming/CropPainter.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Farming/SprinklerSpray.cs`: new
- `tools/screenshots/Carbon.ScreenshotTool/CropSheet.cs`: new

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

- `farm_plot.cvg.json` fills the whole tile without a frame: soil #6B4426 with three furrows #4E3019 and ridges #8A5F3A that run from edge to edge at the same heights in every tile, so that plots side by side become one field.
- `FieldSoil` draws what depends on the neighbours: a ragged rim two art pixels wide in #4E3019 and #8A5F3A only on sides without another plot, and up to four clods per tile, placed by the tile hash.
- A wet plot is dark as a whole, #1E1410 with alpha 110 over the tile, joining wet neighbours without a seam, with three sheen cells #9DB7D0 at alpha 60. In the last minute of its water (`WaterMinutes` at most 1, and neither rain nor a sprinkler keeps it wet) only the middle 20x20 units stay dark, and the blue dot goes.
- `CropArt` holds six crops in four stages as static tables of blocks (column, row, columns, rows, colour index) with an outline #141824 and three values, and `CropPainter` draws them with `WildPixels` at the three places of today. All crop methods of `FarmPlotRenderer` are deleted; it stays the entry that finds the plots in view.
- Stage 0 shows three seed mounds of 4x2 art pixels for its first half and then a sprout of 3 to 5 pixels that differs for each crop. Stage 1 is 7 to 9 pixels high, stage 2 is 10 to 13 with a flower or unripe fruit.
- Ripe means harvest colours and an outline that is readable in solid black: wheat ears #E6B84A, #B8862E and #F6DD8C that hang, carrot shoulders #E8822E out of the soil, potato blossom #D9C8F0 and a tuber #B98A55, a staked tomato with three fruits of 3x3 in #D8433A, a pumpkin of 9x7 in #E07B28 and #B85A1C, a moonflower of 7x7 in #CFE0FF with a core #FFF3B0.
- Halfway through a stage the plant is one art pixel taller: `FarmPlotView` gets `StageShare`, the fraction of grown x 3 / growing time that `FarmPlotStore` can already compute (0 when ripe), so that a field changes every sixth of its growing time. It comes from what the client already receives; nothing on the wire changes.
- The upper rows of a plant move one art pixel while `WindField.Gust` at the plot is above 0.5, neighbours one after the other as the gust passes. This is nature's sway of at most 2 pixels and stays with ReduceMotion, and on Low the plants stand still.
- `SprinklerSpray` replaces the 24 circles by eight jets of three cells (1 to 2 art pixels, #BFD4E6) at fixed places on an arc from the head to the edge of the watered ground; the cells light up one after the other outward, alpha 40 to 200 in 600 ms, jets in turns. No cell moves, so ReduceMotion needs no other form, and Low shows all cells steady at alpha 120.
- The order is soil, wet, crops from north to south, spray, and figures stay above the field as today. Nothing in the field flashes, so ReduceFlashes changes nothing.
- The budget is at most 14 blocks for a plant, 200 vertices for a plot inside a field and 48 more for the rim of one that stands alone (130 to 260 a plot today, calculated). A field of 60 plots stays at or below 12,500 vertices, culled as today, with 0 bytes.

## Tasks

1. Take the captures named below before you change anything.
2. Build the decisions in an order that keeps each commit green; the old copy goes in the commit that replaces it.
3. Take the captures again from the same scenarios at High and Low, and film strips for every motion, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/fields-that-grow/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update the documents that describe the changed look, and both languages for each new text.

Captures:

- farm_field_sun and farm_field_rain, before and after: English and Vietnamese at 1280x720, English at 1600x900, with GRAPHICS_QUALITY=high (the default under xvfb is Low).
- New scenarios: farm_field_low (the field of farm_field_sun with CARBON_GRAPHICS_QUALITY=low) and farm_wind (the same field with CARBON_CAPTURE_FRAMES=8, frames 1/15 s apart).
- New film page crops of tools/screenshots/filmstrip.sh (`CropSheet`, registered with one line in `ArtShowcaseRunner`): six crops by mounds, sprout, stages 1 and 2 with their taller half and ripe, once in colour and once in solid black; a wet, a drying and a dry field of 3x3; a gust in four pictures; the spray at 0, 200 and 400 ms; the Low forms.

Tests:

- Every crop has a picture for all four stages; a crop added to `CropKind` without one fails.
- All pictures differ in solid black, the six sprouts too.
- `StageShare` is 0 at the start of a stage, 0.5 half way, never 1, and 0 when ripe, through rain, drying out and a new harvest.
- The rim stands only on sides without a plot in all 16 neighbour cases, and wet plots join without a seam.
- The last minute of water shows the small dark middle, the minute before it and a plot under rain or a sprinkler the whole tile.
- Cells are whole art pixels on the grid and stay inside the tile.
- With gust 0 the picture is the same at every time, above 0.5 only upper rows move one pixel, and on Low nothing moves.
- The cells of the spray keep their places at every time and change only their alpha, on Low not even that.
- At most 14 blocks per plant, 200 vertices per plot and 248 for a lone one, 12,500 for 60 plots, and 600 frames allocate 0 bytes (`AllocationProbe`).
- Unchanged and green: `FarmPlotStoreTests`, `FarmStatusTests`, `FarmRepeatTests`, `ScheduledRainTests` and the art validator; a test that counts today's shapes of a plot changes on purpose and is named in the pull request.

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

- Tall crops that hide a figure's feet, and the picture of the sprinkler itself.
- Arm clips and events for sowing, watering and harvesting: the client learns only its own.
- Farming rules, the plates over plots, sounds and seed icons.
