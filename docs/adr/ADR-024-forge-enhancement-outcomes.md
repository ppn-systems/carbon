# ADR-024: Forge Enhancement Outcomes, Protection Scrolls and Result Packets

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amended by**: [ADR-026](ADR-026-server-secret-gameplay-entropy.md) — gameplay rolls use a server-only secret, not the world seed
- **Scope**: `contracts/`, `engine/Carbon.Items`, `engine/Carbon.Economy`, `server/`, `desktop/`, `resources/config/enhancement.json`, `tests/`, `docs/`

## Context

Forge upgrades (`+0..+10`) previously used hardcoded `ItemEnhancementPolicy` tables, charged no gold, and replied with a bare `MutationResult`. MMO enhancement requires config-driven rates, failure outcomes (no-change, downgrade, destroy), protection scrolls, and explicit result/announcement packets ([docs/enhancement.md](../enhancement.md)).

## Decision

- **D1 — Config (`resources/config/enhancement.json`):** Client-synced and hot-reloadable via `ItemRules` (`EnhancementTable`). Defines per-level weights (per mille, sum 1000) for success/no-change/downgrade/destroy, materials, base gold, `downgradeMinLevel`, `destroyMinLevel`, rarity gold %, protection scrolls, and announcement thresholds.
- **D2 — Atomic Engine (`ForgeEnhancer.TryEnhance`):** Validates all costs first, spends gold (`CurrencyReason.Enhancement = 11`), materials, and optional scroll once, rolls deterministically (per ADR-026 secret entropy), and writes the outcome to the slot.
- **D4 / D5 / D6 — Server, Persistence & Scrolls:** Handler tick-queues the attempt (ADR-017) and packs the outcome into `WorldMutationOutcome.Revision` (`ForgeEnhancementReceipt`). No DB schema change. Adds `forge_ward_scroll` (205, vendor) and `blessed_forge_scroll` (206, alchemy recipe 60).

## Wire

- `UpgradeInventoryItem` (`0x4005`): appends `[SerializeOrder(1)] ushort ProtectionItemId` (`0` = none).
- S2C `EnhancementResult` (`0x4031`, replaces `MutationResult` reply to `0x4005`): `Status`, `SlotIndex`, `ItemId`, `Outcome`, `PreviousLevel`, `NewLevel`, `IsDestroyed`, `ProtectionConsumed`.
- S2C `EnhancementAnnouncement` (`0x4032`): `PlayerNetworkId`, `PlayerName`, `ItemId`, `Outcome`, `Level` (broadcast world-wide on `>= announce.successMinLevel` `+7` or item destruction).
- Enum `EnhancementOutcome` (`None`, `Success`, `NoChange`, `Downgrade`, `Destroyed`) in `Carbon.Contracts.Common`.
