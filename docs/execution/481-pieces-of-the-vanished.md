# Prompt 481: pieces of the vanished

Depends on prompt 462 (`feat/462-ruins`), on which this branch begins, and on the first push of prompt 480 (`feat/480-ruins-that-were-once-built`), which brings the kinds 90 to 96, a public read of a ruin's plan and the stone palette. Until the coordinator names that commit, draw: nothing in tasks 1 and 2 needs it. The pull request opens after 480 is in `master`.

## Goal

The owner found the buildings of the underworld ugly. Prompt 480 gives them walls, floors and plans. This one gives them a heart: the hearth, the bowl, the columns, gates and figures that one remembers, and the little light they have left.

## Findings

- Structures in the chunk mesh lie under every actor. What can stand before and behind the hero is drawn live: `LighthouseRenderer` (depth key at the foot, fading by `HeroSight`, a cap of 8 pieces) is the pattern, and `DepthKind`, `StandingPass` and `WorldSceneRenderer` are where it enters.
- The sunken temple is painted once into cells with `SeaSketch`, `SeaPicture` and `SeaInk` (five stone tones, gold, growth, hollow). `SeaPictures` gives nothing until its background task ends and empties itself at 24 entries. Under water that is harmless; a solid hearth that is not yet visible is not.
- `StationFires` lights every tile of a wide piece except for the hot spring. A bowl three tiles wide would shine three times.
- The test of fire lights asks for a `StationLights` row for each `lightRadius` of `structures.json`, not the reverse. These kinds have no `lightRadius`.
- The geometry batch flushes at 32,768 vertices or 65,536 indices.
- The codex stamps art files directly (`CodexScenePainter`); the lighthouse has a branch of its own there. Its pages of the three ruins show torches, an altar and the old wall.
- The deep ascent is `deep_ascent.cvg.json`: wooden yellow stairs with a strong yellow-green light.

## Decisions already made

- **Shape.** Heavy and tapering, round shoulders, nothing thin. The same large blocks and the one dark band as 480's walls. The **Root Flame** is the only ornament: a drop-shaped flame over three crossing roots, a dark groove, a dull ember in it only in temples. No violet rune.
- **Each piece in two looks** by a hash of its anchor, coloured by region when drawn, at most 14 pictures, all made when the underworld is entered. Until a picture is there its footing shows, so nothing solid is invisible.

| Piece | Tiles | Height | Picture |
| :--- | :--- | :--- | :--- |
| `HomeHearth` | 3 by 1 | 3.5 | a broken gable and chimney, the hearth cold, a soot fan, an iron pot |
| `RootColumn` | 1 by 1 | 3, or a stump | thick, a capital with the flame; snapped with its crown beside it |
| `EmberBowl` | 3 by 1 | 2 | a wide stone bowl on two steps, heaped with ash, a faint red glow beneath |
| `GatePillar` | 1 by 1 | 3 | square, tapering, the spring of a fallen arch leaning into the gate, a slit of ember |
| `MinersShelter` | 3 by 1 | 2 | a canvas lean-to; a collapsed hide tent. Wood, rope and cloth: living people made it |
| `LeftThing` | 1 by 1 | 0.8 | a stone table with five bowls, four fallen; a shelf with one jar |
| `KneelingFigure` | 1 by 1 | 2 | a worn figure on its knees, head bowed, hands held out as to a fire, the face worn away |

- **Light.** The bowl about radius 80 and strength 0.5, a gate slit about 45 and 0.35, both a deep ember red and not the yellow of a torch. Nothing else shines. The underworld is not made brighter.
- **The deep ascent** in the same hand: worn stone steps, a cold pale light from far above, and no yellow wash. It must still be the first thing one finds on the screen. Same size, same place, same number.
- Fear comes from stillness here: nothing of these pieces moves except embers, which breathe very slowly and hold still with `ReduceMotion` and `ReduceFlashes`.
- No temple facade: it would stand out of view of the fight and hide creatures behind it.

## Tasks

1. The painter and a sheet of all pieces in both looks beside the hero, in one region, then hearth, column and bowl in all four, and the ascent before and after. Dark as in the game, and once in solid black. Improve twice, push with `[skip ci]`, send the coordinator the head and the names of the pictures. The owner sees this sheet; go on meanwhile.
2. Move the sketch tools shared with the sea to a neutral place.
3. The renderer: depth, fading for the hero, only what is in view, the cap raised to what one view needs, pictures ready on entering.
4. Lights, with one light for one wide piece.
5. The codex: the three pages show the new pieces, and the page of a wall a good broken wall.
6. After 480: the joint pictures of one home, one camp, one small temple and the great temple, in true darkness.

## Tests

- One light for each wide piece; the hot spring as before.
- A piece not yet painted shows its footing. Entering the underworld makes all pictures; leaving it lets them go.
- The hero before and behind each tall piece: drawn over and under it, and the piece fades.
- No allocation in a steady frame, and the indices of a view of the great temple stay below the limit stated in the pull request; measure them before you draw every look.
- Still embers with the two reduce settings.
- The lighthouse, the shipwreck and the sunken temple draw as before.

## Declared paths

`app/Carbon.App.Rendering/World/Ruins/**`, `app/Carbon.App.Rendering/World/**/SeaPlaces/**` and the neutral place of the tools, `app/Carbon.App.Rendering/World/Frame/**`, `app/Carbon.App.Rendering/Composition/**`, `app/Carbon.App.Rendering/World/Structures/Lighting/**`, `app/Carbon.App.Rendering/World/Underground/**`, `app/Carbon.App.Hud/Codex/**`, `resources/art/structures/deep_ascent.cvg.json`, `resources/art/structures/ruined_wall.cvg.json`, `tools/screenshots/**`, `docs/art/**`, `docs/screenshots/481-pieces-of-the-vanished/**`, `docs/execution/481-pieces-of-the-vanished.md`, `tests/desktop/**`, `tests/architecture/**`.

Files of 480, not to be touched: `contracts/**`, `engine/**`, `World/Structures/Bakers/**`, `structures.json`.

## Out of scope

Plans, walls, floors and where things stand (480). The boss and his fight (473).

## Definition of done

- [ ] The tests above pass, and fail with their change taken out.
- [ ] The sheet and the joint pictures are in the pull request, and the coordinator has passed on the owner's word on the sheet.
- [ ] `tools/screenshots/frame-budgets.json` holds a scene with a great temple.
- [ ] `CI OK` is green.
