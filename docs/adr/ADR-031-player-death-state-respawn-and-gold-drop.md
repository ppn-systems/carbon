# ADR-031: Player Death State, Respawn Request and Gold Drop on Death

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amended by**: [ADR-038](ADR-038-retire-dead-wire-opcodes-and-fields.md) D7 (`PlayerDeath` carries only `Cause` and `KillerArchetypeId`), [ADR-084](ADR-084-consensual-duels.md) (D8: a duel never drops gold), [ADR-122](ADR-122-way-finding-death-loot-and-party-pings.md) D1, D2 (`PlayerDeath` carries the dropped gold again and the death screen says it; 2026-12-25 note below: the price of a revival travels with the news of the death, and a respawn asked while standing is answered `Ok`)
- **Scope**: `contracts/Carbon.Contracts.Common`, `contracts/Carbon.Contracts.Items`, `engine/Carbon.Economy`, `engine/Carbon.Primitives`, `server/`, `resources/config/economy.json`, `desktop/`, `resources/localization/`, `tests/`
- **Builds on**: [ADR-012](ADR-012-server-authoritative-wallet-persistence-and-sync.md), [ADR-017](ADR-017-tick-queued-world-commands.md), [ADR-019](ADR-019-ground-currency-pickups-and-kill-loot-protection.md), [ADR-026](ADR-026-server-secret-gameplay-entropy.md)

## Context

Previously, lethal player damage refilled vitals and teleported to the sanctuary in the same tick with zero death penalty, and disconnecting saved at 1 HP. The owner requested an explicit dead state requiring a Respawn button and a balanced gold drop on death that other players can loot.

## Decision

### Death state & respawn (server)
- **D1 — Dead state (`KillPlayerLocked`)**: Player stays at 0 HP with `PlayerState.IsDead = true`; clears velocity, queued inputs, active meal, resting state, nearby monster aggro, and all status effects (ADR-029). Applies to monster hits, starvation, and lethal status pulses; settlement NPCs keep instant refill.
- **D2 — Dead players cannot act**: `WorldCommandExecutor` rejects all commands except `Respawn` with `Forbidden`; `TradeService`, `EnqueueAttackInput`, and `EnqueuePickupLoot` refuse; movement input, regen, auto-collect, monster hits, and stat-recompute HP refills are skipped.
- **D3 — Replication**: Observers see 0 HP via existing health delta (no new entity state).
- **D4, D5 — Explicit respawn to sanctuary**: Client sends `RespawnRequest` (`WorldCommandKind.Respawn`), moving the dead player to `ChunkWorld2D.SpawnWorldPosition` with full HP/mana/stamina and `NeedsService.ResetAfterDeath` (full, ≥ 50% food).
- **D6 — Disconnect while dead**: Saved at 0 HP; `TryEnterWorld` treats `CurrentHealth ≤ 0` as dead-before-logout and respawns at sanctuary with full vitals (no migration needed; id `0014` unused).

### Gold drop on death
- **D7 — Loss formula (`DeathGoldPenalty.ComputeLoss`)**: Configured in server-only `economy.json → deathPenalty` (`minLevel: 1` since round 4, was 10; `dropPercent: 10`, `floorGoldPerLevel: 2`, `capGoldPerLevel: 30`, `goldPerPile: 250`, `maxPiles: 5`, `ownerProtectionSeconds: 120`, `lootLifetimeSeconds: 300`). Diamonds never drop.
  - `loss = 0` if `level < minLevel` or `carried ≤ 0`; otherwise `min(carried, clamp(carried × dropPercent / 100, floorGoldPerLevel × level, capGoldPerLevel × level))`.
- **D8 — PvE/PvP parity**: Future PvP will use the same formula.
- **D9, D10 — Ground piles (`EconomyService.DropDeathGold`)**: Debits wallet (`CurrencyReason.DeathDrop`), splits into `clamp(ceil(loss / goldPerPile), 1, maxPiles)` piles (weights 50–150, scatter 10–30 px) seeded by `GameplayKey.CreateRandom(GameplayDomain.DeathDrop, tick, victimNetworkId)` (`"GK_DEATH"`). Owner has a 120 s `LootClaim` by character id (survives reconnect); pickup credits `CurrencyReason.DeathDrop`. Unclaimed piles despawn after 300 s as a gold sink.

### Client
- **D12, D13 — Death screen & corpse**: `DeathSession` / `DeathScreenWidget` opens on `PlayerDeath`, swallows gameplay input, shows localized `[death]` cause/killer name and Respawn button (silently ignores `GoldDropped`), and sends one `RespawnRequest` per press/Enter. Players at 0 HP render the `base_hero.cvg.json` `downed` clip.

## Wire & Persistence

- **D11 — Opcodes (`0x4078–0x407F` reserved)**:
  - `0x4078` S2C `PlayerDeath` (victim only): `0: DeathCause Cause`, `1: ushort KillerArchetypeId`, `2: ulong KillerNetworkId`, `3: long GoldDropped` (amended in ADR-038 D7 to keep only `Cause` and `KillerArchetypeId`).
  - `0x4079` C2S `RespawnRequest`: empty payload, answered with `MutationResult`.
  - `DeathCause : byte` (`Unknown = 0`, `Monster = 1`, `Starvation = 2`).
- **Persistence**: None; uses existing `CurrentHealth ≤ 0` and ADR-012 wallet columns.

## Note (2026-12-25, prompt #235)

- `PlayerDeath` carries `ReviveDiamonds` (`int`), the Diamonds this death asks to revive in place, 0 for free. The server reads `deathPenalty.inPlaceReviveDiamonds` for it and for the debit, and the death screen says and offers that price instead of one of its own.
- A `RespawnRequest` of a player who stands is not an error: it is answered `Ok`, moves nobody and takes nothing. The client ends its death screen on that answer and on a change of world, because own health arrives unordered with the death.

