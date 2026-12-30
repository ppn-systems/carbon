# 417 — Break the pairs of areas in the HUD and in the rendering

> **Type:** refactor
> **Scope:** `desktop/hud`, `desktop/rendering`
> **Depends on:** 410 (merged). Prompts 411, 412 and 414 change files here too; whoever comes second merges `master`
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/`
> - `desktop/Carbon.Desktop.Rendering/`
> - `tests/desktop/`
> - `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tests/` and `tools/`: only `using` lines and names that a move forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/417-windows-and-pictures-on-their-own.md`, `docs/archive/execution/0400_0500/`

## Context

ADR-215 and ADR-216 keep the areas of a project from hanging on each other. `AreaDependencyTests` holds that for the server and for `Carbon.Desktop.Networking`. ADR-216 D4 names the HUD and the rendering as next.

## Findings

- Verified: with the guard, `Carbon.Desktop.Hud` has 45 pairs and `Carbon.Desktop.Rendering` has 10 (measured in PR #935).
- Verified: the guard gives a project's root namespace no area, so it does not see what stands there. In the HUD more than twenty files stand in the root, on two levels: `HudComposition`, `HudElements`, `HudFrameStepper`, `HudFramePainter` and `HudWindows` build and drive every feature; `HudBarLayout`, `HudColumnLayout`, `HudUiState`, `ToastFeedWidget`, `CachedLabel` and `ModalTransition` are used by many.
- Verified by a text scan: `HudCardColors` stands in `Elements` and is named by Bosses, Bounties, Character, Minimap, Party, StatusEffects, Targeting and Treasure. `HudWindowFrame` stands in `Windows` and is named by Bounties, Elements and Festivals. `EnchantGlint` stands in `Crafting` and is named by Character and ItemCells. `Windows` names nearly every feature, because it holds one adapter for each.
- Verified by the same scan: in the rendering most crossings are between areas under `World`, which the guard counts as one when a project has no nest. `PixelGround`, `DepthKey`, `WorldFrame`, `LoadedArt` and `HeroSight` are named by many areas and stand with one.
- Suspected: with the areas under `World` counted one by one the rendering has about 40 pairs.

## Tasks

1. Bring both projects into the guard with a list each. Give the root's files of the HUD a place on their level, so that the guard sees them. Count the rendering's areas under `World` one by one, as the server's.
2. Put the shared types below the features, under the rule of ADR-216 D3: several features name it, or a shared type is made of it.
3. Break the remaining pairs, one pair or one group with the same cause per commit, and shorten the list in the same commit. The HUD first, then the rendering.

## Constraints

- Moves and dependencies only. No picture, layout, text, sound, order of drawing, order of input or timing changes. No golden, recorded run or fingerprint is written again.
- The plausible wrong result: an element or window that hands itself in through a list is drawn, or takes a click, in another order than before. Where no test holds that order, write one first and see it pass on the old code.
- The frame stays free of allocations: no enumerator over an interface, no closure, no boxing where there was a direct call.
- Move a misplaced piece first; a narrow interface only when no move is right. No forwarding type, no copy under the old name.
- The shared area does not become a drawer; what one feature uses stands with that feature.
- The rules and lists of the server and of `Carbon.Desktop.Networking` are not touched. No guard is loosened.
- `Minimap/Pins`, the legend and the world map's marks belong to prompt 411, and the mixing of colours to prompt 412: change only names there.
- A pair that needs a change of behaviour stays in the list; the pull request names it and says why.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The guard covers both projects and fails for each on a new pair and on a stale entry.
- [ ] No file of the HUD that builds or drives features shares an area with a type that features use.
- [ ] The pull request states for both projects the pairs when the guard first measured them and at the end, and a reason for each pair that is left.
- [ ] Every pushed commit builds `Carbon.slnx`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `Carbon.Desktop`, `Carbon.Desktop.Abstractions`, `Carbon.Desktop.Ui`, `Carbon.Desktop.VectorArt` and `engine/`, beyond forced names.
- Faults you find on the way: list them in the pull request, do not repair them.
