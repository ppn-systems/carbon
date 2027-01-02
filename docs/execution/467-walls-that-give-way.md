# 467 — Walls that give way

> **Type:** feat
> **Scope:** `engine/Carbon.Maps`
> **Depends on:** 459, 465 and 466 merged before the pull request opens. This branch holds 465 and 466; do the mines first, and the pockets of the underworld last, once 459 is in `master` and merged here.
> **Declared paths:**
> - `engine/Carbon.Maps/**`, `engine/Carbon.Economy/**`
> - `server/Carbon.Application/World/**`
> - `app/Carbon.App/Gameplay/**`, `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`
> - `resources/config/mines.json`, `resources/config/props.json`, `resources/config/treasure.json`, `resources/localization/**`, `resources/art/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`, `tools/worldgen-preview/**`
> - `tests/**`, `docs/world/**`, `docs/balance/**`, `docs/screenshots/467-walls-that-give-way/**`

## Context

[ADR-228](../adr/ADR-228-rocks-that-keep-a-secret-and-charges-that-open-them.md) D11: a cracked wall tells of a chamber behind it, and a charge opens it.

## Findings

- Verified: a solid prop stops walkers and path finding and ceases to when it is destroyed; no ground needs to change.
- Verified: `CavernWalls` fills floor that cannot be reached, so a chamber behind a closed mouth must be judged as if it were open.
- Verified: the way to the shaft is cleared by 459 and may not be closed again.

## Tasks

1. `CrackedWall` = 68: fills the mouth of a side chamber, two tiles wide at most, with cracks and a draught of dust that can be seen in the dark. A pick that strikes it says in words that it needs a blast.
2. About two mines in five have one chamber, more in the deeper bands. Place and shape come from the seed after all other places are set. The closed pockets of the underworld are left to a later prompt.
3. In the chamber: three to five great rocks or the best veins of the band, sometimes a cache. What a chamber is worth stays under that of a motherlode there.
4. Only a charge of tier 3 or more, set down on a tile beside it, opens it. It stays open.
5. Tests over many seeds: nothing that matters lies behind a wall; a chamber can be reached once its wall is gone and not before; the map and radar do not show what lies behind a closed wall.

## Numbers set aside

Several prompts build on the underworld at once. Take numbers from your own range only: `MapPropKind` 68. Keep additions to shared lists (localization, enums, the codex, `WorldFeatures`, manifests) small and together, so that they merge.

## Constraints

- Nothing is placed by hand. The ground of the surface does not change, and no version is raised.
- The texts, the code and the pull request name no other game.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 5 pass, and fail when the change is reverted.
- [ ] Pictures of a closed and an opened wall in each kind of mine and in the underworld. You have looked at them and improved them at least once.
- [ ] CI is green with 0 warnings and 0 errors.

## Verification

Locally only the test classes the change touches, and once before the pull request:

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

GitHub CI runs the full suites, the analyzers and Debug.

## Out of scope

- Digging any other wall.
