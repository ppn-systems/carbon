# 357 — A floor under what stands

> **Type:** feat
> **Scope:** maps, server, desktop
> **Depends on:** nothing. Neighbours at work: 353 part 2 renames packets everywhere, 356 changes the windows and prompts of stations.
> **ADR:** ADR-192 (new, short); it amends ADR-046 and ADR-136 by a pointer line
> **Declared paths:**
> - `engine/Carbon.Maps/Building/**`, `engine/Carbon.Maps/Networking/**` and `engine/Carbon.Maps/Streaming/Stored/**` only if D2 cannot be done without
> - `server/Carbon.Application/World/Construction/**`, `server/Carbon.Application/World/Hosting/Composition/**`
> - `desktop/Carbon.Desktop.{Abstractions,Networking,Rendering,Hud}/**` (building only), `desktop/Carbon.Desktop/Gameplay/**` (building only)
> - `resources/localization/{vi,en}.ini`, `resources/config/structures.json` (only if D3 needs it)
> - `tests/**`, `tools/screenshots/**`, `tools/ci/test-seconds.json`
> - `docs/world/building.md`, `docs/adr/ADR-192-*.md`, `docs/adr/README.md` and any index of ADRs

## Context

The owner played and wrote: a pillar cannot be built on a floor; and who builds the cooking pot first may not lay the floor afterwards.

What the code does today (check each statement before you act on it; where the code differs, keep the intent and say so in the pull request):

- `PlacementRule.ValidateTile` lets a piece stand on a finished floor, which the piece's `StructureRecord` keeps as `FloorBeneath` with its owner. The other order is refused: a floor on a tile where a piece stands is `BlockedByExistingStructure`, "already a building here". So a room has to be planned floor first, and a floor under furniture can never be made better.
- `GroundRule` asks the ground, never the floor, for what it carries. A roof pillar and stone walls need `Heavy`; sand, beach and swamp give `Medium`. So a pillar on a floor laid on sand is refused with "ground too soft", although it stands on a floor.
- Find out whether there is another way a pillar on a floor is refused (frames of floors not yet built, the preview of the client, a bridge, the tool, a dragged row) by trying each. The owner's complaint must be explained by what you find, with a test for each cause.

## Decisions

- **D1, a floor carries.** On a finished floor of any kind that is not a bridge, a piece of any affordance may stand, whatever the ground below. The ground still decides for the floor itself and for whatever stands on bare ground. A bridge carries what it carries today.
- **D2, a floor may be laid under what stands.** A floor may be ordered on a tile where a station, a piece of furniture, a pillar or a door stands. It is built like any other (blueprint, material, work); when it is done it lies beneath the piece, and the piece stands as before: its hit points, rotation, contents, fire, door state, owner and everything that depends on them. If a floor lies there already, a different one replaces it with the share back that an upgrade gives. The same floor again is refused. Walls take no floor: a dragged floor passes over them without spending.
- **D3, what takes none.** Farm plots and sprinklers (they need soil), bridges and what stands on them, pieces of a faction, and pieces the world made for itself (cave mouths, balloons).
- **D4, whose it is.** Laying or changing a floor under a piece needs the right to change the piece (`BuildAuthority`), and, where a floor lies, the right to change that floor. Otherwise a stranger who lays a floor under your chest would get the floor owner's right over it (ADR-136 D1). The floor belongs to whoever laid it, or stays its owner's when replaced.
- **D5, many tiles.** A piece of two or four tiles may have floor under some of them. A frame of a floor under a piece blocks nothing: the piece is used, opened and walked over as before, also while the floor is built or cancelled. Taking the piece away while the frame is open leaves an ordinary frame.
- **D6, it looks right.** The preview, the frame and the finished floor are seen beneath the piece, not over it; the neighbours' edges join. The client previews with the same `PlacementRule`. A refusal names its cause: "ground too soft" says that a floor would carry it.
- **D7, no new wire or save format** unless you prove that one is needed; then say so in the pull request before you go on, and wait for the answer on the issue.

## Tasks

1. A test for each refusal of Context, red on what the owner expects.
2. ADR-192 with D1 to D5, then the rule in `engine/`, then the jobs in `server/`, then preview and drawing.
3. Tests over a real connection: pot, chest with things, burning furnace, bed, open door and pillar, each with a floor laid under it, saved and loaded again. Tests of D3, D4 and of a base defence ruin that has such a floor.
4. Captures before and after: a kitchen whose floor came last, a pillar on a floor on sand.

## Constraints

- ADR-111: one responsibility per class, at most seven constructor parameters, a partial file is not a split; rules in `engine/`. The tick does not allocate.
- Material is taken once and given back once in every order of cancel, death, break and restart: read the tests of frames (prompt 227) and add yours beside them.

## Definition of done

- Everything the owner tried works, or the refusal says what to do.
- `docs/world/building.md` says what stands.

## Verification

- `tests/engine/Carbon.Maps.Tests`, server and desktop suites, `tests/Carbon.Architecture.Tests.slnx`, `tools/ci/verify.sh --merge-master` once at the end.

## Out of scope

- Building on other levels, foundations as pieces of their own, new floors.
