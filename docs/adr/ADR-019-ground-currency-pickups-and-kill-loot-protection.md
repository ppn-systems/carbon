# ADR-019: Ground Currency Pickups and Kill-Loot Owner Protection

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amended by**: [ADR-101](ADR-101-party.md) — kill loot and gold are shared inside a party
- **Scope**: `contracts/Carbon.Contracts.Entities`, `engine/Carbon.Economy`, `server/`, `desktop/`, `resources/config/economy.json`, `tests/`, `docs/`

## Context

Kill currency previously credited the killer's `Wallet` directly, and ground loot had no owner protection. Currency should drop as ground piles and kill loot should remain reserved for the killer before opening to everyone.

## Decision

- **D1 / D2 — Currency Ground Piles:** `EconomyService.TryRollLoot` spawns non-merging `GroundLootService.SpawnCurrency` piles (`Gold` / `Diamond`, empty item). `InventoryService.TryPickup` handles manual (`EntityPickupLoot` `0x1203`, 84 px) and auto-collect (`GroundLootService.AutoCollectRadius` 32 px after 12-tick grace), crediting `Wallet` (`CurrencyReason.MonsterLoot`), queueing `WalletSync`, and refusing piles exceeding wallet caps.
- **D3 — Owner Protection:** Kill drops (items and currency) carry `LootClaim` keyed by killer character ID (survives relog) until `ProtectedUntilTick`; claimed stacks never merge.
- **D6 — Desktop:** Renders coin/diamond vector art (`coin.cvg.json`, `diamond.cvg.json`), dims locked loot, and skips locked loot on manual pickup.

## Wire & Config

- **Config (D4, server-only `economy.json -> groundLoot` / `GroundLootRules`):** `ownerProtectionSeconds` = 60 (`0..killLootLifetimeSeconds`), `killLootLifetimeSeconds` = 180 (`1..3600`); non-kill loot keeps 120 s unowned lifetime.
- **Wire (D5, `EntitySpawn` `0x1230` append-only):**
  - Order 19: `LootCurrency` (`None = 0`, `Gold = 1`, `Diamond = 2`)
  - Order 20: `LootOwnerNetworkId` (`ulong`, `0` = anyone)
  - Order 21: `LootProtectionMs` (`uint`, `0` = anyone)
