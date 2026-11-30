# ADR-020: Inventory Split, Sort and Destroy Commands, Item-Bound Slot Commands, and Accessory Slots

- **Date**: 2026-11-27
- **Status**: Accepted
- **Scope**: `contracts/Carbon.Contracts.Items`, `engine/Carbon.Items`, `server/Carbon.Application/World`, `server/Carbon.Handlers/Items`, `desktop/`, `resources/config/items.json`
- **Audit**: INV-1…INV-3, UX-1…UX-9 in `docs/audit/2026-11-inventory-audit.md`

## Context

`MoveInventorySlot` and `DropInventoryItem` named only slot indices (risking wrong-item drops when bag order shifted), split/sort/destroy commands were missing, and `Accessory1`/`Accessory2` items (`blood_amulet`, `slime_ring`) had no inventory slots.

## Decision

- **D2 — Item-Bound Slot Commands:** Append `[SerializeOrder(2)] ushort ExpectedItemId` to `MoveInventorySlot` and `DropInventoryItem` (also on split/destroy); non-zero mismatch returns `OpStatus.Conflict` without mutating state (`0` skips check).
- **D3 — Server Sort:** `InventorySorting.SortBackpack` runs deterministically on the server with `stackalloc` (zero heap allocation), merging partial stacks and sorting backpack `9..35` while leaving hotbar and equipment untouched.
- **D4 — Two Accessory Slots:** Expand `PlayerInventoryLayout.TotalCapacity` from 40 to 42 (`Accessory1Slot = 40`, `Accessory2Slot = 41` for `blood_amulet`/`slime_ring`; stats unchanged until progression reads them).
- **D5 / D6 — Persistence & Stack Invariants:** `InventoryBinaryCodec` stays v3 (self-indexed `ushort` slots, non-finite/negative durability loads as `0`, first duplicate wins). Non-stackables occupy 1 slot/unit.
- **D7 / D8 — Client Concerns:** Confirmation dialogs, rarity borders, and `EnhancementTierStyles` badges live on desktop; `CARBON_DEBUG_STARTER_ITEMS` is Debug-only.

## Wire (`Carbon.Contracts.Items`, tick-queued, returning `MutationResult`)

| Opcode | Packet | Fields & Rules |
| :--- | :--- | :--- |
| `0x400A` | `SplitInventorySlot` | `FromSlot`, `ToSlot`, `Quantity` (`ushort`), `ExpectedItemId` (bag `0..35`, `1 <= Quantity < stack`) |
| `0x400B` | `SortInventory` | Merges & sorts backpack (`9..35`) by category, rarity, id, enhancement, durability, quantity, freshness |
| `0x400C` | `DestroyInventoryItem` | `SlotIndex`, `Quantity` (`<= 0` = all), `ExpectedItemId` (permanent deletion, no loot drop) |
