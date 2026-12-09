# ADR-073: Pre-Release Protocol and Format Version Baseline (v1)

- **Date**: 2026-12-09
- **Status**: Accepted
- **Amends**: [ADR-038](ADR-038-wire-protocol-retire-dead-packets.md), [ADR-039](ADR-039-chunk-delta-boot-tolerance.md), [ADR-052](ADR-052-food-freshness-and-item-enchanting.md), [ADR-053](ADR-053-smelting-furnace.md), [ADR-072](ADR-072-storage-chests-and-house-furnishing.md)
- **Scope**: `contracts/Carbon.Contracts.Common/WireProtocol.cs`, `engine/Carbon.Maps/`, `engine/Carbon.Items/`, `engine/Carbon.Progression/`, `desktop/Carbon.Desktop.Hud/Minimap/ExploredMapArchive.cs`, `server/Carbon.Application/World/StatusEffects/StatusEffectService.cs`

## Context

During pre-release development on Carbon, incremental protocol changes, persistence codecs, and world generation adjustments incremented version numbers (`WireProtocol.Version = 27`, `GeneratorVersion = 36`, `ChunkDeltaCodec.FormatVersion = 9`, `InventoryBinaryCodec.FormatVersion = 4`, `ExploredMapArchive.FileVersion = 3`, `CharacterProgressionBinaryCodec.FormatVersion = 2`, `StatusEffectService` `"v2"`) and retained intermediate pre-release compatibility paths (`v8` chunk deltas, `v3` inventories, `v1` progression auto-assign, unprefixed/`v2` status strings).

Because Carbon has not shipped a public release yet, there are no external production databases or legacy client binaries that require backward compatibility with superseded pre-release formats.

## Decision

- **D1 — Reset all protocol, generator, and storage format versions to `1`**:
  - `WireProtocol.Version`: `27` -> **`1`**
  - `ProceduralWorldGenerator.GeneratorVersion`: `36` -> **`1`**
  - `ChunkDeltaCodec.FormatVersion`: `9` -> **`1`**
  - `InventoryBinaryCodec.FormatVersion`: `4` -> **`1`**
  - `CharacterProgressionBinaryCodec.FormatVersion`: `2` -> **`1`**
  - `ExploredMapArchive.FileVersion`: `3` -> **`1`**
  - `StatusEffectService` persistence token: `"v2"` -> **`"v1"`**
- **D2 — Remove pre-release compatibility branches**:
  - `ChunkDeltaCodec.Deserialize` accepts only `FormatVersion = 1` (always reading chests) and throws `FormatException` for any other version.
  - `InventoryBinaryCodec.TryDeserializeInto` accepts only `FormatVersion = 1` (full 36-byte slots including freshness and enchant lines).
  - `CharacterProgressionBinaryCodec.TryDeserializeInto` accepts only `FormatVersion = 1` without legacy rank-based skill auto-assignment.
  - `StatusEffectService.Restore` requires the `"v1"` prefix for persisted character rows (`persistedOnly = true`), while continuing to allow 3-field debug override strings when `persistedOnly = false`.

## Consequences

- Every subsystem starts cleanly at version `1` for initial release tracking.
- Existing pre-release local developer saves (`worlds`, SQLite/Postgres `chunk_deltas`, `.cmap` archives, `InventoryBlob`, `StatusEffects`) that carry pre-reset format bytes are safely rejected/regenerated on load rather than decoded through dead pre-release shims.
