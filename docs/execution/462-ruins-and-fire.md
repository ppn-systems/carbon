# 462 — Ruins and fire

> **Type:** feat
> **Scope:** `engine/Carbon.Maps/Landmarks/Places`
> **Depends on:** 459 merged. Runs beside 460 and 461; what needs the boss and the monsters of 461 (the lairs in the temples, their footing in lava, the balance) comes last, once 461 is merged.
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

The underworld has land and life. This prompt gives it a past and its danger ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D8, D12), and ends the work.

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
3. Lava by D8, in the lakes of the Sea of Fire and in the pools of the other regions: a surface that moves, glows and lights what is beside it, with a crust at its edge that warns. Six percent of full health a second and the burning effect. Monsters of the Sea of Fire do not mind it and others keep out. What falls into it is not lost: it lies at the edge. Nobody lands, logs in, revives or is thrown into it by a passage.
4. One piece of music for the underworld and one sound of place a region, made with the tool there is.
5. Codex: the three ruins, the boss's temple and the fire. Achievements: the first way down, all four regions, the boss; with counters of their own, the regions counted from the mask of discovered biomes.
6. Tests: a ruin is always reached on foot; strength by tile; refilling; lava takes its share by time and not by steps, also from one who stands still, and nothing beside it; the way from ascent to ascent never touches it.

## Constraints

- The picture of lava and its harm come in one PR.
- Chances and contents of chests stay on the server.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 6 pass, and fail when the change is reverted.
- [ ] Screenshots of every layout, of lava at its edge, by itself and with a hero in it, and a filmstrip of its motion. You have gone over them at least twice.
- [ ] `Carbon.BalanceSim` with the chests keeps the range that 461 set.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Quests that lead down; they need an ADR of their own after the story is done.
