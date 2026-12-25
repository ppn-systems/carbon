# ADR-028: Material Repair of One Item at a Station or Blacksmith

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amended by**: [ADR-035](ADR-035-items-break-at-zero-durability.md) (items at 0 durability are destroyed and unrepairable), [ADR-142](ADR-142-an-item-may-wear-and-not-be-repaired.md) (D1: `notRepairable`)
- **Scope**: `contracts/`, `engine/Carbon.Items`, `engine/Carbon.Economy`, `server/`, `desktop/`, `resources/config/repair.json`, `resources/config/economy.json`, `tests/`, `docs/`

## Context

Previously, `VendorService.TryRepair` repaired an item to full durability for gold only (`economy.json → repair`), with no materials, no partial repair, no station tiers, and no repair animation. Clients lacked `economy.json` and only saw bag-slot quotes (`0..35`) from blacksmith `TraderStock`, excluding equipped armor and player-built anvils. This ADR replaces gold-only repair with single-item, material-based, tiered repair across workbenches, forge anvils, and blacksmiths.

## Decision

- **D1 — Config (`repair.json`)**: Client-synced document compiled into `ItemRules` (`RepairTable`). Removes `repair` from `economy.json`, `RepairRules`, and `PriceBook.GetRepairCost`. Validates every item with durability belongs to one `family`, materials have no durability, and `stepPercent` (10) divides 100.
  - `tierPercent`: `[100, 100, 150, 200, 300, 400]` indexed by item tier.
  - `stations`: `workbench: 1`, `forgeAnvil: 2`, `blacksmith: 3`; `stationReachTiles: 5`, `blacksmithReach: 175` px.
  - `blacksmithFee`: `percentOfBasePrice: 30`, `minimum: 1`, `rarityPercent`.
- **D2 — Quote (`RepairTable.TryQuote`)**: Allocation-free `RepairQuote` using enhanced max durability (`ItemEnhancementPolicy.GetEffectiveMaxDurability`).
  - `stepsNeeded = ceil(missing‰ / (stepPercent × 10))`, where `missing‰ = ceil(missing × 1000 / max)`.
  - Material qty = `ceil(qty × tierPercent × steps / (100 × stepsPerFullRepair))`.
  - Blacksmith fee = `max(minimum, ceil(basePrice × percentOfBasePrice% × rarity% × restored‰ / 1000))`; player stations charge 0 gold.
- **D3, D4 — Atomic single-item & explicit partial repair**: `RepairWorkshop.TryRepair` validates slot, `ExpectedItemId`, quote, venue reach, station tier, materials, and fee before spending gold (`CurrencyReason.Repair`) and materials. Partial repair (`1..stepsNeeded` steps) is allowed when explicitly requested; unaffordable requests fail atomically.
- **D5 — No max-durability loss**: Rejected to avoid inventory codec/migration churn and punishing enhanced gear (ADR-024).
- **D6 — Venues**: `RepairVenue.Blacksmith` (NPC within 175 px, tier 3, charges fee) or `RepairVenue.Station` (intact forge anvil tier 2 or workbench tier 1 within 5 tiles, no fee).
- **D8 — Server**: Tick-queued (ADR-017) via `AuthoritativeWorld.TryRepairItem`, packing error and steps into `WorldMutationOutcome.Revision` (`RepairReceipt`); syncs changed slots, stats, and wallet, and marks character dirty.
- **D10 — Client**: Single-item repair UI (bag + equipment) reading `ItemRules.Repair`, offering full or max-affordable steps (`RepairTable.GetAffordableSteps`), localized `[repair]` errors, and a `.cvg.json` hammer-on-anvil animation while waiting for server result.
- **D11 — Nothing mends by itself** except a Renewal Weave line ([ADR-052](ADR-052-enchanting.md)), which skips a bag spoken for by a trade, a duel or a commit; no NPC, guard or station restores durability without a repair.

## Wire & Persistence

- **Opcodes (`0x4050–0x4057`)**:
  - C2S `RepairItemRequest` (`0x4050`): `SlotIndex`, `ExpectedItemId`, `Steps`, `Venue`.
  - S2C `RepairItemResult` (`0x4051`): `Status`, `Error` (`RepairError`), `SlotIndex`, `Steps`.
  - Retired `RepairInventoryItem` (`0x4009`); `TraderStock.RepairSlots`/`RepairCosts` (`SerializeOrder` 11, 12) remain empty for wire layout compatibility.
- **Enums (`Carbon.Contracts.Common`)**: `RepairVenue` (`None`, `Station`, `Blacksmith`), `RepairError` (`None`, `InvalidRequest`, `EmptySlot`, `ItemMismatch`, `NotRepairable`, `NotDamaged`, `TooManySteps`, `OutOfRange`, `StationTierTooLow`, `MissingMaterials`, `NotEnoughGold`).
- **Persistence (D9)**: No schema change or migration.
