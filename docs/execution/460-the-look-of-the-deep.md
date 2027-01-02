# 460 — The look of the deep

> **Type:** feat
> **Scope:** `app/Carbon.App.Rendering`
> **Depends on:** 459 and 464 merged. Runs beside 461 and 462: they own monsters, items, ruins and lava, this one the look of the land.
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
4. Shaft and ascent get their final look and moment of climbing.
5. Steps, ambience for each region and the wind at the shaft, from the sounds there are.
6. Codex: the four biomes, the underworld, the shaft and the ascent, each with a picture and two sentences.

## Constraints

- No change to where ways, regions, shafts and ascents lie. New props never stand on a way.
- Unchanged frames allocate nothing.
- What the codex says hints and does not explain; [ADR-223](../adr/ADR-223-a-story-with-a-reason.md) tells in its chapters 7, 8 and 10 where the Root Fire came from.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Screenshots of each region by itself, at a border, with a torch and without, of shaft and ascent, and of the codex in both languages; a filmstrip of each region's motion. You have looked at them and improved each region at least twice; the PR shows first and last.
- [ ] A frame in the brightest region is within the budget of the surface, held by a scene in `tools/screenshots/frame-budgets.json`.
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

- Monsters, ores and materials (461). Burning lava, ruins and music (462).
