// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Contracts.Entities.Vitals;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>
/// Outbound sink for AoI entity lifecycle, delta batches, and visible equipment updates.
/// </summary>
public interface IEntityReplicationSink
{
    /// <summary>Sends an entity spawn message to the target connection.</summary>
    void SendEntityEnteredViewEvent(ulong connectionId, in EntitySpawnSnapshot spawn);

    /// <summary>Sends an entity despawn notification to the target connection.</summary>
    void SendEntityLeftViewEvent(ulong connectionId, ulong networkId);

    /// <summary>Tells how a player rests (ADR-206).</summary>
    void SendRestChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, RestMode mode, int bedTileX, int bedTileY);

    /// <summary>Sends a batched AoI entity delta update to the target connection.</summary>
    void SendEntityDeltaBatchEvent(
        ulong connectionId,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        ReadOnlySpan<EntityDeltaEntry> entries);

    /// <summary>Broadcasts updated visible armor, held weapon, enhancement glow, and Power to AoI observers.</summary>
    void SendEntityEquipmentChangedEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong entityNetworkId,
        ushort headId,
        ushort chestId,
        ushort legsId,
        ushort feetId,
        ushort weaponId,
        byte weaponUpgrade,
        ulong power,
        float maxHealth = 0f,
        byte weaponEnchantLines = 0,
        ArmorVfxSnapshot armorFx = default);
}
