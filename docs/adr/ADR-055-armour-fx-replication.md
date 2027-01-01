# ADR-055: Replicating Worn-Armour Forge Level and Enchant Glow

- **Date**: 2026-12-01
- **Status**: Accepted
- **Amends**: [ADR-054](ADR-054-enchant-glow-replication-byte.md) (resolves its worn-armour limitation)
- **Scope**: `contracts/Carbon.Contracts.Entities/S2C/EntitySpawn.cs`, `contracts/Carbon.Contracts.Entities/S2C/EntityEquipmentChanged.cs`, `contracts/Carbon.Contracts.Common/WireProtocol.cs`, `server/` (equipment look, replication sink), `desktop/` (remote view, actor renderer), `tests/`

## Context

Prompt #19 draws the forge sheen and the enchant aura on worn armour, but only for the local player, whose inventory
holds every level and enchant line. Other players' `EntitySpawn` and `EntityEquipmentChanged` carry only the weapon's
forge level and packed glow, so remote head, chest, legs and feet show no effect (ADR-054 Consequences). The owner wants
other players to see both. This changes the wire layout, so AGENTS rule 5 requires an ADR.

## Decision

- **D1 — Eight appended bytes.** Both packets gain, appended after their last `SerializeOrder`:
  - four forge levels (`0..10`): `HeadUpgradeLevel`, `ChestUpgradeLevel`, `LegsUpgradeLevel`, `FeetUpgradeLevel`
  - four packed `EnchantGlow` bytes (ADR-054 layout): `HeadEnchantGlow`, `ChestEnchantGlow`, `LegsEnchantGlow`, `FeetEnchantGlow`

  `EntitySpawn` uses orders 27-34 and `EntityEquipmentChanged` orders 10-17. A level needs 4 bits, but one byte per
  field keeps the contract flat and aligned with the weapon fields; the saving of 4 bytes does not justify bit-packing.
- **D2 — Version 16.** `WireProtocol.Version` goes from 15 to 16. The login check refuses any other client (ADR-039:
  no compatibility before release).
- **D3 — Server.** `EquipmentCapture.Of` reads the four armour slots and fills an `ArmorFxSnapshot`. It flows through
  `OutboundEquipmentChange`, `SpawnIdentity`, `EntitySpawnSnapshot` and `IEntityReplicationSink.SendEntityEquipmentChanged`
  into pooled packets (`PacketFactory<T>.Acquire()`). Forging or enchanting a worn armour slot already triggers an
  `EntityEquipmentChanged` broadcast to the area of interest (the slot is at or above `BagLimit`); a test pins it.
- **D4 — Client.** `RemoteEntityState` stores a `RemoteArmorFx`, exposed on `RemoteEntityView`. `WorldActorRenderer`
  builds the same `VisualArmorFx` for remote players as for the local one. The mapping is a struct copy, so the render
  path allocates nothing.
- **D5 — Tests.** A contracts round-trip of all eight bytes on both packets, `WireProtocol_Version_Is16`, a server test
  that forging worn armour broadcasts its level, client state tests, and a renderer test (non-default `VisualArmorFx`,
  zero allocation).

## Bandwidth

+8 bytes per `EntitySpawn` and per `EntityEquipmentChanged`. Neither is sent per tick: a spawn goes once when an entity
enters an area of interest, and an equipment change goes when gear, the held slot or an armour forge/enchant changes.
Per-tick delta batches are unchanged.

## Consequences

- Other players' armour shows the same forge sheen and enchant aura as the owner sees.
- A v15 client is refused at login, so the two layouts never meet on one connection.

## Alternatives rejected

- **Pack level (4 bits) with glow in one byte per piece.** Saves 4 bytes on rare packets, but the glow already uses 7
  bits, so it would need a second packing scheme.
- **Replicate on every delta batch.** Armour changes rarely; per-tick cost for no benefit.
