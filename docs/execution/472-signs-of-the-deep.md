# 472 — Signs of the deep

> **Type:** feat
> **Scope:** `app/Carbon.App.Hud/Codex`
> **Depends on:** 459 merged before the pull request opens (this branch holds it already). Runs beside the other prompts of the underworld.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Entities/**`, `engine/Carbon.Progression/Achievements/**`, `server/Carbon.Application/World/**`
> - `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.VectorArt/**`, `app/Carbon.App/Gameplay/**`
> - `resources/config/achievements.json`, `resources/localization/**`, `resources/art/**`, `resources/audio/**`
> - `tools/screenshots/**`, `tests/**`
> - `docs/art/**`, `docs/world/**`, `docs/gameplay/**`, `docs/technical/**`, `docs/screenshots/472-signs-of-the-deep/**`

## Context

The underworld needs its steps, its pages and its first moment ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D1, D6). This was tasks 4 to 6 of [460](460-the-look-of-the-deep.md) and the achievements of [462](462-ruins-and-fire.md), cut out so that they run beside the look of the land.

## Findings

- Verified: `CodexPlaces` holds the places of the codex with picture and words since 452; its tests name what is missing.
- Verified: no `AchievementCounter` counts a passage or a given region; the regions can be counted from the mask of discovered biomes.
- Verified: `PlayerTargetTitleLayoutTests` and `AchievementCatalogTests` count titles and achievements.

## Tasks

1. The moment of climbing down the shaft and up at the ascent, and the final look of both on the ground.
2. Steps on the floor of each region, and the wind at the shaft, from the sounds there are.
3. Codex: the four regions, the underworld, the shaft and the ascent, each with a picture and two sentences in both languages.
4. Achievements: the first way down and all four regions, with counters of their own.

## Numbers set aside

Several prompts build on the underworld at once. Take numbers from your own range only: achievements and titles: the next free, renumbered at the merge if needed. Keep additions to shared lists (localization, enums, the codex, `WorldFeatures`, manifests) small and together, so that they merge.

## Constraints

- No change to where ways, regions, shafts and ascents lie.
- What the codex says hints and does not explain; [ADR-223](../adr/ADR-223-a-story-with-a-reason.md) tells in chapters 7, 8 and 10 where the Root Fire came from.
- Unchanged frames allocate nothing.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.
- The texts, the code and the pull request name no other game.

## Definition of done

- [ ] Pictures of the codex in both languages and a filmstrip of both climbs; looked at and improved at least twice.
- [ ] Tests for the counters that fail when the change is reverted.
- [ ] CI is green with 0 warnings and 0 errors.

## Verification

Locally only the test classes the change touches, and once before the pull request:

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

GitHub CI runs the full suites, the analyzers and Debug.

## Out of scope

- Floor, light, props and particles of the regions (460); music (471); ruins (462).
