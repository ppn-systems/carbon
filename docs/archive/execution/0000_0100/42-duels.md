# 42 — Add consensual duels that cost the loser nothing

> **Type:** feat
> **Scope:** `entities`, `server/world`, `desktop`
> **Depends on:** ADR-084 (carbon#327), merged
> **Declared paths:**
> - `contracts/Carbon.Contracts.Entities/**`, `contracts/Carbon.Contracts.Social/**`
> - `engine/Carbon.Combat/**`
> - `server/Carbon.Abstractions/**`, `server/Carbon.Application/**`, `server/Carbon.Handlers/**`, `server/Carbon.Host/**`
> - `desktop/**`
> - `resources/localization/*.ini`
> - `docs/README.md`, `docs/duels.md`
> - `tests/**`

## Context

ADR-084 decides the feature; read it first. This prompt assigns what the ADR leaves open:

- Opcodes: `DuelCommand` `0x120B`, `DuelStatus` `0x123D`. `WorldCommandKind` `72` is free.
- The damage factor `0.35` is one named constant, the only place to tune it.
- An invitation, a countdown and a fight are one state machine per pair. A player is in at most one of them.

## Findings

- Verified: `CombatService.ApplyMonsterHits` is the player's damage path to monsters, for melee, skills and projectiles. No path lets a player hurt a player.
- Verified: `ProjectileHits.TryHitPlayer` and `ApplyDamageToPlayerLocked` serve monster shots. The latter wears armour, procs monster effects, reflects thorns and calls `KillPlayerLocked`.
- Verified: a player can also reach 0 HP through status effects (`AuthoritativeWorld.StatusEffects.cs`), starvation (`AuthoritativeWorld.Survival.cs`), the damage path near `AuthoritativeWorld.TickAndAoi.cs` `KillPlayerLocked`, and admin commands. Each needs an answer while a duel runs.
- Verified: `CharacterPersistenceService.BuildRecord` reads live health, mana, stamina and status effects, both for the periodic flush and through `SnapshotOnLeave`.
- Verified: `PlayerTradeService` is the model for a request between two players: range, expiry, rate, combat check and the `SystemNoticeKind.TradeInvite` notice. The block list is `IChatBlockList`.
- Verified: `WorldKind.TownHub` marks the safe hub. Fishing (carbon#334) merges while you work. It takes `WorldCommandKind` 70 and 71 and adds `AuthoritativeWorld.Fishing.cs`; merge `master` when it lands. A cast must not start or run during a duel.
- Suspected: monster-only side effects sit inside the shared strike code (life steal, threat, codex, bounties, mastery gain, durability in `PlayerActionService` and `EnchantStrikeHooks`). List them, and decide each by ADR-084 D7.

## Tasks

1. A duel works end to end as ADR-084 D1 to D9 describe: invite from the player target frame or `/duel name`, accept or decline, countdown, fight, result, restore.
2. Melee, projectiles and damaging skills hurt the opponent inside a duel, with the same stats, armour and critical rules as against monsters, times the factor. Nobody else is hit by them, and nobody outside can hurt, heal or affect either fighter.
3. Health, mana, stamina and status effects of both fighters return to their values before the countdown, whatever ends the duel.
4. The client shows the invitation, the countdown, the ring on the ground, the time left and the result, and lets a fighter forfeit. Follow the existing invitation and notice widgets; add no new modal style.
5. Tests that prove:
   - every refusal of D1 and D2, the invitation expiry and the three-per-minute limit;
   - every end of a duel (1 HP, time, ring, disconnect, forfeit, monster hit, zone transfer, server shutdown) restores both fighters, and gives the right result;
   - a lethal hit, a lethal status tick and starvation during a duel never run the death path: no gold drops and no sanctuary;
   - a character saved during a duel, by the periodic flush and by leaving, holds the values from before it;
   - durability, Power, Potential, mastery, gold, codex and bounty progress are unchanged after a duel, and consumables and pickups are refused during it;
   - a bystander, a party member and a monster in the line of fire take nothing, and a bystander cannot affect the fighters;
   - two equal players with common gear of the same level, attacking without pause, take between 8 and 30 seconds, from the shipped config;
   - ticks with duels running do not allocate in steady state.

## Constraints

- ADR-084 wins over this prompt. A conflict between them is a blocker issue.
- Rolls (critical, dodge, proc) use the secret gameplay key, with a domain and nonce that cannot repeat between the two fighters.
- Wrong result to avoid: saving the restored state only when the duel ends normally. A crash or a flush in the middle must not lose or gain anything for either fighter.
- Wrong result to avoid: restoring over changes that are not part of the duel, such as items or gold received by trade or mail, or food and rest passing.
- Wrong result to avoid: a player inside a duel becoming immune to the world. A monster hit counts in full and cancels the duel (D8): restore first, then apply the hit.
- The client never decides a hit, a result or the time left.
- No protocol version bump, no migration, no history.
- Prompt 44 (guild vault) runs in parallel. Put duel code in new files, and limit edits to shared files (`WorldCommandKind`, `WorldCommandExecutor`, `WorldDirectory`, `OutboundBatch`, `OutboundTickBuffer`, `HudComposition`, `HudOverlayRenderer`, the locale files) to the lines that hook it in.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 5 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR has a table of what a player's strike triggers against a monster, and what of it runs in a duel.
- [ ] The PR gives the measured duel length for three level bands.
- [ ] The PR shows real client screenshots of the invitation, the ring during a fight, and the result, in Vietnamese.
- [ ] `docs/duels.md` describes the feature and is linked from `docs/README.md`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Wagers, rankings, team duels, free player killing, and balancing single skills for duels.
