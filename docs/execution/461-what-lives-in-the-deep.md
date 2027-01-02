# 461 — What lives in the deep

> **Type:** feat
> **Scope:** `engine/Carbon.Creatures`
> **Depends on:** 459 merged before the pull request opens (this branch holds it already). Runs beside the other prompts of the underworld.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Maps/**`, `contracts/Carbon.Contracts.Entities/**`, `contracts/Carbon.Contracts.Items/**`
> - `engine/Carbon.Creatures/**`, `engine/Carbon.Items/**`, `engine/Carbon.Economy/**`, `engine/Carbon.Combat/**`, `engine/Carbon.AI/**`, `engine/Carbon.Maps/**`, `engine/Carbon.Configuration/**`
> - `server/Carbon.Application/World/**`
> - `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.VectorArt/**`
> - `resources/config/**`, `resources/localization/**`, `resources/art/**`, `resources/audio/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`
> - `tests/**`
> - `docs/gameplay/**`, `docs/world/**`, `docs/balance/**`, `docs/screenshots/461-what-lives-in-the-deep/**`

## Context

The underworld can be walked and is empty. This prompt gives it monsters ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D9 to D11).

## Findings

- Verified: the choice of species and the numbers of a monster both end in `MonsterScaling.EvaluateLevel`, from a configuration of each world.
- Verified: `SpawningConfig.ForDungeon` quiets the night but not the blood moon.
- Verified: `LandBossLairSource` needs only the world and a `BossLairConfig`, and can place this boss. It searches on the tick unless workers run ahead.
- Verified: `SharedBounties` builds its pools from `spawning.json` as shipped, not from the copy of a world, and a boss falls into the highest rank.
- Verified: water species are chosen by water alone, so sea creatures would spawn in the lakes.
- Verified: archetypes are free from 146. Props, items and recipes: take the next free after `master`, since other prompts add some.
- Verified: no monster hides today, and there are four kinds of attack (`AttackKind`). One that comes out of hiding needs a state of its own in `Carbon.AI`, and the client must be told when it shows itself.
- Verified: regions lie independently of the land above, so each of them can lie under the first mines, and no item or recipe asks for a level.
- Verified: the balance simulation takes every habitat for part of the surface's pace.

## Tasks

1. The level offset of D9, one number in one place, and a block `underworld` in `spawning.json`: budget, packs, pauses, safe margins. 473 adds the boss. No blood moon. A test compares the level below and above at the same tile.
2. Eight species, two a region, each with its own shape, way of fighting and effect; at least two fight from afar and one comes out of hiding. Who they are, how they look and how they fight stands in the table of [463](463-beasts-of-the-deep.md), which drew them.
3. The bounty board asks for the species only from Platinum up and says where they live. What they drop: gold as their level gives, and one material each at most, from the items there are or from item numbers 630 to 639. Codex and item sources know them.
4. `Carbon.BalanceSim`: a pass of its own for the underworld at the offset. An hour below is worth 1.2 to 1.4 hours on the surface for a hero whose level fits it; the surface's pace is unchanged.

5. Measure the frame time of a pack in sight: `glowcap_brute` and `magma_tortoise` hold many shapes. Narrow the skip of `TargetKindTextTests` to what is not in the game yet, and mend the Vietnamese codex line `ancient_forest`, whose end reads badly.

6. The owner's wish: the magma tortoise is born only in a lake of lava, lies under it with the cones of its shell showing, and goes for a player who wades in, not for one on the shore. It follows a few tiles out, returns and hides, and a hero of its level who turns back at once gets out alive.

## Numbers set aside

Several prompts build on the underworld at once. Take numbers from your own range only: archetypes 146 to 153, items 630 to 639, opcode 0x4843 if one is needed. Keep additions to shared lists (localization, enums, the codex, `WorldFeatures`, manifests) small and together, so that they merge.

## Constraints

- No new tier of weapons, armour or tools. No table of loot or chance reaches a client.
- No old species changes on the surface or in a mine.
- The tick allocates nothing in steady state. Give the time of a tick with 200 players spread over two worlds, before and after.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each species in a filmstrip of its walk, blow and death in its own region, beside the hero; you have looked at each and mended what does not fit there.
- [ ] Tests: the offset; species only in their region; none in the lakes that belongs to the sea; one in hiding shows itself to the client at the right tick; every new item has a source and a use.
- [ ] The case of 459 in `TickTimingReport`, now with monsters in both worlds, keeps the limit set there.
- [ ] `Carbon.BalanceSim` reports no critical violation that `master` does not have; its table for the underworld is in the PR.
- [ ] CI is green with 0 warnings and 0 errors.

## Verification

Locally only the test classes the change touches, and once before the pull request:

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

GitHub CI runs the full suites, the analyzers and Debug.

## Out of scope

- The boss (473). Ores, materials, recipes and fish (470). Lava (471). Ruins (462). Quests.
