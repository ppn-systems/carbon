# ADR-038: Retire Dead Wire Opcodes and Fields

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amends**: [ADR-001](ADR-001-map-delta-sync.md), [ADR-013](ADR-013-entity-attack-phase-packet.md), [ADR-031](ADR-031-player-death-state-respawn-and-gold-drop.md), [ADR-025](ADR-025-villages-from-real-structures-and-trader-npcs.md)
- **Amended by**: [ADR-122](ADR-122-way-finding-death-loot-and-party-pings.md) D1 (`PlayerDeath` carries `GoldDropped` again, with `LootLifetimeSeconds`), [ADR-191](ADR-191-contracts-by-feature.md) (2026-12-27: numbers given anew once; D3 holds from there)
- **Scope**: `contracts/`, `server/`, `desktop/`, `engine/`, `tests/`, `docs/`

## Context

A protocol audit (`docs/archive/2026-11-audits.md`) found superseded packets with live server handlers (`MapWorldInfoRequest`/`MapWorldInfo`, `MapTileChanged`, single-line `TraderBuyRequest`/`TraderSellRequest`, generic `VendorBuyItem`/`VendorSellItem`) and ~15 unread/unwritten wire fields, with no CI guard enforcing that every opcode has both a sender and a handler.

## Decision

- **D1, D2 — Dead definitions & CI guard (`OpcodeWiringTests`)**: An opcode is dead if production code never sends or never handles it (excluding SDK-required properties like `IPacketStreamable.IsEndOfStream`). `OpcodeWiringTests` verifies every packet has a production sender and handler; `RetiredOpCodeTests` forbids reusing retired opcode constants.
- **D3, D4, D5 — Removal & versioning rules**: Retired opcodes delete the packet, constant (replaced with a comment), client sender, and server-only command/domain path. Removed fields keep existing `[SerializeOrder]` numbers on remaining fields (leaving gaps). `WireProtocol.Version` increments once per removal PR (tests assert `>=`), rejecting old clients with `AuthStatus.ProtocolMismatch`.
- **D6 — Removal batches**:
  - **Batch 1 (`WireProtocol.Version = 4`)**: Retired 7 dead opcodes and their exclusive server/client paths: `0x1101` `MapWorldInfoRequest`, `0x1110` `MapWorldInfo`, `0x1130` `MapTileChanged`, `0x4007` `VendorBuyItem`, `0x4008` `VendorSellItem`, `0x4041` `TraderBuyRequest`, `0x4042` `TraderSellRequest` (D18 batches are now the only trade path).
  - **Batch 2 (`Version = 5`)**: Removed unused fields: `TraderStock.RepairSlots` (11), `RepairCosts` (12); `SkillCastBroadcast.OriginX` (2), `OriginY` (3); `EntityDespawn.ServerTick` (1); `MapPropChanged.Revision` (2); `MapStructureChanged.Durability` (3), `Connectivity` (5); `EntityAttackInput.ClientTick` (0); `EnhancementResult.SlotIndex` (1), `PreviousLevel` (4), `IsDestroyed` (6); `EnhancementAnnouncement.PlayerNetworkId` (0); `PlayerOxygenSync.SwimState` (0), `DepthTier` (1); `ItemDurabilityAlert.SlotIndex` (1); `EntityAttackPhase.ServerTick` (1), `Interrupted` (5); `PlayerDeath.KillerNetworkId` (2), `GoldDropped` (3); `MutationResult.Revision` (2); `AuthResult.SessionId` (2), `ServerProtocolVersion` (3); `CharacterEnterWorld.GeneratorVersion` (3); `MapStructurePlace.Rotation` (3).
  - **Batch 3 (`Version = 6`)**: Removed `EntityDeltaBatch.DirtyMasks` (5), `EntityDeltaEntry.DirtyMask`, and pooled `DeltaColumns.Masks` (all columns are always sent in full).
- **D7 — Class B consumers added (kept on wire)**: Implemented client consumers for `CombatHit.StatusEffectLevel` (numeral on level II+ pulses), `EntityAttackPhase.Progress` (telegraph clock sync), and `MutationResult.RequestOpCode` (`MutationReplies` filter). Amended ADR-013 and ADR-031 for removed fields.
- **D8 — Fixed 32-byte values**: All fixed 32-byte hashes/keys/tokens/nonces must use `Nalix.Abstractions.Primitives.Bytes32` (32 bytes unprefixed), never `byte[]`.
