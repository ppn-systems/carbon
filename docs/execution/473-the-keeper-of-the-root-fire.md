# 473 — The keeper of the Root Fire

> **Type:** feat
> **Scope:** `engine/Carbon.Creatures`
> **Depends on:** 459 merged before the pull request opens (this branch holds it already). Runs beside the other prompts of the underworld.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Maps/**`, `contracts/Carbon.Contracts.Entities/**`, `contracts/Carbon.Contracts.Items/**`
> - `engine/Carbon.Creatures/**`, `engine/Carbon.Items/**`, `engine/Carbon.Economy/**`, `engine/Carbon.Combat/**`, `engine/Carbon.AI/**`, `engine/Carbon.Maps/**`, `engine/Carbon.Progression/Achievements/**`
> - `server/Carbon.Application/World/**`
> - `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.VectorArt/**`
> - `resources/config/**`, `resources/localization/**`, `resources/art/**`, `resources/audio/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`, `tests/**`
> - `docs/gameplay/**`, `docs/world/**`, `docs/balance/**`, `docs/screenshots/473-the-keeper-of-the-root-fire/**`

## Context

The boss of the underworld ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D10), archetype 154 `root_fire_keeper`, drawn by 463. This was task 3 of [461](461-what-lives-in-the-deep.md), cut out so that it runs beside the eight species.

## Findings

- Verified: `LandBossLairSource` needs only the world and a `BossLairConfig`, and can place this boss. It searches on the tick unless workers run ahead.
- Verified: the rig has looks for phase two and rage and clips for a sweep, a slam and a spell of rings of fire.
- Verified: `SharedBounties` puts a boss into the highest rank from `spawning.json` as shipped.
- Verified: 461 writes the level offset of D9 and the block `underworld` in `spawning.json`; 459 left that block saying that nothing lives below.

## Tasks

1. The boss with at least three attacks that can be read before they land, one of which changes the ground of the fight, a second phase, and rage.
2. Its lairs: rare, far from every ascent, in every region, found ahead of the walker by the workers. 462 later stands its temples round them, so one function of seed and cell tells a lair, for whoever asks.
3. A place on the map once seen, its bar, its words in both languages, its page in the codex, an achievement.
4. Its loot with one signature thing, and its bounty in the highest rank, which says where it lives.
5. `Carbon.BalanceSim`: a row for the boss within the range of the bosses there are.
6. Tests: each attack can be dodged when read; lairs are rare and far; a lair costs no search on the tick; 0 steady bytes in the fight.

## Numbers set aside

Several prompts build on the underworld at once. Take numbers from your own range only: item 621, opcode 0x4844 if one is needed at all. Keep additions to shared lists (localization, enums, the codex, `WorldFeatures`, manifests) small and together, so that they merge.

## Constraints

- No old boss changes. No table of loot or chance reaches a client.
- Use the offset of 461 once it is merged; until then a single constant stands in its place and the PR names it.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.
- The texts, the code and the pull request name no other game.

## Definition of done

- [ ] The tests of task 6 pass, and fail when the change is reverted.
- [ ] A filmstrip of each attack, of phase two and of its death beside the hero, in the underworld; improved at least once.
- [ ] CI is green with 0 warnings and 0 errors.

## Verification

Locally only the test classes the change touches, and once before the pull request:

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

GitHub CI runs the full suites, the analyzers and Debug.

## Out of scope

- The eight species (461), temples (462), lava (471).
