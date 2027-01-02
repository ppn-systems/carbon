# 471 — Lava that burns

> **Type:** feat
> **Scope:** `engine/Carbon.Maps/Underworld`
> **Depends on:** 459 merged before the pull request opens (this branch holds it already). Runs beside the other prompts of the underworld.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Maps/**`, `contracts/Carbon.Contracts.Entities/**`
> - `engine/Carbon.Maps/**`, `engine/Carbon.Physics/**`, `engine/Carbon.AI/**`, `engine/Carbon.Combat/**`, `engine/Carbon.Creatures/**`
> - `server/Carbon.Application/World/**`
> - `app/Carbon.App/Gameplay/**`, `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Networking/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`, `app/Carbon.App.VectorArt/**`
> - `resources/config/**`, `resources/localization/**`, `resources/art/**`, `resources/audio/**`
> - `tools/audio/**`, `tools/screenshots/**`, `tests/**`
> - `docs/world/**`, `docs/gameplay/**`, `docs/technical/**`, `docs/screenshots/471-lava-that-burns/**`

## Context

Lava lies in the underworld and is solid until now ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D8). This was tasks 3 and 4 of [462](462-ruins-and-fire.md), cut out so that it runs beside the ruins.

## Findings

- Verified: `CavernHazardStep` strikes once a tile and forgets one who stands still. It fits traps and not lava.
- Verified: 459 holds `LavaPainter` in `World/Terrain/Underground`: a plain picture to start from.
- Verified: who may walk where is told apart only by `TerrainMask`; it has no bit for lava, and a land walker gets the plain grid.
- Verified: `DeathCause` has `Explosion` = 4 on `feat/466-charges`.

## Tasks

1. Lava by D8 in the lakes of the Sea of Fire and the pools of the other regions: a surface that moves, glows and lights what is beside it, with a crust at its edge that warns. Quiet with ReduceMotion and on Low.
2. It takes six percent of full health a second by time and not by steps, and sets one on fire, respecting protection, creative mode and the rest of `IsUnharmable`; a cause of death of its own with its words.
3. Creatures of the Sea of Fire (archetypes 152 to 154, by a trait in the configuration and not by a list of numbers in code) do not mind it, and others keep out of it in walking, path finding and being pushed.
4. What falls into it is not lost: it lies at the edge. Nobody lands, logs in, revives, is thrown by a passage or builds in it.
5. One piece of music for the underworld and one sound of place a region, made with the tool there is; the sound of lava close by.
6. Tests: the share by time, also from one who stands still, and nothing beside it; the way from ascent to ascent never touches it; what falls in lies at the edge; 0 steady bytes with players in it.

## Numbers set aside

Several prompts build on the underworld at once. Take numbers from your own range only: `DeathCause` 5, opcode 0x4845 if one is needed at all. Keep additions to shared lists (localization, enums, the codex, `WorldFeatures`, manifests) small and together, so that they merge.

## Constraints

- The picture of lava and its harm come in this one PR.
- The ground of 459 does not move; only what lava does changes.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.
- The texts, the code and the pull request name no other game.

## Definition of done

- [ ] The tests of task 6 pass, and fail when the change is reverted.
- [ ] Pictures of lava at its edge, by itself and with a hero in it, in each region that has it, and a filmstrip of its motion; improved at least twice.
- [ ] CI is green with 0 warnings and 0 errors.

## Verification

Locally only the test classes the change touches, and once before the pull request:

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

GitHub CI runs the full suites, the analyzers and Debug.

## Out of scope

- Ruins (462), monsters (461), the look of the land (460).
