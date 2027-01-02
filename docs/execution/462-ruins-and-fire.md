# 462 — Ruins

> **Type:** feat
> **Scope:** `engine/Carbon.Maps/Landmarks/Places`
> **Depends on:** 459 merged before the pull request opens (this branch holds it already). Runs beside the other prompts of the underworld. The temples stand round the lairs that 473 tells of; that part comes last, once 473 is merged.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Maps/**`
> - `engine/Carbon.Maps/**`, `engine/Carbon.Economy/**`, `engine/Carbon.Creatures/**`, `engine/Carbon.Physics/**`, `engine/Carbon.AI/**`, `engine/Carbon.Progression/Achievements/**`
> - `server/Carbon.Application/World/**`
> - `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`, `app/Carbon.App.VectorArt/**`
> - `resources/config/treasure.json`, `resources/config/structures.json`, `resources/config/spawning.json`, `resources/config/monsters.json`, `resources/config/achievements.json`
> - `resources/localization/**`, `resources/art/**`, `resources/audio/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`, `tools/audio/**`
> - `tests/**`
> - `docs/world/**`, `docs/gameplay/**`, `docs/technical/audio.md`, `docs/balance/**`, `docs/screenshots/462-ruins-and-fire/**`

## Context

The underworld has land and life. This prompt gives it a past ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D12).

## Findings

- Verified: `PlaceSites` is the base of lone places on the surface and can serve here through `IPlaceWorld`.
- Verified: a chest's strength comes from the mine of its cell (`MineStrength`), and is the weakest where there is none.
- Verified: `CavernHazardStep` strikes once a tile and forgets one who stands still. It fits traps and not lava.
- Verified: there is no painter for a surface of lava. The lava of the ashland is solid ground in another colour.
- Verified: who may walk where is told apart only by `TerrainMask`; it has no bit for lava, and a land walker gets the plain grid.
- Verified: no `AchievementCounter` counts a passage, a given region or a given boss.
- Verified: a new kind of roller of gameplay chance must be named in `GameplayEntropyGuardTests`.

## Tasks

1. Three kinds of ruin by D12, each in two or three layouts, on ground joined to a way: homes (with things people left), miners' camps (a fire to rest at, a cache), temples of the Root Fire (large, guarded, the lairs of the boss stand in them). Words in both languages on a few things to read there, in keeping with [ADR-223](../adr/ADR-223-a-story-with-a-reason.md): they hint at what people lost, feared and left behind. None says that the Root Fire was taken from here to lift the city, that the Elder had the ropes cut, or who the player is; the story tells that in chapters 7, 8 and 10. The same holds for the codex.
2. Chests by the strength of the tile, filled again by the clock once empty and nobody near.
3. Codex: the three kinds of ruin.
4. Tests: a ruin is always reached on foot and stands on no way, lake or lava; strength by tile; refilling.

## Numbers set aside

Several prompts build on the underworld at once. Take numbers from your own range only: `StructureKind` 90 to 99, `MapPropKind` 80 to 89. Keep additions to shared lists (localization, enums, the codex, `WorldFeatures`, manifests) small and together, so that they merge.

## Constraints

- Chances and contents of chests stay on the server.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 4 pass, and fail when the change is reverted.
- [ ] Screenshots of every layout. You have gone over them at least twice.
- [ ] `Carbon.BalanceSim` with the chests stays within the range for the underworld, 1.2 to 1.4 hours of the surface an hour.
- [ ] CI is green with 0 warnings and 0 errors.

## Verification

Locally only the test classes the change touches, and once before the pull request:

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

GitHub CI runs the full suites, the analyzers and Debug.

## Out of scope

- Lava and music (471), the boss (473).
- Quests that lead down; they need an ADR of their own after the story is done.
