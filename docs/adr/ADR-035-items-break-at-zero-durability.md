# ADR-035: Items Break and Are Destroyed at Zero Durability

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amends**: [ADR-028](ADR-028-material-repair-per-item.md) (items at 0 durability cannot be repaired)
- **Scope**: `contracts/`, `engine/Carbon.Items`, `server/`, `desktop/`, `resources/config/repair.json`, `resources/localization/`, `tests/`, `docs/`

## Context

Previously, durable items at 0 durability remained in their slot in a degraded "worn-out" state and could still be repaired. The owner requested that items break and be destroyed completely when durability hits 0.

## Decision

- **D1, D2 — Destroy at 0 (`DurabilityWear.Apply`)**: Any wear step (melee, bow, staff, tool strike, `TryHarvestProp`, armor hit) reaching `<= 0` returns `ItemSlot.Empty`, including enhanced items. The breaking strike still lands at full effect. Server empties the slot, recomputes stats (`StatsDirty`), broadcasts `EntityEquipmentChanged`, marks character dirty, and sends `InventorySlotChanged` (`0x4030`) + `ItemDurabilityAlert`.
- **D4 — Thresholds (`repair.json → durabilityWarning`)**: Adds `"lowPercent": 25, "criticalPercent": 10` (`1 <= critical < low < 100`). `RepairTable.GetDurabilityBand` classifies `Healthy`, `Low` (≤ 25%), `Critical` (≤ 10%). Server sends `AboutToBreak` once when crossing into `Critical`; skipping straight from > 10% to 0 sends only `Broke`.
- **D5 — Client feedback**: `Broke` triggers a localized `[durability]` toast, floating text, and `ItemBreakEvent` (procedural shatter debris); `AboutToBreak` shows a toast. Durability bars turn yellow (`Low`) and red (`Critical`); on the hotbar the bar takes the place of the former red slot outline.
- **D6 — Worn-out path removed**: Deleted `ToolUsagePolicy.IsWornOut`, `ToolStrikeOutcome.WornOutTool`, degraded strike/gear exclusions in `CharacterStatCalculator.SumGear`, and old `Worn Out!`/`Mended!`/`tooltip.broken` keys.
- **D7 — Legacy saves**: *Removed by [ADR-039](ADR-039-no-save-compatibility-before-release.md) D3* (no entry-time 1-durability fix-up).
- **D8 — Repair invariant**: `RepairTable.TryQuote` returns `NotRepairable` for durability `<= 0`.

## Wire & Config

- **D3 — Opcode (`0x4090`, `0x4091–0x4097` free)**: S2C `ItemDurabilityAlert` (owner-only, dispatched after tick slot changes): `Kind` (`DurabilityAlertKind`: `AboutToBreak = 1`, `Broke = 2`), `SlotIndex`, `ItemId`, `UpgradeLevel`.
- **Config**: `resources/config/repair.json` gains `durabilityWarning`; no SQL migration.
