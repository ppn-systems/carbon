// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Entities.S2C;
using Carbon.Host.Networking.Columns;
using Nalix.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.Pooling;
using Nalix.Environment.Datagrams;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Spawns, despawns, movement and worn gear.</summary>
internal sealed class EntityReplicationSink : IEntityReplicationSink
{
    private readonly StreamSender _sender;
    private readonly DatagramSender _datagrams;
    private readonly TypedObjectPool<DeltaColumns> _deltaColumns;

    public EntityReplicationSink(StreamSender sender, DatagramSender datagrams)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _datagrams = datagrams ?? throw new ArgumentNullException(nameof(datagrams));
        _deltaColumns = ObjectPool.Default.CreateTypedPool<DeltaColumns>();
    }

    private static async Task DispatchEntityDeltaBatchDatagramAsync(
        DatagramSender datagrams,
        IDatagramTransport transport,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        DeltaColumns columns,
        TypedObjectPool<DeltaColumns> pool,
        IBufferPoolManager? bufferPool,
        StreamSender sender)
    {
        try
        {
            await SendEntityDeltaSlicesAsync(datagrams, transport, serverTick, lastProcessedClientTick, selfX, selfY, columns, bufferPool).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityDeltaBatch), ex);
        }
        finally
        {
            if (!ReferenceEquals(columns, DeltaColumns.Empty))
            {
                pool.Return(columns);
            }
        }
    }

    // Every slice is queued before this returns, so the slices of a later tick cannot get between them.
    internal static ValueTask SendEntityDeltaSlicesAsync(
        DatagramSender sender,
        IDatagramTransport transport,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        DeltaColumns columns,
        IBufferPoolManager? bufferPool)
    {
        using PacketScope<EntityDeltaBatch> lease = PacketFactory<EntityDeltaBatch>.Acquire();
        EntityDeltaBatch pkt = lease.Value;
        PopulateEntityDeltaBatch(pkt, serverTick, lastProcessedClientTick, selfX, selfY, columns);
        try
        {
            int count = columns.Count;
            int rowsPerSlice = count;
            int bufferLength = pkt.Length;
            if (bufferLength > DatagramEngine.MaxUnfragmentedMessageSize && count > 1)
            {
                rowsPerSlice = RowsPerDatagram(pkt, columns);
                SliceColumns(pkt, columns, 0, rowsPerSlice);
                bufferLength = pkt.Length;
            }

            List<Task>? pending = null;
            byte[] buffer = StreamSender.RentBuffer(bufferPool, bufferLength);
            try
            {
                int start = 0;
                do
                {
                    if (rowsPerSlice < count)
                    {
                        SliceColumns(pkt, columns, start, Math.Min(rowsPerSlice, count - start));
                    }

                    int written = pkt.Serialize(buffer.AsSpan(0, bufferLength));
                    ValueTask send = sender.SendAsync(
                        transport, buffer.AsMemory(0, written), DeliveryMethod.UnreliableSequenced, channel: 1, nameof(EntityDeltaBatch));
                    if (!send.IsCompletedSuccessfully)
                    {
                        pending ??= ListPool<Task>.Instance.Rent(4);
                        pending.Add(send.AsTask());
                    }

                    start += rowsPerSlice;
                }
                while (start < count);
            }
            finally
            {
                StreamSender.ReturnBuffer(bufferPool, buffer);
            }

            return pending is null ? ValueTask.CompletedTask : StreamSender.AwaitAllAsync(pending);
        }
        finally
        {
            ClearColumns(pkt);
        }
    }

    // Measured on the packet itself: every column adds a fixed number of bytes per row.
    private static int RowsPerDatagram(EntityDeltaBatch pkt, DeltaColumns columns)
    {
        SliceColumns(pkt, columns, 0, 1);
        int oneRow = pkt.Length;
        SliceColumns(pkt, columns, 0, 2);
        int rowBytes = pkt.Length - oneRow;
        int headBytes = oneRow - rowBytes;
        return Math.Max(1, (DatagramEngine.MaxUnfragmentedMessageSize - headBytes) / rowBytes);
    }

    private static void SliceColumns(EntityDeltaBatch pkt, DeltaColumns columns, int start, int length)
    {
        pkt.NetworkIds = columns.Ids.Slice(start, length);
        pkt.PositionsX = columns.PositionsX.Slice(start, length);
        pkt.PositionsY = columns.PositionsY.Slice(start, length);
        pkt.VelocitiesX = columns.VelocitiesX.Slice(start, length);
        pkt.VelocitiesY = columns.VelocitiesY.Slice(start, length);
        pkt.CurrentHealths = columns.Healths.Slice(start, length);
        pkt.JumpHeights = columns.JumpHeights.Slice(start, length);
        pkt.VisualEffects = columns.VisualEffects.Slice(start, length);
    }

    /// <inheritdoc/>
    public void SendEntitySpawn(ulong connectionId, in EntitySpawnSnapshot spawn)
    {
        if (!_sender.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        _ = DispatchEntitySpawnAsync(conn, spawn, _sender);
    }

    /// <inheritdoc/>
    public void SendEntityDespawn(ulong connectionId, ulong networkId)
    {
        if (!_sender.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        _ = DispatchEntityDespawnAsync(conn, networkId, _sender);
    }

    /// <inheritdoc/>
    public void SendEntityDeltaBatch(
        ulong connectionId,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        ReadOnlySpan<EntityDeltaEntry> entries)
    {
        IDatagramTransport? dgram = null;
        IConnection? streamConn = null;

        if (_sender.TryResolveDatagram(connectionId, out IDatagramTransport? datagramTransport))
        {
            dgram = datagramTransport;
        }
        else if (!_sender.TryResolveConnection(connectionId, out streamConn) || streamConn is null)
        {
            return;
        }

        DeltaColumns columns;
        if (entries.Length == 0)
        {
            columns = DeltaColumns.Empty;
        }
        else
        {
            columns = _deltaColumns.Get();
            columns.CopyFrom(entries);
        }

        if (dgram is not null)
        {
            _ = DispatchEntityDeltaBatchDatagramAsync(_datagrams, dgram, serverTick, lastProcessedClientTick, selfX, selfY, columns, _deltaColumns, _sender.ResolveBufferPool(), _sender);
            return;
        }

        _ = DispatchEntityDeltaBatchAsync(streamConn!, serverTick, lastProcessedClientTick, selfX, selfY, columns, _deltaColumns, _sender);
    }

    /// <inheritdoc/>
    public void SendEntityEquipmentChanged(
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

    /// <summary>Copies the worn-armour forge levels and glows onto an equipment broadcast (ADR-055).</summary>
    internal static void FillArmorFx(EntityEquipmentChanged pkt, in ArmorVfxSnapshot fx)
    {
        pkt.HeadUpgradeLevel = fx.HeadLevel;
        pkt.ChestUpgradeLevel = fx.ChestLevel;
        pkt.LegsUpgradeLevel = fx.LegsLevel;
        pkt.FeetUpgradeLevel = fx.FeetLevel;
        pkt.HeadEnchantGlow = fx.HeadGlow;
        pkt.ChestEnchantGlow = fx.ChestGlow;
        pkt.LegsEnchantGlow = fx.LegsGlow;
        pkt.FeetEnchantGlow = fx.FeetGlow;
    }

    /// <summary>Copies the worn-armour forge levels and glows onto a spawn (ADR-055).</summary>
    internal static void FillArmorFx(EntitySpawn pkt, in ArmorVfxSnapshot fx)
    {
        pkt.HeadUpgradeLevel = fx.HeadLevel;
        pkt.ChestUpgradeLevel = fx.ChestLevel;
        pkt.LegsUpgradeLevel = fx.LegsLevel;
        pkt.FeetUpgradeLevel = fx.FeetLevel;
        pkt.HeadEnchantGlow = fx.HeadGlow;
        pkt.ChestEnchantGlow = fx.ChestGlow;
        pkt.LegsEnchantGlow = fx.LegsGlow;
        pkt.FeetEnchantGlow = fx.FeetGlow;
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
            using PacketScope<EntityEquipmentChanged> lease = PacketFactory<EntityEquipmentChanged>.Acquire();
            EntityEquipmentChanged pkt = lease.Value;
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
            FillArmorFx(pkt, in armorFx);
            await sender.BroadcastAsync(targets, pkt, nameof(EntityEquipmentChanged)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityEquipmentChanged), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    private static async Task DispatchEntitySpawnAsync(
        IConnection connection,
        EntitySpawnSnapshot spawn,
        StreamSender sender)
    {
        try
        {
            using PacketScope<EntitySpawn> lease = PacketFactory<EntitySpawn>.Acquire();
            EntitySpawn pkt = lease.Value;
            pkt.NetworkId = spawn.NetworkId;
            pkt.Kind = spawn.Kind;
            pkt.ArchetypeId = spawn.ArchetypeId;
            pkt.Name = spawn.Name;
            pkt.PositionX = spawn.PositionX;
            pkt.PositionY = spawn.PositionY;
            pkt.VelocityX = spawn.VelocityX;
            pkt.VelocityY = spawn.VelocityY;
            pkt.Radius = spawn.Radius;
            pkt.CurrentHealth = spawn.CurrentHealth;
            pkt.MaxHealth = spawn.MaxHealth;
            pkt.EquippedHeadId = spawn.EquippedHeadId;
            pkt.EquippedChestId = spawn.EquippedChestId;
            pkt.EquippedLegsId = spawn.EquippedLegsId;
            pkt.EquippedFeetId = spawn.EquippedFeetId;
            pkt.EquippedWeaponId = spawn.EquippedWeaponId;
            pkt.Level = spawn.Level;
            pkt.LootCount = spawn.LootCount;
            pkt.WeaponUpgradeLevel = spawn.WeaponUpgradeLevel;
            pkt.LootCurrency = spawn.LootCurrency;
            pkt.LootOwnerNetworkId = spawn.LootOwnerNetworkId;
            pkt.LootProtectionMs = spawn.LootProtectionMs;
            pkt.RaceId = spawn.Look.RaceId;
            pkt.BodyType = spawn.Look.BodyType;
            pkt.AppearanceOptions = spawn.Look.ToOptionArray(pkt.AppearanceOptions);
            pkt.MonsterRank = spawn.MonsterRank;
            pkt.WeaponEnchantLines = spawn.WeaponEnchantLines;
            ArmorVfxSnapshot spawnFx = spawn.ArmorFx;
            FillArmorFx(pkt, in spawnFx);
            pkt.VisualEffects = spawn.VisualEffects;
            pkt.Power = spawn.Power;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntitySpawn), ex);
        }
    }

    private static async Task DispatchEntityDespawnAsync(
        IConnection connection,
        ulong networkId,
        StreamSender sender)
    {
        try
        {
            using PacketScope<EntityDespawn> lease = PacketFactory<EntityDespawn>.Acquire();
            EntityDespawn pkt = lease.Value;
            pkt.NetworkId = networkId;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityDespawn), ex);
        }
    }

    private static async Task DispatchEntityDeltaBatchAsync(
        IConnection connection,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        DeltaColumns columns,
        TypedObjectPool<DeltaColumns> pool,
        StreamSender sender)
    {
        try
        {
            using PacketScope<EntityDeltaBatch> lease = PacketFactory<EntityDeltaBatch>.Acquire();
            PopulateEntityDeltaBatch(lease.Value, serverTick, lastProcessedClientTick, selfX, selfY, columns);
            try
            {
                await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
            }
            finally
            {
                ClearColumns(lease.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityDeltaBatch), ex);
        }
        finally
        {
            if (!ReferenceEquals(columns, DeltaColumns.Empty))
            {
                pool.Return(columns);
            }
        }
    }

    internal static void PopulateEntityDeltaBatch(
        EntityDeltaBatch pkt,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        DeltaColumns columns)
    {
        pkt.ServerTick = serverTick;
        pkt.LastProcessedClientTick = lastProcessedClientTick;
        pkt.SelfPositionX = selfX;
        pkt.SelfPositionY = selfY;
        pkt.NetworkIds = columns.Ids;
        pkt.PositionsX = columns.PositionsX;
        pkt.PositionsY = columns.PositionsY;
        pkt.VelocitiesX = columns.VelocitiesX;
        pkt.VelocitiesY = columns.VelocitiesY;
        pkt.CurrentHealths = columns.Healths;
        pkt.JumpHeights = columns.JumpHeights;
        pkt.VisualEffects = columns.VisualEffects;
    }

    // The columns go back to the pool after the send; the (possibly pooled) packet must not keep pointing at them.
    internal static void ClearColumns(EntityDeltaBatch pkt)
    {
        pkt.NetworkIds = ReadOnlyMemory<ulong>.Empty;
        pkt.PositionsX = ReadOnlyMemory<float>.Empty;
        pkt.PositionsY = ReadOnlyMemory<float>.Empty;
        pkt.VelocitiesX = ReadOnlyMemory<float>.Empty;
        pkt.VelocitiesY = ReadOnlyMemory<float>.Empty;
        pkt.CurrentHealths = ReadOnlyMemory<float>.Empty;
        pkt.JumpHeights = ReadOnlyMemory<float>.Empty;
        pkt.VisualEffects = ReadOnlyMemory<ushort>.Empty;
    }
}
