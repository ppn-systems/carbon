// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;
using Nalix.Network.Connections;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Host.Networking.Columns;

namespace Carbon.Host.Networking;

internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendEntitySpawn(ulong connectionId, in EntitySpawnSnapshot spawn)
    {
        if (!this.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        _ = DispatchEntitySpawnAsync(conn, spawn, _logger);
    }

    /// <inheritdoc/>
    public void SendEntityDespawn(ulong connectionId, ulong networkId)
    {
        if (!this.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        _ = DispatchEntityDespawnAsync(conn, networkId, _logger);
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

        if (_transportRegistry.TryGetDatagramConnection(connectionId, out DatagramConnection? dg) &&
            dg is not null &&
            dg.Transport is IDatagramTransport datagramTransport)
        {
            dgram = datagramTransport;
        }
        else if (!this.TryResolveConnection(connectionId, out streamConn) || streamConn is null)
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
            _ = DispatchEntityDeltaBatchDatagramAsync(dgram, serverTick, lastProcessedClientTick, selfX, selfY, columns, _deltaColumns, this.ResolveBufferPool(), _logger);
            return;
        }

        _ = DispatchEntityDeltaBatchAsync(streamConn!, serverTick, lastProcessedClientTick, selfX, selfY, columns, _deltaColumns, _logger);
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
        ushort level,
        float maxHealth = 0f,
        byte weaponEnchantLines = 0,
        ArmorVfxSnapshot armorFx = default,
        ushort equippedTitleId = 0)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchEquipmentChangedAsync(targets!, entityNetworkId, headId, chestId, legsId, feetId, weaponId, weaponUpgrade, level, maxHealth, weaponEnchantLines, armorFx, equippedTitleId, _logger);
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
        ushort level,
        float maxHealth,
        byte weaponEnchantLines,
        ArmorVfxSnapshot armorFx,
        ushort equippedTitleId,
        ILogger logger)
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
            pkt.Level = level;
            pkt.MaxHealth = maxHealth;
            pkt.WeaponEnchantLines = weaponEnchantLines;
            FillArmorFx(pkt, in armorFx);
            pkt.EquippedTitleId = equippedTitleId;
            await BroadcastToTargetsAsync(targets, pkt, nameof(EntityEquipmentChanged), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(EntityEquipmentChanged), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    private static async Task DispatchEntitySpawnAsync(
        IConnection connection,
        EntitySpawnSnapshot spawn,
        ILogger logger)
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
            pkt.EquippedTitleId = spawn.EquippedTitleId;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(EntitySpawn), ex);
        }
    }

    private static async Task DispatchEntityDespawnAsync(
        IConnection connection,
        ulong networkId,
        ILogger logger)
    {
        try
        {
            using PacketScope<EntityDespawn> lease = PacketFactory<EntityDespawn>.Acquire();
            EntityDespawn pkt = lease.Value;
            pkt.NetworkId = networkId;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(EntityDespawn), ex);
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
        ILogger logger)
    {
        try
        {
            using PacketScope<EntityDeltaBatch> lease = PacketFactory<EntityDeltaBatch>.Acquire();
            PopulateEntityDeltaBatch(lease.Value, serverTick, lastProcessedClientTick, selfX, selfY, columns);
            try
            {
                await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
            }
            finally
            {
                ClearColumns(lease.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(EntityDeltaBatch), ex);
        }
        finally
        {
            if (!ReferenceEquals(columns, DeltaColumns.Empty))
            {
                pool.Return(columns);
            }
        }
    }

    private static async Task DispatchEntityDeltaBatchDatagramAsync(
        IDatagramTransport transport,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        DeltaColumns columns,
        TypedObjectPool<DeltaColumns> pool,
        IBufferPoolManager? bufferPool,
        ILogger logger)
    {
        try
        {
            using PacketScope<EntityDeltaBatch> lease = PacketFactory<EntityDeltaBatch>.Acquire();
            PopulateEntityDeltaBatch(lease.Value, serverTick, lastProcessedClientTick, selfX, selfY, columns);
            try
            {
                await SendSerializedDatagramAsync(transport, lease.Value, DeliveryMethod.UnreliableSequenced, channel: 1, bufferPool).ConfigureAwait(false);
            }
            finally
            {
                ClearColumns(lease.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(EntityDeltaBatch), ex);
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
