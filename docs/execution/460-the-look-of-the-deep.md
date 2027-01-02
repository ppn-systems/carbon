# 460 — The look of the deep

> **Type:** feat
> **Scope:** `app/Carbon.App.Rendering`
> **Depends on:** 459 merged before the pull request opens (this branch holds it already). Runs beside the other prompts of the underworld.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Maps/**`, `engine/Carbon.Maps/**`
> - `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`, `app/Carbon.App.VectorArt/**`
> - `resources/config/props.json`, `resources/config/structures.json`, `resources/localization/**`, `resources/art/**`, `resources/audio/**`
> - `tools/screenshots/**`, `tools/worldgen-preview/**`
> - `tests/**`
> - `docs/art/**`, `docs/world/**`, `docs/technical/**`, `docs/screenshots/460-the-look-of-the-deep/**`

## Context

The underworld of 459 can be walked and looks plain. This prompt makes it a place one remembers ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D6). The owner cares most about this part.

## Findings

- Verified: `CaveEffects` draws at most 8 lights, and `CaveSceneCache` drops everything at 256 squares. Both were set for the tunnels of a mine.
- Verified: `CaveLandmarks` seeks rock walls that face south; open land will show almost none.
- Verified: a chunk wholly of rock is painted as one black field only for `Cavern`; 458 gave the question a name.
- Verified: shores, foam and glints of water work for the lakes as they are. The lakes of each region should look like its own: glowing at the rim in the Glowcap Forest, black and still on the Sunless Shore, clear over crystal in the Crystal Forest. There is no painter for lava.

## Tasks

1. Each region: floor in at least three tones with its own marks, rock, colour of the air, particles, and the props that 464 drew, placed and lit so that near, middle and far can be told apart. Where two regions meet they mix over some tiles.
2. Light: what glows lights the ground and the hero beside it. The number of lights is set by measurement, nearest first, without popping.
3. Depth: a far wall or ceiling of rock in the dark, shafts of pale light at the ascents, drips and drifting spores. Quiet on Low and with ReduceMotion.

## Numbers set aside

Several prompts build on the underworld at once. Take numbers from your own range only: `MapPropKind` 90 to 99. Keep additions to shared lists (localization, enums, the codex, `WorldFeatures`, manifests) small and together, so that they merge.

## Constraints

- No change to where ways, regions, shafts and ascents lie. New props never stand on a way.
- Unchanged frames allocate nothing.
- What the codex says hints and does not explain; [ADR-223](../adr/ADR-223-a-story-with-a-reason.md) tells in its chapters 7, 8 and 10 where the Root Fire came from.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Screenshots of each region by itself, at a border, with a torch and without; a filmstrip of each region's motion. You have looked at them and improved each region at least twice; the PR shows first and last.
- [ ] A frame in the brightest region is within the budget of the surface, held by a scene in `tools/screenshots/frame-budgets.json`.
- [ ] CI is green with 0 warnings and 0 errors.

## Verification

Locally only the test classes the change touches, and once before the pull request:

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

GitHub CI runs the full suites, the analyzers and Debug.

## Out of scope

- Shaft, ascent, steps and codex (472). Monsters (461, 473), ores and materials (470). Burning lava and music (471), ruins (462).
