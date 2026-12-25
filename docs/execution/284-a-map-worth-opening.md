# 284 — A map worth opening

> **Type:** feat
> **Scope:** desktop
> **Depends on:** 240, 264
> **ADR:** none (no wire, stored or server change)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Minimap/**`
> - `desktop/Carbon.Desktop.Hud/Party/PartyMapMarkers.cs`
> - `resources/art/biomes/sky_abyss.cvg.json` (one colour)
> - `resources/localization/en.ini`, `resources/localization/vi.ini` (one legend line)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/**`, `docs/screenshots/284-*/**`, `docs/art/hud-ui.md` (the world map line)
> - Caller edits only: `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs`, `Elements/MinimapElement.cs`, `Elements/HudColumn.cs`, `Windows/WorldMapWindow.cs`, `Codex/**`

## Context

Read in master and seen in captures of the Vietnamese client (`worldmap_*`, `party_map`, the `rift_*` set); nothing was built for this prompt.

- **It looks unfinished.** Unexplored ground is one flat fill (10,14,22) with the chunk grid over it. In `worldmap_snow` it is two black bars of 44 and 100 px. `WorldMapTerrainPainter.DrawFogEdges` lays four straight stripes along each chunk side. `WorldMapAtlasCache` also dims every chunk that is no longer streamed (176,184,198), which adds a second straight seam.
- **The land says little.** One texel is one tile (`MinimapPalette.BakeChunk`): flat biome colour, a shore line, darker canopies, buildings. A height step is a 1-tile line, so in `worldmap_open` long straight lines cross the meadow and read as drawing errors. The chunk grid (from 2.5 px per tile) means nothing to a player.
- **The hero is small.** `WorldMapPlayerMarker` is a white 16 x 18 arrow, lost on snow and among dots; panned away, nothing points back. The minimap draws a second arrow of its own (`MinimapRadarWidget.GetArrow`, `MinimapOverlayPainter.DrawPlayerArrow`).
- **Marks lie on each other.** `WorldMapLabelPainter` centres names under their marks without looking at anything: the village name ends under a trader dot, a dot covers the village sign, the death cross lies on the forge. A party member is a cyan diamond without a name; the Treasure pin is a cyan diamond too. A village sign is `DrawHomePin`, the shape of the player's Home pin.
- **Chrome.** The status strip (`UiPalette.GlassWindow`, alpha 244) lets a little of the land through, so it shows in it as steps. The cream scale bar lies on the map: about 1.2 to 1 on snow.
- **In a rift room** the void is the largest and brightest thing of the screen: `sky_abyss` has `minimapColor` #60A5FA.
- **The far zoom asks for more than the atlas holds.** `WorldMapUiState.MaxRadiusTiles` is 640; on an 888 px wide plot the view is then more than 64 chunks wide (`WorldMapAtlasCache.RingSize`). Two explored chunks share a slot and evict each other every frame. (Computed, not seen.)
- **Stored:** a chunk keeps RGBA pixels and biome ids in the `.cmap` file (`ExploredChunkSnapshot`, `FileVersion` 1).
- `macro_spawn` is the world under the capture switch `CARBON_MACRO_VIEW`, not a map; it is not part of this.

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
10. BUDGET. Zero allocations per frame, no new full-screen pass, no new draw call per frame. A frame is budgeted in draw calls, vertices and bytes (`tools/screenshots/frame-budgets.json`); milliseconds only compare two builds on one machine, each run three times. Low draws static shapes only.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the pull request.

- **D1, a map picture is made when it is shown.** The stored chunk keeps what it keeps, and the file version stays: nobody loses an explored map. A pure class turns ground pixels, biomes, the chunk's place and which of its eight neighbours are explored into the 32 x 32 picture that is uploaded; both maps upload only through it. Chance comes from a hash of the tile, never from the world seed. The slot of an atlas also remembers the neighbours it was made with. `MinimapPalette` becomes the colours (the codex uses them too); baking a chunk is a class of its own.
- **D2, fog ends in clusters.** Unexplored is a dark plate #0B0F18 with clouds of 4 px cells in #131B2B, lit #1C2740 on top and left, in clusters of 24 to 56 px with bare plate between, held to world places. Explored land that borders it is eaten by a ragged edge of 2 to 6 tiles in blocks of 2 to 3, with a one-tile rim #2A3448; corners included. Clouds drift 2 px/s. `DrawFogEdges`, the dimming tint and the chunk grid are deleted. The minimap shows the bare plate where nothing is streamed and counts every neighbour as explored, so it has no clouds and no ragged edge.
- **D3, small signs in the land**, in the map's own cells (one tile), lit from the upper left, three values of the ground's hue: tree crowns 5 x 5 (forest, jungle, blossom), pines (tundra), peaks 7 x 5 with a snow cap (alpine), dune arcs 6 x 2 (desert), tufts (plains, savanna), reeds (swamp), crags (mesa, ash), waves 5 x 2 (water, denser near the shore). One cluster of 2 to 5 signs in about every 12 x 12 tiles, none in many; never on a building, a road, a shore line or the fog's rim; never cut in half by a chunk's edge. A sign keeps one tile from that edge, because shore and road of the next chunk are not known there. At the far zoom they read as a calm tint, not as flicker: lower their contrast if not.
- **D4, ground.** A ledge is a rock band: a lit lip of one tile and a shade of two, broken into teeth, in a browned value of the ground. `sky_abyss` takes `minimapColor` #1B2036, and the built-in fallback colour in the code the same. Both show on chunks baked from now on; say so in the pull request.
- **D5, one hero mark for both maps.** A stepped, notched arrow (22 px on the world map, 16 on the minimap) in ember #D67A3E with a lit half #F6B26B and a 2 px outline #0F172A, over a square ring of cells #ECF0F5 that grows from 10 to 22 px radius and fades, every 1.6 s. Opening the map, one ring closes from 48 px onto the hero in 0.4 s. When the hero is outside the plot, an ember arrow on the rim points to them. Reduce Motion, Reduce Flashes and Low: a still ring at 14 px, no closing ring, no drift. The old two arrows are deleted.
- **D6, one layout for marks and names.** Marks are placed by rank: hero, the guiding or chosen pin, quest and party ping, boss, party, village (and shrine, cave, balloon), other pins and the death cross, traders, smiths and other people, monsters. A mark stays at its true place; the higher rank lies on top and its name is placed first. A name takes the first free place below, above, right or left of its mark, and is left out rather than laid on a mark or another name. It works from fixed buffers. On the world map below 6 px per tile, trader and smith marks within 24 tiles of a village sign are not drawn: the sign stands for them. The village sign is a cluster of two roofed houses in cells, 16 x 12, roof in today's village colour, unlike any pin. A party member is a round head-and-shoulders mark, has a name and a legend line.
- **D7, chrome.** The world map's plot and the minimap have one rim: #0F172A outline and 3 px brass, #E0CA98 on top and left, #8A744A on bottom and right; the minimap keeps its round shape, ticks and north badge. No compass rose, no ornament. The status strip is opaque #0B0F18 and the scale bar with its figure moves into its right end; the readout ends before it.
- **D8, the far zoom stays within the atlas:** the view never covers more chunks in either direction than the ring holds, whatever the window's size. The kept radius stops there too, so the next step in answers at once.
- **Budget.** At most 16 chunk pictures are composed and uploaded per frame on the world map, nearest to the middle of the view first (24 today; 3 on the minimap, as now); fewer if 16 cost more than 2 ms of a frame; one reused buffer; no new texture and no copy of the explored land in memory.

## Tasks

1. Before any change: take `worldmap_open`, `worldmap_village`, `worldmap_snow`, `worldmap_pins`, `party_map`, `rift_room`, and two new scenarios, the farthest zoom and a view panned away from the hero, each new one beside its kind in `scenarios.txt`. Record frame figures with `CARBON_FRAME_STATS=360`, three runs in the world and three with the map open.
2. Tests first, red on the old code, for D8 and for the fault of D6 (a village name beside a trader and a pin).
3. D1 with no change of a single pixel, proved by a test; then D2 to D7, each its own commit that deletes what it replaces.
4. Take the captures again at High and Low, in both languages for the pins and the party, plus a village and a forest minimap; look at them with the Read tool and improve until the map is beautiful and clear, not only correct. Pairs before and after go to `docs/screenshots/284-a-map-worth-opening/` as JPEG, at most 12 files and 200 KB each.

## Tests

- The composed picture is the same for the same inputs; with all neighbours explored the fog touches no tile; with one missing, the edge is 2 to 6 tiles deep there and nowhere else; two neighbouring chunks meet without a step.
- No sign lies on a building colour, a road, a shore tile or outside its chunk.
- A chunk that is baked again and a neighbour that becomes explored make the slot upload again; nothing else does while the map stays bound.
- No two names overlap, and no name overlaps a mark, at three zooms with a crowded village.
- With Reduce Motion, or on Low, the hero mark and the clouds are equal at two times.
- At the farthest zoom no two visible chunks share a slot, at the smallest and largest window.
- The open world map and the minimap allocate nothing per frame in steady state.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): composing, fog, signs, hero mark and placement are classes of their own; a rule stands once; more partial files are not a split. At most seven constructor parameters; do not lengthen the long `Render` lists, pass what the look needs as one value.
- Old code and its tests go in the commit that replaces them. No forwarding member, no `Obsolete`, no interface with one implementation, no reader for an older format.
- Draw from what the client already has: no wire, server, stored-form or balance change. Pins, keys, zoom steps and clicks behave as before, but for the limit of D8.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when its rule is broken; say how you tried it.
- [ ] `git grep -nE "DrawFogEdges|GridMinPixelsPerTile|DrawPlayerArrow|GetArrow" -- desktop tests` finds nothing.
- [ ] `ExploredMapSnapshot.FileVersion` is 1 and a file written before the change opens with all its chunks and pins.
- [ ] No type touched in `Minimap/**` has more than 300 lines (`MapPinGlyphs` and `MinimapRadarWidget` are near or over it today).
- [ ] Frame figures before and after are in the pull request: the median CPU p50 of the three runs grows by at most 0.3 ms on the same machine, no new draw call per frame.
- [ ] The captures of task 4 are linked; in each, the hero is the first thing the eye finds.
- [ ] No existing assertion got weaker; the pull request lists each changed test with its reason, what differs from this prompt and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/art_entries.py
tools/ci/verify.sh --merge-master
```

## Out of scope

- Telling unexplored from unstreamed land by new data, sharing maps or pins, new pin or landmark kinds, fast travel from the map.
- Names over figures in the world, the macro view, the side panel's layout, the codex pages.
- Faults you find: list them in the pull request, do not repair them.
