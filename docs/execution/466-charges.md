# 466 — Charges

> **Type:** feat
> **Scope:** `server/Carbon.Application/World/Blasts`
> **Depends on:** ADR-228 accepted; 456 merged before the pull request opens (it adds items up to 577). Runs beside 465.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Entities/**`
> - `engine/Carbon.Items/**`, `engine/Carbon.Combat/**`, `engine/Carbon.Maps/Streaming/PropEditing/**`
> - `server/Carbon.Application/World/**`, `server/Carbon.Abstractions/World/**`, `server/Carbon.Runtime/**`
> - `app/Carbon.App/Gameplay/**`, `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Networking/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`
> - `resources/config/items.json`, `resources/config/recipes.json`, `resources/localization/**`, `resources/art/**`, `resources/audio/**`, `resources/vfx/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`, `tools/audio/**`
> - `tests/**`, `docs/gameplay/**`, `docs/balance/**`, `docs/technical/**`, `docs/screenshots/466-charges/**`

## Context

[ADR-228](../adr/ADR-228-rocks-that-keep-a-secret-and-charges-that-open-them.md) D5 to D10: explosives one makes, throws and runs from.

## Findings

- Verified: `Storm`, `LightningStep` and `LightningStrike` warn with one event that carries the tick of the strike and act later from a list in memory. The client's `LightningSession` plays it by the server's clock.
- Verified: `ConsumableUseService` branches off for `Firework` before the wait of potions; using what is in the hand sends `PerformAttack` with the point aimed at, and `AimLanding.GroundPoint` clamps a point to a distance. Town, duel, war and saddle already refuse a consumable; the tower and a rift do not.
- Verified: `MonsterDamage.ApplyMonsterHits` gives credit, loot and quests, needs a `PlayerState`, and looks for a line of sight from the centre.
- Verified: `PropStrikes.TryDamagePropAt` answers true for a prop that is broken already, so a blast that does not look first pays twice. Several tiles lead to one motherlode.
- Verified: each broken prop is one `MapPropChangedEvent`; `ServerTickAllocationTests` allows 32 bytes a tick and has a thunderstorm to copy.
- Verified: `DeathCause` ends at `Drowning`; there is no cue for a fuse or a blast in `audio.json`, and clips of explosions are in `resources/vfx`.

## Tasks

1. Three items and recipes, two charges to a recipe at the alchemy table:

| Charge | From | Burns | Reach | Rock damage, tier | Hurts the thrower |
| :--- | :--- | ---: | ---: | :--- | ---: |
| `small_charge` 578 | 4 coal, 2 bone dust, 2 plant fibre | 3 s | 1.5 tiles | 900, tier 1 | 25 % |
| `iron_charge` 579 | 8 coal, 1 iron ingot, 4 bone dust | 3 s | 2 tiles | 1900, tier 3 | 35 % |
| `ember_charge` 580 | 6 coal, 3 ember shards, 2 iron ingots | 4 s | 2.5 tiles | 2400, tier 4 | 50 % |

   The numbers stand in `items.json`. Damage to monsters grows with the tier and lies between a strong skill and a weapon's blow of that tier. Nobody sells them.
2. Throwing by D5, D8 and D9, and `ChargeLitEvent` by D10, with the next free opcode beside the attacks.
3. The blast, in this order: monsters, the thrower, then rocks by D6, and last what comes out of them. The harm to the thrower respects protection, creative mode and the rest of `IsUnharmable`; `DeathCause.Explosion` is appended, with its words on the death screen.
4. The breaking goes through the one step that 465 makes of "a prop has broken". Whichever of the two prompts comes first makes it; the other takes it from `master`.
5. The client: the arc of the throw, a fuse that sparks faster, the circle in the colours of danger that the game has, flash, smoke, flying stone, light on the walls, a shake by distance, sounds of fuse and blast. All of it heeds `ScreenShake`, `ReduceFlashes` and `ReduceMotion`. The item's words say what it breaks and that it hurts the one who throws it.
6. `Carbon.BalanceSim`: a row for mining with charges under the limit for repeatable sources.
7. Tests through a real server: each rule of D6 to D9 by itself, above all a stranger's house, a village, a chest, another player, a tamed pet, a tree, a vein above the tier, a thrower who has left, a motherlode, a rock struck by two blasts in one tick; credit for a kill; 0 steady bytes with charges going off all the time; the packet's round trip.

## Constraints

- Fixed buffers, and a charge that finds them full is refused before it is taken from the hand.
- No rule is repeated on the client; it shows what the server tells.
- The texts, the code and the pull request name no other game.
- Take the next free id where another prompt took one first, and say so in the PR.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 7 pass, and fail when the change is reverted.
- [ ] A filmstrip of each charge from throw to smoke, in a mine and by day, and the icons. You have looked at them and improved them at least twice.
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

- Cracked walls (467). Harm to other players. Charges in chests or shops.
