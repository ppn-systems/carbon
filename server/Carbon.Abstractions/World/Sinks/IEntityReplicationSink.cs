// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>
/// Outbound sink for AoI entity lifecycle, delta batches, and visible equipment updates.
/// </summary>
public interface IEntityReplicationSink
{
    /// <summary>Sends an entity spawn message to the target connection.</summary>
    void SendEntitySpawn(ulong connectionId, in EntitySpawnSnapshot spawn);

    /// <summary>Sends an entity despawn notification to the target connection.</summary>
    void SendEntityDespawn(ulong connectionId, ulong networkId);

    /// <summary>Sends a batched AoI entity delta update to the target connection.</summary>
    void SendEntityDeltaBatch(
        ulong connectionId,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        ReadOnlySpan<EntityDeltaEntry> entries);

    /// <summary>Broadcasts updated visible armor, held weapon, enhancement glow, and level to AoI observers.</summary>
    void SendEntityEquipmentChanged(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong entityNetworkId,
        ushort headId,
        ushort chestId,
        ushort legsId,
        ushort feetId,
        ushort weaponId,
        byte weaponUpgrade,
        ushort level,
        float maxHealth = 0f,
        byte weaponEnchantLines = 0,
        ArmorVfxSnapshot armorFx = default,
        ushort equippedTitleId = 0);
}
