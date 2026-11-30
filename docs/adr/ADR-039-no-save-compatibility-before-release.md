# ADR-039: No Save Compatibility Before Release

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amends**: [ADR-016](ADR-016-perishable-food-freshness.md) D2, [ADR-023](ADR-023-client-localization-and-vietnamese-font.md), [ADR-035](ADR-035-items-break-at-zero-durability.md) D7, [ADR-040](ADR-040-tree-regrowth-stages-saplings-and-permanent-stone.md) D5
- **Scope**: `engine/Carbon.Items`, `engine/Carbon.Maps`, `server/Carbon.Application`, `desktop/Carbon.Desktop.Rendering`, `tests/`, `docs/`

## Context

Carbon is pre-release with no live player saves. Keeping legacy readers for retired dev formats creates dead branches and test overhead; the only requirement is that booting on an older dev database must not crash.

## Decision

- **D1 — Inventory blobs: v3 only**: `InventoryBinaryCodec` rejects non-v3 payloads; `CharacterPersistence.LoadInventory` falls back to starter loadout (empty bag for classless) without throwing.
- **D2 — Client settings: `settings.ini` only**: Deleted the legacy `ui_settings.cfg` reader; missing `settings.ini` uses defaults.
- **D3 — No worn-out fix-up**: Deleted `DurabilityWear.RestoreLegacyBrokenItems` and `LegacyRestoredDurability`. Dev items saved at 0 durability load as-is, are unrepairable (ADR-035 D8), and break on next wear (ADR-035 D1).
- **D4 — Chunk deltas: format 4+ only**: `ChunkDelta.Deserialize` throws `FormatException` for formats 1–3 and `ScheduleLegacyRespawns` is deleted. `AuthoritativeWorld.InitializeFromStoreAsync` catches `FormatException` per row, logs a warning, and skips the row so the chunk regenerates from seed.
- **D5 — Retained for now**: ADR-029 `status_effects` v1 text format / `needs_poison_seconds` fallback and ADR-038 retired-opcode guards remain.
