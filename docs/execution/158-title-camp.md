# 158 — The title scene: a camp under the stars, in the game's own art, from the first frame

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 138
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop/Menu/Backdrop/**`
> - `desktop/Carbon.Desktop/Menu/MenuFlow.cs`
> - `desktop/Carbon.Desktop.Abstractions/Configuration/IGameConfigSource.cs`
> - `desktop/Carbon.Desktop.Networking/**`
> - `desktop/Carbon.Desktop.Ui/Menu/MenuPalette.cs`
> - `resources/art/**`
> - `tests/**`
> - `docs/**`
> - `tools/screenshots/scenarios.txt`

## Context

The first screen of the game is its weakest picture. `MenuBackdrop` means to show the generated world around the spawn, but it needs the structure catalog of a server, and nobody has one before joining a world: at every start the player sees only the stand-in, `MenuBackdropRenderer.DrawSky`. That is eight flat bands, forty dots, two rows of smooth triangles for a forest, a round smooth glow with visible rings and no moon in it, and fireflies that look like dashes. Nothing on it says what the game is.

After a visit to a server the menu shows the other picture, a top-down pan of terrain under a dark tint. It costs a generator, a worker thread, 60 or more baked chunks and four classes (630 lines), and it changes the title screen depending on what the player did before.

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

- One picture for every menu, from the first frame, without a server, a generator or a wait: a camp on a lake shore at night. The generated backdrop, its site search, its camera loop, the chunk baking and the retry go. `IGameConfigSource.TryCreateWorldGenerator` leaves the interface if the backdrop was its only caller outside the networking project; the session keeps what the world itself needs.
- One pixel grid for the whole scene. One cell is `max(2, round(height / 240))` window pixels; every edge lies on it, also of the moon, the ridges and the smoke. Figures and props come from the art catalog at the scale whose art pixel equals one cell.
- Layers from the back, one class each with that one job, composed by `MenuBackdrop`:
  1. Sky: six bands from #0A1024 at the top to #24304E at the horizon, joined by two rows of ordered dither, no smooth gradient. At dusk the lowest two bands warm up to #5A3F4E and #8A5A48.
  2. Stars: about 110 in three sizes (1 cell dim, 1 cell bright, a five-cell cross), in loose clusters with a faint band of dust across the sky; one in six twinkles. A shooting star of 6 to 9 cells crosses the upper third every 25 to 45 s.
  3. Moon: a disc of 26 cells in the upper right with three values and four craters, a one-cell rim light on the upper left and two rings of dithered halo. Thin clouds of 3 to 5 flat puffs drift past, lit on the side that faces the moon.
  4. Mountains: a far range with snow caps lit from the moon's side and a nearer, darker one. Broken, unequal peaks; no repeated triangle.
  5. Forest: two rows of pines, each tree built from tiers with uneven branches, at least five shapes, in groups with gaps. Mist lies between the two rows as three flat bands that drift.
  6. Lake: a calm surface from about 62 % to 76 % of the height with the mirrored colour of the forest, a path of moonlight made of short dashes that shorten and move, and two or three slow ripples.
  7. Camp in front: on the left a tent, a log, a sword and a pack, a campfire with the flame of the game, and the hero seated or standing beside it, turned to the fire, with the player's own look from the profile (a default look before there is one). On the right a cottage of the village with two lit windows, a lantern on a post, a waystone with its blue light and smoke from the chimney. Grass and reeds in the very front, darker than all else, sway by up to two cells.
  8. Light and air: the fire lights the hero, the tent and the ground in a flickering warm pool of flat steps, the lantern in a smaller one; sparks rise and die; fireflies are single cells with a soft step of light around them, in groups over the grass.
- The middle stays calm. Between 27 % and 73 % of the width and from the title down to the last button nothing brighter than #2A3550 is drawn, so title, buttons and panels stay readable without a dark veil over the whole picture. The full-width band layout of the other menus keeps its own scrim.
- Depth: the layers move by 0, 1, 2, 4 and 7 cells at most as the pointer crosses the window, eased over about 0.4 s. Dusk turns into night over the first 90 s and stays night.
- `CARBON_MENU_MOTION=0` and Reduce Motion show the same picture still: no parallax, no drift, one frame of the flame. Reduce Flashes keeps the light of the fire steady.
- Static layers are painted once per window size into a `RenderTarget2D` (or a static mesh, if that is simpler here) and not again; moving parts are quads. A frame allocates nothing and draws at most 2,500 quads. The first frame of the program does not come later than before by more than 20 ms: measure it as `docs/execution/87-client-start-up-time.md` describes, before and after.
- A mod that replaces the art of a prop or of the hero changes the camp too.

## Tasks

1. Take captures of the `menu_*` scenes of `tools/screenshots/scenarios.txt` before you change anything; add a scene for a menu page that has none (profile, options, worlds).
2. Remove the generated backdrop, as its own commit, and what only it used, with its tests.
3. Paint the layers from the back to the front. After each one take a capture at 1280x720 and 1920x1080, look at it with the Read tool, and improve it until it is beautiful: composition, light, silhouettes, no repetition the eye finds.
4. Put the camp together from the catalog; add new props (tent, log, pack) as `.cvg.json` where the catalog has none, in the way the other props are made.
5. Add the motion last and look at a film strip of eight frames.
6. Check the picture behind every other menu screen, in both languages at 1280x720 and at 21:9.
7. Rewrite rule 8 of `docs/art/menu-ui.md` and the description of the title scene.

## Constraints

- One responsibility per class, constructor parameters instead of static state, names from what the class draws. Split a large type into types with names of their own, not into more partial files.
- No path, field, fallback or setting stays for the old backdrop.
- No allocation per frame, no new package, no picture painted by hand, no wire or server change.
- Low draws the static picture with the flame and the fireflies only.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Tests: the picture is complete without a session or a catalog; a frame allocates nothing once warm; nothing in the calm middle is brighter than the limit; every edge lies on the cell grid at 720p, 1080p, 1440p and 21:9; still with motion off.
- [ ] Capture pairs under `docs/screenshots/title-camp/` as JPEG, at most 8 files and 200 KB each, linked in the PR.
- [ ] Start-up time and frame figures before and after are in the PR.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Buttons, panels and the title's letters (prompt 138), the hero's art (prompt 144), the trees of the world (prompt 149).
- Weather, seasons and festivals on the title scene.
