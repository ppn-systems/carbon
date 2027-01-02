# 465 — Rocks that keep a secret

> **Type:** feat
> **Scope:** `engine/Carbon.Maps`
> **Depends on:** ADR-228 accepted. Art, drawing of the content and the breaking step start at once; the placing in mines (task 2) waits until 458 is merged, the placing in the underworld until 459 is.
> **Declared paths:**
> - `engine/Carbon.Maps/**`, `engine/Carbon.Items/**`, `engine/Carbon.Economy/**`, `engine/Carbon.Creatures/**`, `engine/Carbon.Primitives/**`
> - `server/Carbon.Application/World/**`, `server/Carbon.Runtime/Configuration/**`
> - `app/Carbon.App/Gameplay/**`, `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/Codex/**`
> - `resources/config/mines.json`, `resources/config/props.json`, `resources/config/treasure.json`, `resources/localization/**`, `resources/art/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`
> - `tests/**`, `docs/world/**`, `docs/balance/**`, `docs/screenshots/465-rocks-that-keep-a-secret/**`

## Context

[ADR-228](../adr/ADR-228-rocks-that-keep-a-secret-and-charges-that-open-them.md) D1 to D4: large rocks whose content nobody knows before they break.

## Findings

- Verified: client and server generate the same props, and `props.json` and `mines.json` are built into `Carbon.Maps`, which the client ships. `treasure.json` is the server's alone.
- Verified: `PropStrikeService.StrikeWithTool` is the one place where a prop breaks and pays, with the motherlode as a branch of its own; yields are drawn from `IGameplayEntropy.KeyAt`.
- Verified: `MotherlodeMass` sets hardness and tier at generation, `MineStrength` gives the strength of a place, `MotherlodePacks` brings monsters with `CallPack` after a pause, and `CallPack` may bring none.
- Verified: `GameplayEntropyGuardTests` leaves `Carbon.Maps` out, so it does not notice a content drawn there.
- Verified: `CavernOrePlacer` draws from the shares in `mines.json`; boulders weigh 14, 14 and 12 in the three bands. `MapPropKind` ends at 46; 47 to 66 are taken by prompt 464.

## Tasks

1. `GreatRock` = 67: mineral, blocks the way, one tile of ground and drawn near two tiles wide and high, with three states of cracking by its durability, rubble and remnant. Its looks follow the kind of the mine or the region and nothing else. A sound of its own when it splits.
2. Placing: weight 4 in each band, taken from the boulders, and the same share among the ores of the underworld. Hardness and tier by band: 1640 at tier 2, 3600 at tier 3, 4600 at tier 4.
3. The step "a prop has broken" becomes one method that a pick and later a charge both call.
4. Content by D2 and D3, in `treasure.json` by band, drawn in a domain of its own. Start from this table, a hundred to a column, with the stone in `props.json` given each time:

| Content | Band 0 | Band 1 | Band 3 |
| :--- | ---: | ---: | ---: |
| nothing more | 37 | 32 | 28 |
| coal | 6 pieces, 20 | — | — |
| ores | 4 copper 18, 4 iron 12 | 4 iron 20, 4 silverthorn 16, 4 gold 12 | 4 silverthorn 16, 4 gold 16, 4 emberite 16 |
| mana crystal | 2 pieces, 4 | 3 pieces, 7 | 4 pieces, 7 |
| one rough gem | 4 | 7 | 9 |
| a monster | 5 | 6 | 8 |

5. The monster is one of the place at its level, comes after a sound and a short pause, and turns on whoever broke the rock. If none can come, give the band's most common ore.
6. The codex tells in words that one never knows what is in a great rock, without numbers. `PropYields` names the stone alone.
7. `Carbon.BalanceSim`: a row for rocks with their number an hour as a named figure. Hold by test that the mean worth of a band's table stays under that of two ore rolls there, and rough gems from rocks under one an hour of mining.
8. Tests: with the same seed and another secret the rocks are the same and the contents differ; no field of a generated, saved or sent rock depends on the content; each content falls out and the table adds up; a rock pays once; no way is blocked by one.

## Constraints

- The place of a rock comes from the generator. Nothing is placed by hand.
- The texts, the code and the pull request name no other game.
- Mines change, so `CavernFingerprintTests` changes once; the surface does not. No version is raised.
- Take the next free id where another prompt took one first, and say so in the PR.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of tasks 7 and 8 pass, and those of secrecy fail when the content is drawn from the seed.
- [ ] Pictures of a great rock in each kind of mine and each region beside hero and boulder, and a filmstrip of its breaking. You have looked at them and improved them at least once.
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

- Charges (466) and cracked walls (467).
