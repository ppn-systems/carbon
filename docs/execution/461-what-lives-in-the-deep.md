# 461 — What lives in the deep

> **Type:** feat
> **Scope:** `engine/Carbon.Creatures`
> **Depends on:** 459, 463, 453 and 456 merged. Runs beside 460 and 462.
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

The underworld can be walked and is empty. This prompt gives it monsters, a boss, and a reason to go ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D9 to D11).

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

1. The level offset of D9, one number in one place, and a block `underworld` in `spawning.json`: budget, packs, pauses, safe margins, the boss's lair. No blood moon. A test compares the level below and above at the same tile.
2. Eight species, two a region, each with its own shape, way of fighting and effect; at least two fight from afar and one comes out of hiding. Who they are, how they look and how they fight stands in the table of [463](463-beasts-of-the-deep.md), which drew them.
3. The boss of D10 with at least three attacks that can be read before they land, one of which changes the ground of the fight, and a place on the map once seen.
4. Veins of the ores of today in every region by the level of the tile, as many for a stretch of way as in a mine and in the richest bands rather than the poorest. Each region's material and where it stands or who drops it; rough gems in the Crystal Forest; fish of the lakes and no sea creatures in them. Tools of today are enough. How much and what one gets follows the level of the tile, as in the ore bands of a mine: near the start a region gives little of its own material and no more rough gems than the surface does at that level, and ores of no higher tier than a mine there.
5. What they are for: eight to ten recipes among food, potions, a brighter light to carry, something against fire, and two or three accessories of tier 5 and 6 that are other than what there is and not better; each of these also needs a material that only monsters or ores of its own tier give. The boss's signature thing beside them.
6. The bounty board asks for the species only from Platinum up and says where they live. Codex, item sources and the yields of props know all that is new.
7. `Carbon.BalanceSim`: a pass of its own for the underworld at the offset. An hour below is worth 1.2 to 1.4 hours on the surface for a hero whose level fits it; the surface's pace is unchanged.

## Constraints

- No new tier of weapons, armour or tools. No table of loot or chance reaches a client.
- No old species changes on the surface or in a mine.
- The tick allocates nothing in steady state. Give the time of a tick with 200 players spread over two worlds, before and after.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each species and the boss in a filmstrip of its walk, blow and death in its own region, beside the hero; you have looked at each and mended what does not fit there.
- [ ] Tests: the offset; species only in their region; none in the lakes that belongs to the sea; the boss's attacks can be dodged when read; every new item has a source and a use; at the nearest ascent there can be, nobody gathers all that an accessory of tier 5 needs.
- [ ] The case of 459 in `TickTimingReport`, now with monsters in both worlds, keeps the limit set there.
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

- Ruins, burning lava and music (462). Quests.
