# 256 — Roofs in parts

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** 185, 205
> **ADR:** none (ADR-025, ADR-027 and ADR-041 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/Roof*.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/FacadeRenderer.cs`, `desktop/Carbon.Desktop.Rendering/World/Terrain/HouseFrontLayout.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/Roofs/**` (new)
> - every caller of `RoofRenderer` in `desktop/` (its calls only)
> - `tests/desktop/Carbon.Desktop.Tests/Roof*.cs` and the other tests of roofs and fronts there

## Context

`RoofRenderer` (810 lines in three partial files) is asked by whoever wants to know anything about a house, and it draws it too:

- it finds the rooms from their walls and joins those that share a wall into buildings, once per revision of the building grid;
- it answers questions that have nothing to do with drawing: whether a tile lies under a roof, in which building a position stands, whether somebody steps through an open door, which house the player just left;
- it decides how opaque each roof is;
- it shares a house's budget of quads among its rooms;
- it draws the roofs and the shop signs, and it places the lights of a house at night.

Those who only want "is this tile inside" take the whole renderer, and the player's last house is a field that a question changes.

`RoofSurfaceRenderer` (521 lines) lays out irregular roofs as runs of tiles, chooses the size of a shingle, and draws gables, flat roofs, shingles, chimney with smoke, side entrances, and holds the colours of every style. It takes its types from inside `RoofRenderer` with `using static`.

Nothing was built for this prompt. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, the houses in view are a model.** One class holds rooms, buildings, floors and what a tile belongs to. It is filled by the class that finds rooms and is read by all others. It draws nothing and knows no opacity.
- **D2, where the player is, is one rule.** The room a position stands in, the step through an open door and the house just left belong together; the house just left is changed by one operation called once per frame, not by a question.
- **D3, opacity is one rule.** Inside, near and far, for the building of a tile or a room, in one place.
- **D4, a roof's layout is not its drawing.** Runs of an irregular roof, the share of the budget and the size of a shingle are computed without a batch and tested without one.
- **D5, one class per kind of picture:** gable, flat roof, the runs of an irregular one, shingles, chimney, side entrance, sign. Colours of a style stand in one table beside them. Only split where a part has its own reason to change; a class of ten lines that forwards is worse than none.
- **D6, lights of a house** are placed by a class of their own that reads the model, the fronts and the opacity rule.
- **D7, types of their own files:** `RoofRoom`, `RoofStyle` and `RoofEmblem` leave `RoofRenderer`, `using static` goes.
- **D8, callers ask the part they need.** No forwarding member stays on the renderer.
- **D9, the picture stays the same to the last pixel,** with the same order and number of quads.

## Tasks

1. Before the split, on the old code: a fingerprint of every quad (position, size, colour, order) for a fixed set of houses: a rectangular and an irregular one in each style, with and without snow, with a stove, a side door, a north door, a forge, a neighbour that shares a wall, a hall above the budget, joints on and off, five opacities. The same for the lights at noon, dusk and night. They must pass before and after with the same numbers.
2. The model and its finder (D1, D7), then the player's place and the opacity (D2, D3).
3. Layout and drawing (D4, D5), then the lights (D6) and the callers (D8).
4. Captures before and after of a village at noon and at night, a snowed village and the inside of a house, High and Low, compared pixel by pixel. Where a scenario moves by itself, use a still one or say why not.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No allocation per frame while the grid stays the same; `CARBON_FRAME_STATS=600` before and after for a village at noon and at night: CPU p50 not more than 2 % higher.
- Prompt 254 works in `WorldSceneRenderer` and on the lights' drawing at the same time, prompt 226 in the rules of a closed room of the server: touch only your calls there.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type of roofs has more than 250 lines, none is partial.
- [ ] The fingerprints of task 1 did not change.
- [ ] The pull request shows types and lines before and after, the frame figures, the result of the pixel comparison and what was not run.
- [ ] No existing assertion got weaker; the pull request lists each changed test with its reason.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A different look of roofs, fronts or lights; lamp spots that shine through closed roofs; how the server decides what a room is. Faults you find: list them in the pull request, do not repair them.
