# ADR-016: Perishable Food Freshness

- **Date**: 2026-11-26
- **Status**: Accepted
- **Scope**: `engine/Carbon.Items`, `engine/Carbon.Survival`, `contracts/`, `server/`, `desktop/`, `resources/`, `tests/`

## Context

Raw food needs spoilage countdowns without overloading `ItemSlot.Durability`, which repair and wear sinks read.

## Decision

- **D1 — Domain Field:** `ItemSlot` adds trailing optional `float FreshnessSeconds` (`0` = non-perishable or unstamped) and `IsPerishable`. `ItemSlot.MergeWith` keeps the lowest non-zero freshness (unstamped stacks adopt the other's value).
- **D4 — Food Data (`food.json`):** Entries add `spoilSeconds` (`0..604800`) and `spoilsInto` (e.g. `rotten_food`). Validation rejects `spoilsInto` without a timer, self-spoilage, and chained spoilage.
- **D5 — Server Authority (1 Hz):** `FoodSpoilage.Advance` runs once per second over online players only: stamps unstamped perishable stacks, ages silently, and converts spoiled stacks to `spoilsInto` (sending slot update and marking dirty). Ground loot does not age.
- **D6 — Client:** `MultiplayerSession` counts down locally via `SyncedFoodCatalog` without hitting `0` until replaced by the server spoil packet.

## Wire & Persistence

- **Persistence (`InventoryBinaryCodec` v3):** 27-byte slot entries (v2 + trailing `float` freshness; v1/v2 rejected per [ADR-039](ADR-039-no-save-compatibility-before-release.md) D1; negative/non-finite loads as `0`); no DB schema change.
- **Wire:** Append `FreshnessSeconds` to `InventorySlotChanged` (order 5), `InventorySlotItem` (order 7), and `IWorldOutboundSink.SendInventorySlotChanged`.
