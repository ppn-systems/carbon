# 470 — What the deep gives

> **Type:** feat
> **Scope:** `resources/config`
> **Depends on:** 459 merged before the pull request opens (this branch holds it already). Runs beside the other prompts of the underworld.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Items/**`, `contracts/Carbon.Contracts.Maps/**`
> - `engine/Carbon.Items/**`, `engine/Carbon.Economy/**`, `engine/Carbon.Combat/**`, `engine/Carbon.Maps/**`, `engine/Carbon.Configuration/**`
> - `server/Carbon.Application/World/**`
> - `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Hud/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.VectorArt/**`
> - `resources/config/**` but `monsters.json` and `spawning.json`
> - `resources/localization/**`, `resources/art/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`, `tests/**`
> - `docs/gameplay/**`, `docs/world/**`, `docs/balance/**`, `docs/screenshots/470-what-the-deep-gives/**`

## Context

The underworld needs a reason to go there ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D11): ores, a material of each region, and things to make of them. This was tasks 4 and 5 of [461](461-what-lives-in-the-deep.md), cut out so that it runs beside the monsters.

## Findings

- Verified: veins of a mine follow `minBands` by the strength of the mine (`mines.json`, `CavernOrePlacer`); `UnderworldScatter` places the stone of the underworld and no ore.
- Verified: 464 drew props of the deep that may bear the materials (`MapPropKind` 47 to 66, such as `ResonantVein`, `EmberGeode`, `SlagheartVein`).
- Verified: water species are chosen by water alone, so what bites in the lakes has to be said for fish too.
- Verified: no item or recipe asks for a level.

## Tasks

1. Veins of the ores of today in every region by the level of the tile, up to the richest bands, in small groups of two to four with clearly empty ground between them, about half as many for an area as in a mine, and always more than the region's own material. Near the start a region gives no ore of a higher tier than a mine there, little of its own material and no more rough gems than the surface does at that level. Never on a way. Tools of today are enough.
2. One material of its own for each region, from its props; many rough gems in the Crystal Forest; fish for the lakes.
3. Eight to ten recipes among food, potions, a brighter light to carry, something against fire, and two or three accessories of tier 5 and 6 that are other than what there is and not better. Each accessory also needs a material that only monsters or ores of its own tier give.
4. Icons and words in both languages; the codex, item sources and the yields of props know all that is new.
5. `Carbon.BalanceSim`: gathering below as rows of its own. An hour below is worth 1.2 to 1.4 hours on the surface for a hero whose level fits; the surface is unchanged.
6. Tests: every new item has a source and a use; at the nearest ascent there can be, nobody gathers all that an accessory of tier 5 needs; ores by the level of the tile; no vein on a way.

## Numbers set aside

Several prompts build on the underworld at once. Take numbers from your own range only: items 581 to 620, recipes 294 to 320, `MapPropKind` 70 to 79. Keep additions to shared lists (localization, enums, the codex, `WorldFeatures`, manifests) small and together, so that they merge.

## Constraints

- No new tier of weapons, armour or tools. No chance reaches a client.
- The ground, the ways and the lakes of 459 do not move.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.
- The texts, the code and the pull request name no other game.

## Definition of done

- [ ] The tests of task 6 pass, and fail when the change is reverted.
- [ ] A sheet of the icons beside old ones, and pictures of each region with its veins; looked at and improved at least once.
- [ ] The table of the simulation for the underworld is in the PR, without a critical violation that `master` does not have.
- [ ] CI is green with 0 warnings and 0 errors.

## Verification

Locally only the test classes the change touches, and once before the pull request:

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

GitHub CI runs the full suites, the analyzers and Debug.

## Out of scope

- Monsters and what they drop (461), the boss (473), chests (462).
