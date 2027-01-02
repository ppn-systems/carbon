# 460 — What lives in the deep

> **Type:** feat
> **Scope:** `engine/Carbon.Creatures`
> **Depends on:** 459 merged; 453 and 456 merged.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Maps/**`, `contracts/Carbon.Contracts.Creatures/**`, `contracts/Carbon.Contracts.Items/**`
> - `engine/Carbon.Creatures/**`, `engine/Carbon.Items/**`, `engine/Carbon.Economy/**`, `engine/Carbon.Combat/**`, `engine/Carbon.Maps/**`, `engine/Carbon.Configuration/**`
> - `server/Carbon.Application/World/**`
> - `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.VectorArt/**`
> - `resources/config/**`, `resources/localization/**`, `resources/art/**`, `resources/audio/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`
> - `tests/**`
> - `docs/gameplay/**`, `docs/world/**`, `docs/balance/**`, `docs/screenshots/460-what-lives-in-the-deep/**`

## Context

The underworld can be walked and is empty. This prompt gives it monsters, a boss, and a reason to go ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D9 to D11).

## Findings

- Verified: the choice of species and the numbers of a monster both end in `MonsterScaling.EvaluateLevel`, from a configuration of each world.
- Verified: `SpawningConfig.ForDungeon` quiets the night but not the blood moon.
- Verified: `LandBossLairSource` needs only the world and a `BossLairConfig`, and can place this boss. It searches on the tick unless workers run ahead.
- Verified: `SharedBounties` builds its pools from `spawning.json` as shipped, not from the copy of a world, and a boss falls into the highest rank.
- Verified: water species are chosen by water alone, so sea creatures would spawn in the lakes.
- Verified: free from archetype 146, prop 47; items and recipes: take the next free after `master`, since others add some.
- Verified: the balance simulation takes every habitat for part of the surface's pace.

## Tasks

1. The level offset of D9, one number in one place, and a block `underworld` in `spawning.json`: budget, packs, pauses, safe margins, the boss's lair. No blood moon. A test compares the level below and above at the same tile.
2. Eight species, two a region, each with its own shape, way of fighting and effect; at least two fight from afar and one comes out of hiding. They fit the place: what glows in the forest, what waits at the shore, what is made of crystal, what bathes in fire.
3. The boss of D10 with at least three attacks that can be read before they land, one of which changes the ground of the fight, and a place on the map once seen.
4. Each region's material and where it grows or who drops it; rough gems in the Crystal Forest; fish of the lakes and no sea creatures in them. Tools of today are enough.
5. What they are for: eight to ten recipes among food, potions, a brighter light to carry, something against fire, and two or three accessories of tier 5 and 6 that are other than what there is and not better. The boss's signature thing beside them.
6. The bounty board asks for the species only from Platinum up and says where they live. Codex, item sources and the yields of props know all that is new.
7. `Carbon.BalanceSim`: a pass of its own for the underworld at the offset. An hour below is worth 1.2 to 1.4 hours on the surface for a hero whose level fits it; the surface's pace is unchanged.

## Constraints

- No new tier of weapons, armour or tools. No table of loot or chance reaches a client.
- No old species changes on the surface or in a mine.
- The tick allocates nothing in steady state. Give the time of a tick with 200 players spread over two worlds, before and after.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each species and the boss in a filmstrip of its walk, blow and death, beside the hero; you have looked at each and improved it at least once.
- [ ] Tests: the offset; species only in their region; none in the lakes that belongs to the sea; the boss's attacks can be dodged when read; every new item has a source and a use.
- [ ] `Carbon.BalanceSim` reports no critical violation that `master` does not have; its table for the underworld is in the PR.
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

- Ruins, burning lava and music (461). Quests.
