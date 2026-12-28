# 376 — A land one chooses

> **Type:** `feat`
> **Scope:** the seed on the page that makes a world
> **Depends on:** nothing
> **ADR:** none
> **Declared paths:** `engine/Carbon.Maps/Generators/`, `desktop/`, `resources/`, `tests/`, `tools/screenshots/`, `tools/benchmarks/`, `docs/`

## Context

The form has a field for the seed. Left empty, a random one is drawn when the world is made (`WorldSeed.Resolve`), so nobody knows the land before walking in it.

What the code says:

- The generator is in `engine/` and may run in the client; `new ProceduralWorldGenerator(seed)` needs no config.
- `SampleTile` also builds the river regions, which is slow over a wide area: the developer tool `tools/worldgen-preview` takes minutes. `SampleClimateBiome` skips rivers, and is internal. Do not reference the tool; its colours differ from the game's.
- `MinimapPalette` gives the colours of the game's maps.
- Where a new hero first stands is Skyhaven, which has a fixed seed. **The picture shows the land below, and says so.**
- The form's idle frame allocates nothing (`WorldFormAllocationTests`). A column of 520 stands in the middle; to its right is room.

## Decisions

- **D1, the dice.** A button beside the field draws a new number and writes it into the field. A new world's field begins filled this way; an emptied field still means "any".
- **D2, the picture.** Beside the form stands a map of the land around the balloon's landing place, in the colours of the map in the game, with that place marked and the names of the three widest lands under it. Wide enough to see several lands, at least 3,000 tiles across. Without rivers and buildings.
- **D3, the same land.** It is made from the text in the field by the rule that makes the world, words included, and with the settings the world will really use. A test compares it with the generator's own tiles.
- **D4, never in the way.** Made away from the frame, begun a moment after the last key, given up when the seed changes. Until it is there the old one stands dimmed. No stutter of the form; one texture, freed with the page. Aim at a quarter of a second on one core; measure and say it.
- **D5, also when making again.** "Re-Create" shows the land of the old seed. Editing a world shows it without dice.
- **D6, reach.** Tab, pad and mouse reach the dice; the sign is drawn like the other signs of the game.

## Definition of done

- [ ] Tests: the picture's biomes are the generator's; number, word and negative number; a fast change of seeds shows only the last; leaving the page while one is made; an idle page allocates nothing.
- [ ] A benchmark or measured time for one picture.
- [ ] Captures in both languages at 1280×720 and 2560×1440.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Rivers, villages and mines on the picture, moving or enlarging it, sharing seeds. Prompt 374 adds one row and a page to the same form: keep changes to `WorldFormControls` small.
