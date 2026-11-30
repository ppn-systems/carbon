# ADR-012: Server-Authoritative Wallet Persistence, Sync & Vendor Sinks

- **Date**: 2026-11-26
- **Status**: Accepted
- **Scope**: `contracts/`, `server/`, `desktop/`, `engine/Carbon.Economy`, `tests/`

## Context

`Wallet` (`engine/Carbon.Economy/Currency/Wallet.cs`) and kill loot currency lived only in memory, so gold and diamond pity (`LootPityState`) reset on relog. Clients also had no balance sync packet and no wire sinks for vendor buy/sell or repair.

## Decision

- **D1 — Record & Authority:** Append `long Gold`, `long Diamonds`, `ulong WalletSequence`, and `int DiamondPity` to `CharacterRecord`. `AuthoritativeWorld` restores clamped wallet and pity on world entry, and `CharacterPersistence.BuildRecord` saves both whenever dirty; clients never send balances.
- **D2 — HUD (`desktop/`):** `MultiplayerSession` stores the latest balance and the HUD renders gold/diamonds with `resources/art/ui/coin.cvg.json` and `diamond.cvg.json`.

## Wire & Persistence

- **Persistence (Migration `0005_character_wallet`):** Adds `gold`, `diamonds`, `wallet_sequence`, and `diamond_pity` to `characters` (`INTEGER` in SQLite, `BIGINT`/`INTEGER` in PostgreSQL) via an idempotent additive column helper.
- **S2C `WalletSync` (`0x1237`):** `Gold`, `Diamonds`, `Sequence`; pushed on entry, kill gain, and vendor/repair via double-buffered `IWorldOutboundSink.SendWalletSync` (clients drop stale `Sequence`).
- **C2S Vendor & Repair (`Carbon.Contracts.Items`, returning `MutationResult`):**
  - `VendorBuyItem` (`0x4007`): `ItemId`, `Quantity` (`1..999`, bag slots only, friendly NPC <= 175 px).
  - `VendorSellItem` (`0x4008`): `SlotIndex` (`0..35` bag only), `Quantity` (friendly NPC <= 175 px).
  - `RepairInventoryItem` (`0x4009`): `SlotIndex` (any slot, forge-artisan NPC or placed anvil per ADR-008; later retired by ADR-028/ADR-038).
