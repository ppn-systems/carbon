# 244 — The explored map in parts

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** 178
> **ADR:** none (ADR-062 and ADR-076 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Minimap/**`
> - `desktop/Carbon.Desktop.Hud/WorldExplorationTracker.cs`
> - `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs` (what it hands on only)
> - `tests/desktop/Carbon.Desktop.Tests/**`

## Context

Read on master 63d85c06; nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

`ExploredMapArchive` (807 lines) has five jobs:

- It names the file of a map from world, seed, generator version, character and place, with two ways to make a name safe.
- It reads and writes that file on a queue of tasks, saves by itself after a while, and hands a map that is left to the worker, also when its saved part has not arrived yet.
- It bakes the chunks around the player, remembers which are out of date, and collects landmarks.
- It keeps the player's pins: adding, renaming, icons, the limit, default names, the pin that guides.
- It keeps the mark of a death and the trail to dropped gold, and says where the arrow points and when the player has arrived.

Every reader takes the whole class: the navigation banner needs a target, the sidebar needs pins, the atlas needs chunks. `ExploredMapData` calls back into the archive for the pin limit, the name rules and the lasting landmarks. The class allocates two arrays per baked chunk and none while the player stands still.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **One class per job** (ADR-111): the file name (pure, no state); the worker that reads and writes in order; the recorder of chunks and landmarks; the pins; the way marker (tracked pin, death, trail, arrival); and the explored map itself, which binds a world and joins them. Rules of a pin (limit, name length, default name) stand with the pin, the lasting landmarks with the landmark kinds, and `ExploredMapData` asks them there.
2. **Readers take what they read.** The banner, the sidebar, the input controller, the atlas and the radar get the pins, the way marker or the chunks, not the whole map. No interface with a single implementation is made for this.
3. **The window of the world map** was split by prompt 178. Its parts take the pins, the way marker or the chunks from their callers; their look, their layout and the keys do not change.
4. **Behaviour stays:** the same file name, the same bytes in the file, the same order of reads and writes, the same moments of saving, the same revision steps for a redraw.
5. **Known fault, not yours:** renaming can hit the wrong pin after a second one was chosen. Prompt 240 repairs it after this one lands. Do not write a test that holds the fault in place.

## Tasks

1. Missing tests on the old code first: the file name for a place with upper-case letters, a very long place and an unsafe character name; a map left before its saved part arrived keeps both parts; a save that is running does not stop a later one; arrival at a pin, at a death mark and at the end of a trail; a chunk marked out of date while the saved map is still being read.
2. The parts, one commit each.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no reader for an older format.
- Zero warnings, no suppression, no new package, no new project or layer edge.
- Nothing allocates per frame in steady state, and binding the same world again allocates nothing.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched has more than 400 lines, and the explored map itself has at most 250.
- [ ] No reader takes more than the parts it uses.
- [ ] No existing assertion got weaker; the pull request lists each changed test with its reason.
- [ ] The pull request shows types and lines before and after, one capture of the world map with pins before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New kinds of pins, sharing pins, the look of the map, the minimap's own painters. Faults you find: list them.
