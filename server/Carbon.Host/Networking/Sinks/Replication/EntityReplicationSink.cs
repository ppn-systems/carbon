// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks.Replication;

/// <summary>Spawns, despawns, movement and worn gear.</summary>
internal sealed class EntityReplicationSink : IEntityReplicationSink
{
    private readonly StreamSender _sender;
    private readonly EntityDeltaChannel _deltas;

    public EntityReplicationSink(StreamSender sender, DatagramSender datagrams)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _deltas = new EntityDeltaChannel(_sender, datagrams ?? throw new ArgumentNullException(nameof(datagrams)));
    }

    /// <inheritdoc/>
    public void SendEntityEnteredViewEvent(ulong connectionId, in EntitySpawnSnapshot spawn)
    {
        if (!_sender.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        _ = DispatchEntityEnteredViewEventAsync(conn, spawn, _sender);
    }

    /// <inheritdoc/>
    public void SendEntityLeftViewEvent(ulong connectionId, ulong networkId)
    {
        if (!_sender.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        _ = DispatchEntityLeftViewEventAsync(conn, networkId, _sender);
    }

    /// <inheritdoc/>
    public void SendRestChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, RestMode mode, int bedTileX, int bedTileY)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchRestChangedAsync(targets!, networkId, mode, bedTileX, bedTileY, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendEntityDeltaBatchEvent(
        ulong connectionId,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        ReadOnlySpan<EntityDeltaEntry> entries)
    {
        DeltaHead head = new(serverTick, lastProcessedClientTick, selfX, selfY);
        _deltas.Send(connectionId, in head, entries);
    }

    /// <inheritdoc/>
    public void SendEntityEquipmentChangedEvent(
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
        ArmorVfxSnapshot armorFx = default)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchEquipmentChangedAsync(targets!, entityNetworkId, headId, chestId, legsId, feetId, weaponId, weaponUpgrade, power, maxHealth, weaponEnchantLines, armorFx, _sender);
        }
    }

    private static async Task DispatchEquipmentChangedAsync(
        List<IConnection> targets,
        ulong entityNetworkId,
        ushort headId,
        ushort chestId,
        ushort legsId,
        ushort feetId,
        ushort weaponId,
        byte weaponUpgrade,
        ulong power,
        float maxHealth,
        byte weaponEnchantLines,
        ArmorVfxSnapshot armorFx,
        StreamSender sender)
    {
        try
        {
            using PacketScope<EntityEquipmentChangedEvent> lease = PacketFactory<EntityEquipmentChangedEvent>.Acquire();
            EntityEquipmentChangedEvent pkt = lease.Value;
            pkt.NetworkId = entityNetworkId;
            pkt.EquippedHeadId = headId;
            pkt.EquippedChestId = chestId;
            pkt.EquippedLegsId = legsId;
            pkt.EquippedFeetId = feetId;
            pkt.EquippedWeaponId = weaponId;
            pkt.WeaponUpgradeLevel = weaponUpgrade;
            pkt.Power = power;
            pkt.MaxHealth = maxHealth;
            pkt.WeaponEnchantLines = weaponEnchantLines;
            EntityPackets.FillArmorFx(pkt, in armorFx);
            await sender.BroadcastAsync(targets, pkt, nameof(EntityEquipmentChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityEquipmentChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchRestChangedAsync(
        List<IConnection> targets, ulong networkId, RestMode mode, int bedTileX, int bedTileY, StreamSender sender)
    {
        try
        {
            using PacketScope<RestChangedEvent> lease = PacketFactory<RestChangedEvent>.Acquire();
            RestChangedEvent pkt = lease.Value;
            pkt.NetworkId = networkId;
            pkt.Mode = mode;
            pkt.BedTileX = bedTileX;
            pkt.BedTileY = bedTileY;
            await sender.BroadcastAsync(targets, pkt, nameof(RestChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(RestChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchEntityEnteredViewEventAsync(
        IConnection connection,
        EntitySpawnSnapshot spawn,
        StreamSender sender)
    {
        try
        {
            using PacketScope<EntityEnteredViewEvent> lease = PacketFactory<EntityEnteredViewEvent>.Acquire();
            EntityEnteredViewEvent pkt = lease.Value;
            EntityPackets.Fill(pkt, in spawn);

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityEnteredViewEvent), ex);
        }
    }

    private static async Task DispatchEntityLeftViewEventAsync(
        IConnection connection,
        ulong networkId,
        StreamSender sender)
    {
        try
        {
            using PacketScope<EntityLeftViewEvent> lease = PacketFactory<EntityLeftViewEvent>.Acquire();
            EntityLeftViewEvent pkt = lease.Value;
            pkt.NetworkId = networkId;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityLeftViewEvent), ex);
        }
    }
}
