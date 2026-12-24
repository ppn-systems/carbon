# 142 — Houses with a front and lit windows, paving that is laid, ledges that are rock

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/ChunkGeometryBaker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/CliffBaker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/RoofRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/RoofRenderer.Drawing.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/FacadeRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/RoofSurfaceRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/SmartStructureBaker*.cs`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

The village is the flattest place in the game: a red striped rectangle for a house, featureless slabs at night without one lit window (village_temperate.png, village_night.png). The plaza where every player starts repeats a 2x2 slab grid. A ledge is a brown pipe like a fence rail and breaks open where a diagonal meets a side (lush_plains.png, mount_horse.png).

Found by looking at captures of master `7c9afba8` at 1600x900 on High, and by reading the code. Several prompts of this look run at the same time and share no file on purpose: keep to your paths, append to shared lists instead of reordering them, and merge `origin/master` before the last gate.

## The look

Ten rules every prompt of this round follows. Prompt 138 writes them down as `docs/art/look.md`.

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
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new full-screen pass, no new draw call per frame, at most +0.3 ms CPU p50 per prompt on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change. Edit only your own paths; scenarios.txt, the localization files, catalog.cvg.json and docs/art get only your own appended lines. WorldSceneRenderer.cs belongs to prompt 146; others may change only the one call line their prompt names. Start from a master that already holds the branches your prompt names. English and Vietnamese at 1280x720 must fit.

## Decisions

The owner's coordinator decided the following. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the PR.

- House front: end the roof at y1 - 0.95 tile and draw the front in the freed strip. Material by roof style: Shingle and Thatch = plaster #D8C39A with beams #5A3B24 every 32 units; SnowSlate and Metal = stone #8C909A with mortar #62666F; FlatClay = clay #C99A63. Plinth 3 units #3A2A1E. Footprint, door place, cut-away and fade rules stay the same.
- Windows: one per 2 wall tiles, never over the door or the sign. Frame 12x12 units #3E2716, glass #2B3A55 with a 2-unit diagonal glint #8FB4D8, cross bar 2 units, sill 14x2 units. When night is over 0.35 the glass is #FFC66B with core #FFE6A8 and the present centre light of the room moves to the windows (at most 3 per house, radius 56, intensity 0.55, #FFBA68). One window in five stays dark, by hash.
- Roof: shingle rows 6 units high instead of lines; every second row is shifted 4 units; each shingle has a 1-unit lower shade; ridge cap 2 units with a light side; eave shadow 4 units black alpha 85 over the front. The lit half faces north or west.
- House shadow: one skewed quad from SunShadow.State, length 28 units x state length, #121628 at alpha 70 x its opacity. Low: a fixed 5-unit strip as now. Chimney smoke becomes 3 square puffs, 4 to 8 units, rising 24 units in 2200 ms.
- Night value and sun state reach RoofRenderer through its two calls in WorldSceneRenderer.DrawRoofs, the only lines this prompt changes there.
- Stone floor: group the 16-unit cells by a world hash into slabs of 16x16, 32x16 and 32x32 units that also cross tiles inside a 2x2 tile block, so no grid is visible. Four values: base x0.92, 0.97, 1.0, 1.05, base #8E939C. Highlight 1 unit at top and left only, shade 1 unit at bottom and right. 6 % of slabs have a 3-step crack #5C616B, 5 % a moss patch #56704A.
- Edge of paving: 2-unit curb #5C606B, 1-unit light on north and west; on sides that touch grass, 2 to 4 tufts #4F8A45 with tips #7BB85C reach 2 to 6 units over the slab.
- Everything baked that stands (stalls, boards, chests, pillars, stations): a stepped contact shade under its foot, 0.9 x its width, two steps #121628 at alpha 90 and 45. Walls: a 3-unit band alpha 70 and a 4-unit band alpha 35 on the ground south and east of them.
- Ledge, south and diagonal faces (CliffFaceHeight 14 stays): columns 6 to 10 units wide by hash, alternating base and base x0.85, each with a 2-unit lit left edge and a 2-unit dark right seam; short ledges 2 units high on half of them instead of the two full bands. Lip: tufts of the upper ground 4 units wide hanging 2 to 6 units over the edge. Foot: 2 or 3 stones 4x3 units per tile and a stepped shade 6 units alpha 90 then 6 units alpha 40.
- East and west sides: 11 units wide instead of 7, same columns, edge jagged by 2 units. Where a diagonal meets a side, draw a corner block. Collision and topography do not change.
- Colours: move the hard-coded fallback cliff palettes out of GetCliffPalette; without art one neutral stone palette is enough.
- Split first: CliffBaker out of ChunkGeometryBaker.cs, FacadeRenderer and RoofSurfaceRenderer out of RoofRenderer.Drawing.
- Limits: at most 150 quads per visible house; ledges and floors are baked and cost nothing per frame.

## Tasks

1. Do the split first, as its own commit without any change of look, and prove it with an unchanged capture or the existing tests.
2. Build every decision, in an order that keeps each commit green.
3. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after: village_temperate, village_desert, village_snow, village_swamp, village_night, village_roof_near, village_roof_in, spawn_day, spawn_dusk, lush_plains, mount_horse, macro_spawn. Tests: every cliff mask pair leaves no uncovered span; a house has no window over its door; floor slabs agree across chunk borders. It shares no file with prompt 141; both use ChunkGeometryBaker, so the fields and CornerColor in the other partial must stay as they are. Put pairs that show the result under `docs/screenshots/village-and-ledges/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
4. Update the documents that describe the changed look, and both languages for each new text.

## Constraints

- One responsibility per class. Split a large type into types with names of their own, not into more partial files. A rule or number stands in one place.
- No path, field, fallback or setting stays for an older version.
- No allocation per frame, no new package, no picture painted by hand, no wire or server change.
- The Low preset costs no more than before. Reduced motion and reduced flashes are respected; the setting `ReduceMotion` comes with prompt 138. Before it is on your base, read the value through one property that defaults to off.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each rule and limit a test can show has one that fails when it is broken; the look is shown by capture pairs you looked at.
- [ ] Frame figures before and after (`CARBON_FRAME_STATS=360`) are in the PR.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the other prompts of this look own (138 to 151).
