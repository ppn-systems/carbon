# Inventory Audit (Nov 2026)

- **Baseline**: `14546c5` (PR #67). All mutations run atomically on the world tick (`WorldCommandQueue`, ADR-017) with atomic DB batches; **no item duplication path found**.
- **Fixed ([ADR-020](../adr/ADR-020-inventory-commands-and-accessory-slots.md))**:
  - `INV-1`: Commands carry `ExpectedItemId` to prevent stale-slot races (`Conflict` on mismatch).
  - `INV-2`: Non-stackable multi-quantity additions split into one item per slot.
  - `INV-3`: `InventoryBinaryCodec` sanitizes non-finite/negative durability and duplicate slot indices.
  - `INV-5` (#235): Dirty mark sets flags only; flush builds snapshot once.
  - `UX-1..UX-10`: Added stack split, drop/destroy confirmation, server sort, rich rarity/durability tooltips, 2 accessory slots (`40`, `41`), `1–9` hotbar bind, held-weapon mirror, and `EnhancementTierStyles` (`+1..+10`).
- **Open (low)**: `INV-4` (latent if stackable item ever has durability > 0), `INV-6` (client ignores rejected move `MutationResult`).
