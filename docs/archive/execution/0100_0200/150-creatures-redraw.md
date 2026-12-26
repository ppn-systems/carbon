# 150 — Seven monsters and five villagers with their own silhouette, ranks and rage on the body

> **Type:** feat
> **Scope:** `resources`
> **Depends on:** 143, 136
> **ADR:** none
> **Declared paths:**
> - `resources/art/monsters/**`
> - `resources/art/npcs/elder.cvg.json`
> - `resources/art/npcs/master_blacksmith.cvg.json`
> - `resources/art/npcs/village_guard.cvg.json`
> - `resources/art/npcs/fortune_teller.cvg.json`
> - `resources/art/npcs/auctioneer.cvg.json`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/RigOverlayPainter.cs`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/CvgEntityRigDto.cs`
> - `desktop/Carbon.Desktop.VectorArt/Animation/CompiledVectorRig.cs`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

The Tidecaller Hydra is a teal toad without necks, the Sun Scarab Pharaoh a horned knight, the Reef Siren a moth, the gnolls orcs, the Tundra Yeti a pale treant (bosses_showcase_2.png, monsters_showcase_round4.png); the files borrow the other rig by animationsFrom. Plaza villagers are the hero recoloured; the Elder wears two hats. Every enraged boss gets the same red bubble.

Found by looking at captures of master `7c9afba8` at 1600x900 on High, and by reading the code. Several prompts of this look run at the same time and share no file on purpose: keep to your paths, append to shared lists instead of reordering them, and merge `origin/master` before the last gate.

Notes on the paths:

- `resources/art/monsters/**`: (seven redraws; phasePalettes and tags in the boss files)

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

- Base: a master that holds prompt 136 (a field in every monster file) and prompt 143 (RigOverlayPainter). The branch starts from master `8519abc0` merged with the approved heads of PRs 456 (prompt 128), 466 (126), 467 (116), 469 (117) and 480 (143), which reach master one after another. Their changes show in your pull request until you merge `origin/master` after that; they are not yours to change.
- Every rig keeps its bone names, world height, markers and phase marks, so hit boxes, timing and name anchors stay. One art pixel of dark outline, 3 values, light from the upper left, at most the present number of shapes. Its own idle, walk and attack clips where the borrowed ones do not fit.
- Hydra: low coiled body 30x14 units, three necks of 3 capsules (5 to 3.5 thick), heads 9x7 at y -40, -34, -34 and x 0, -16, +16, bobbing 1.2 units a third of a cycle apart. Hide #29756D, belly #8CD99C, fins #E5484D, eyes #47FD67.
- Reef Siren: upright, S-shaped tail in 4 pieces with a 12-unit fluke, torso 8x9, long hair on the cape spring, shell harp. Skin #9FE3D6, tail #1B9AAA and #0E5E73, hair #F472B6, harp #FDE68A.
- Tundra Yeti: hunched, shoulders 30 and hips 14 units wide, knuckles on the ground, small head in a ragged ruff. Fur #E8F1F8, shade #A9BCD6, face and hands #3B5B86, horns #6B4F3A, outline #17233A so it stands out on snow.
- Sun Scarab Pharaoh: a beetle, not a man. Domed shell 34x22 with a seam, two wing cases that open 35 degrees when it casts, 3 legs a side, sun disc of radius 7 between two horns. Shell #0F3D3E, sheen #1FA39A, gold #F2C14E, disc #FF8A3D.
- Gnoll Raider, Trapper and Warchief: muzzle 7 units forward, round ears, 5-spike crest, bent hind legs. Fur #B08968, spots #5C4033. The Warchief carries a 20-unit banner pole #B91C1C.
- Villagers on the hero's bones: Elder bent 2 units, white beard #E6E2D6 to y -16, one cap, knotted staff, a tap every 4 s. Blacksmith torso 17 wide, bare arms, apron #7A4A2A, hammer swing of 1.1 s with 3 spark cells. Guard: conical helm, 40-unit spear, tabard #1F3F6B, looks left and right every 6 s. Fortune Teller: hooded full-length robe without legs, a 3-unit orb floating 1.5 units over 2 s. Auctioneer: tall hat, long coat, gavel, raises it every 5 s. The loops are their idle clips; delete the combat clips from these five files.
- Rank on the body: the outline is mixed 60 % with #1E4E7A (veteran), #B7791F (elite), #7E3FD0 (champion), #C0264B (mythic). Head: elite keeps the crown, champion gets two horns 5 units high #C084FC, mythic a ring of 3 shards bobbing 0.6 units over 1200 ms. No event hat on elite and above: prompt 146 owns that call, so only expose IsRankMarked and let the hat code there read it.
- Rage: remove the circle, spikes and phase disc from RigOverlayPainter. New optional phasePalettes in the rig: phase 2 eyes and cores #FFB020, rage #FF3B30 with core #FFD5A0; shapes tagged for a phase appear (cracks, broken horn, spines), done for the ten phased bosses. Plus 10 square flame tongues, 2 to 6 pixels high, along the back half of the feet, 3 frames of 90 ms.
- ReduceFlashes and ReduceMotion: palettes and tags stay, flames and shards stand still. Low: palette and outline only.

## Tasks

1. Build every decision, in an order that keeps each commit green.
2. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: Before and after film pages: bosses_showcase, _2 and _3, monsters_showcase_round4, monsters_attack_phases, boss_attack_phases, monsters_day_night_elite, anim_walk_cycles; the same species in solid black in one row. World: spawn_day and spawn_dusk for the villagers, r4mon_tundra (yeti on snow), r4mon_plains (elite). Tests: the seven files no longer name animationsFrom of another family; markers and phase marks are unchanged. Put pairs that show the result under `docs/screenshots/creatures-redraw/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
3. Update the documents that describe the changed look, and both languages for each new text.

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
