// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Contracts.Maps.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Nalix.Framework.Injection;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;
using Nalix.Network.Connections;
using Nalix.Runtime.Extensions;

namespace Carbon.Host.Networking;

/// <summary>
/// Pushes world simulation AoI updates and map edits onto live transport connections
/// (routing high-frequency deltas and combat hits over Authenticated UDP when attached, with TCP fallback).
/// </summary>
internal sealed class WorldOutboundSink : IWorldOutboundSink
{
    private readonly SessionTransportRegistry _transportRegistry;
    private readonly ILogger<WorldOutboundSink> _logger;
    private readonly TypedObjectPool<DeltaColumns> _deltaColumns;
    private readonly TypedObjectPool<StatusEffectColumns> _statusEffectColumns;
    private readonly TypedObjectPool<CooldownColumns> _cooldownColumns;
    private readonly TypedObjectPool<TraderStockColumns> _traderStockColumns;
    private volatile IConnectionHub? _hub;
    private volatile IBufferPoolManager? _bufferPool;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldOutboundSink"/> class.
    /// </summary>
    /// <param name="transportRegistry">Stream and datagram connections by session.</param>
    /// <param name="logger">Send failures.</param>
    public WorldOutboundSink(SessionTransportRegistry transportRegistry, ILogger<WorldOutboundSink> logger)
    {
        _transportRegistry = transportRegistry ?? throw new ArgumentNullException(nameof(transportRegistry));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _ = ObjectPool.Default.SetMaxCapacity<DeltaColumns>(256);
        _deltaColumns = ObjectPool.Default.CreateTypedPool<DeltaColumns>();
        _ = ObjectPool.Default.SetMaxCapacity<StatusEffectColumns>(128);
        _statusEffectColumns = ObjectPool.Default.CreateTypedPool<StatusEffectColumns>();
        _ = ObjectPool.Default.SetMaxCapacity<CooldownColumns>(128);
        _cooldownColumns = ObjectPool.Default.CreateTypedPool<CooldownColumns>();
        _ = ObjectPool.Default.SetMaxCapacity<TraderStockColumns>(64);
        _traderStockColumns = ObjectPool.Default.CreateTypedPool<TraderStockColumns>();
    }

    /// <summary>Binds the live connection hub created by the host builder.</summary>
    public void AttachHub(IConnectionHub hub) =>
        _hub = hub ?? throw new ArgumentNullException(nameof(hub));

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
    public void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchPropChangedAsync(targets!, tileX, tileY, durability, isDestroyed, growthStage, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchStructureChangedAsync(targets!, tileX, tileY, structureType, doorState, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendCombatHit(ReadOnlySpan<ulong> recipientConnectionIds, ulong attackerNetworkId, ulong defenderNetworkId, float damage, float remainingHealth, bool isCritical, bool isKilled) =>
        this.SendCombatHit(recipientConnectionIds, attackerNetworkId, defenderNetworkId, damage, remainingHealth, isCritical, isKilled, statusEffectId: 0, statusEffectLevel: 0);

    /// <inheritdoc/>
    public void SendCombatHit(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId,
        byte statusEffectLevel)
    {
        if (recipientConnectionIds.IsEmpty)
        {
            return;
        }

        List<IDatagramTransport> datagramTargets = ListPool<IDatagramTransport>.Instance.Rent(recipientConnectionIds.Length);
        List<IConnection> streamTargets = ListPool<IConnection>.Instance.Rent(recipientConnectionIds.Length);
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            ulong recipientId = recipientConnectionIds[i];
            if (_transportRegistry.TryGetDatagramConnection(recipientId, out DatagramConnection? dg) &&
                dg is not null &&
                dg.Transport is IDatagramTransport dgramTransport)
            {
                datagramTargets.Add(dgramTransport);
            }
            else if (this.TryResolveConnection(recipientId, out IConnection? conn) && conn is not null)
            {
                streamTargets.Add(conn);
            }
        }

        if (datagramTargets.Count == 0 && streamTargets.Count == 0)
        {
            ListPool<IDatagramTransport>.Instance.Return(datagramTargets);
            ListPool<IConnection>.Instance.Return(streamTargets);
            return;
        }

        _ = DispatchCombatHitBroadcastAsync(
            datagramTargets,
            streamTargets,
            attackerNetworkId,
            defenderNetworkId,
            damage,
            remainingHealth,
            isCritical,
            isKilled,
            statusEffectId,
            statusEffectLevel,
            this.ResolveBufferPool(),
            _logger);
    }

    /// <inheritdoc/>
    public void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchInventorySlotChangedAsync(conn, slotIndex, itemId, quantity, durability, upgradeLevel, freshnessSeconds, _logger);
        }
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
        float maxHealth = 0f)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchEquipmentChangedAsync(targets!, entityNetworkId, headId, chestId, legsId, feetId, weaponId, weaponUpgrade, level, maxHealth, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerStatsSync(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default)
    {
        if (!this.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        CooldownColumns columns;
        if (cooldowns.IsEmpty)
        {
            columns = CooldownColumns.Empty;
        }
        else
        {
            columns = _cooldownColumns.Get();
            columns.CopyFrom(cooldowns);
        }

        _ = DispatchPlayerStatsSyncAsync(conn, snapshot, columns, _cooldownColumns, _logger);
    }

    /// <inheritdoc/>
    public void SendEntityAttackPhase(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchAttackPhaseAsync(targets!, snapshot, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendWalletSync(ulong connectionId, long gold, long diamonds, ulong sequence)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchWalletSyncAsync(conn, gold, diamonds, sequence, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendItemDurabilityAlert(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchItemDurabilityAlertAsync(conn, kind, itemId, upgradeLevel, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchStaminaStatusAsync(conn, exhausted, refusalCount, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendTraderStock(ulong connectionId, in TraderStockSnapshot stock)
    {
        if (!this.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        TraderStockColumns columns;
        if (stock.ItemIds.IsEmpty && stock.SellItemIds.IsEmpty)
        {
            columns = TraderStockColumns.Empty;
        }
        else
        {
            columns = _traderStockColumns.Get();
            columns.CopyFrom(in stock);
        }

        _ = DispatchTraderStockAsync(
            conn,
            stock.TraderNetworkId,
            stock.Kind,
            stock.Epoch,
            stock.SecondsUntilRestock,
            stock.CanRepair,
            columns,
            _traderStockColumns,
            _logger);
    }

    /// <inheritdoc/>
    public void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerDeathAsync(conn, death, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerOxygenAsync(conn, oxygen, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries)
    {
        if (!this.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        StatusEffectColumns columns;
        if (entries.Length == 0)
        {
            columns = StatusEffectColumns.Empty;
        }
        else
        {
            columns = _statusEffectColumns.Get();
            columns.CopyFrom(entries);
        }

        _ = DispatchStatusEffectsAsync(conn, columns, _statusEffectColumns, _logger);
    }

    /// <inheritdoc/>
    public void SendSkillCastBroadcast(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong casterNetworkId,
        byte abilitySlot,
        float aimX,
        float aimY)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchSkillCastAsync(targets!, casterNetworkId, abilitySlot, aimX, aimY, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendEnhancementAnnouncement(
        ReadOnlySpan<ulong> recipientConnectionIds,
        string playerName,
        ushort itemId,
        EnhancementOutcome outcome,
        byte level)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchEnhancementAnnouncementAsync(targets!, playerName, itemId, outcome, level, _logger);
        }
    }

    private bool TryCollectStreamTargets(ReadOnlySpan<ulong> recipientConnectionIds, out List<IConnection>? targets)
    {
        if (recipientConnectionIds.IsEmpty)
        {
            targets = null;
            return false;
        }

        List<IConnection> collected = ListPool<IConnection>.Instance.Rent(recipientConnectionIds.Length);
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            if (this.TryResolveConnection(recipientConnectionIds[i], out IConnection? conn) && conn is not null)
            {
                collected.Add(conn);
            }
        }

        if (collected.Count == 0)
        {
            ListPool<IConnection>.Instance.Return(collected);
            targets = null;
            return false;
        }

        targets = collected;
        return true;
    }

    private static async Task BroadcastToTargetsAsync<TPacket>(
        List<IConnection> targets,
        TPacket packet,
        string packetName,
        ILogger logger)
        where TPacket : IPacket
    {
        try
        {
            if (targets.Count == 1)
            {
                await SendSingleStreamAsync(targets[0], packet, packetName, logger).ConfigureAwait(false);
                return;
            }

            List<Task> pending = ListPool<Task>.Instance.Rent(targets.Count);
            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    pending.Add(SendSingleStreamAsync(targets[i], packet, packetName, logger));
                }

                await Task.WhenAll(pending).ConfigureAwait(false);
            }
            finally
            {
                ListPool<Task>.Instance.Return(pending, clearItems: true);
            }
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    private static async Task SendSingleStreamAsync<TPacket>(
        IConnection connection,
        TPacket packet,
        string packetName,
        ILogger logger)
        where TPacket : IPacket
    {
        try
        {
            await SendStreamAsync(connection, packet).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, packetName, ex);
        }
    }

    private static async Task DispatchPropChangedAsync(
        List<IConnection> targets,
        int tileX,
        int tileY,
        float durability,
        bool isDestroyed,
        byte growthStage,
        ILogger logger)
    {
        using PacketScope<MapPropChanged> lease = PacketFactory<MapPropChanged>.Acquire();
        MapPropChanged pkt = lease.Value;
        pkt.TileX = tileX;
        pkt.TileY = tileY;
        pkt.Durability = durability;
        pkt.IsDestroyed = isDestroyed;
        pkt.GrowthStage = growthStage;
        await BroadcastToTargetsAsync(targets, pkt, nameof(MapPropChanged), logger).ConfigureAwait(false);
    }

    private static async Task DispatchStructureChangedAsync(
        List<IConnection> targets,
        int tileX,
        int tileY,
        byte structureType,
        byte doorState,
        ILogger logger)
    {
        using PacketScope<MapStructureChanged> lease = PacketFactory<MapStructureChanged>.Acquire();
        MapStructureChanged pkt = lease.Value;
        pkt.TileX = tileX;
        pkt.TileY = tileY;
        pkt.StructureType = structureType;
        pkt.DoorState = doorState;
        await BroadcastToTargetsAsync(targets, pkt, nameof(MapStructureChanged), logger).ConfigureAwait(false);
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
        ILogger logger)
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
        await BroadcastToTargetsAsync(targets, pkt, nameof(EntityEquipmentChanged), logger).ConfigureAwait(false);
    }

    private static async Task DispatchAttackPhaseAsync(
        List<IConnection> targets,
        AttackPhaseSnapshot snapshot,
        ILogger logger)
    {
        using PacketScope<EntityAttackPhase> lease = PacketFactory<EntityAttackPhase>.Acquire();
        EntityAttackPhase pkt = lease.Value;
        pkt.NetworkId = snapshot.NetworkId;
        pkt.AttackKind = snapshot.AttackKind;
        pkt.Phase = snapshot.Phase;
        pkt.Shape = snapshot.Shape;
        pkt.TargetX = snapshot.TargetX;
        pkt.TargetY = snapshot.TargetY;
        pkt.DirectionX = snapshot.DirectionX;
        pkt.DirectionY = snapshot.DirectionY;
        pkt.AreaRadius = snapshot.AreaRadius;
        pkt.HalfAngleRadians = snapshot.HalfAngleRadians;
        pkt.PhaseDurationTicks = snapshot.PhaseDurationTicks;
        pkt.Progress = snapshot.Progress;
        await BroadcastToTargetsAsync(targets, pkt, nameof(EntityAttackPhase), logger).ConfigureAwait(false);
    }

    private static async Task DispatchSkillCastAsync(
        List<IConnection> targets,
        ulong casterNetworkId,
        byte abilitySlot,
        float aimX,
        float aimY,
        ILogger logger)
    {
        using PacketScope<SkillCastBroadcast> lease = PacketFactory<SkillCastBroadcast>.Acquire();
        SkillCastBroadcast pkt = lease.Value;
        pkt.CasterNetworkId = casterNetworkId;
        pkt.AbilitySlot = abilitySlot;
        pkt.AimX = aimX;
        pkt.AimY = aimY;
        await BroadcastToTargetsAsync(targets, pkt, nameof(SkillCastBroadcast), logger).ConfigureAwait(false);
    }

    private static async Task DispatchEnhancementAnnouncementAsync(
        List<IConnection> targets,
        string playerName,
        ushort itemId,
        EnhancementOutcome outcome,
        byte level,
        ILogger logger)
    {
        using PacketScope<EnhancementAnnouncement> lease = PacketFactory<EnhancementAnnouncement>.Acquire();
        EnhancementAnnouncement pkt = lease.Value;
        pkt.PlayerName = playerName ?? string.Empty;
        pkt.ItemId = itemId;
        pkt.Outcome = outcome;
        pkt.Level = level;
        await BroadcastToTargetsAsync(targets, pkt, nameof(EnhancementAnnouncement), logger).ConfigureAwait(false);
    }

    private static async Task DispatchConstructionChangedAsync(
        List<IConnection> targets,
        int tileX,
        int tileY,
        byte structureType,
        byte rotation,
        byte stage,
        byte size,
        float progress,
        bool isDeconstruction,
        ILogger logger)
    {
        using PacketScope<MapConstructionChanged> lease = PacketFactory<MapConstructionChanged>.Acquire();
        MapConstructionChanged pkt = lease.Value;
        pkt.TileX = tileX;
        pkt.TileY = tileY;
        pkt.StructureType = structureType;
        pkt.Rotation = rotation;
        pkt.Stage = stage;
        pkt.Size = size;
        pkt.Progress = progress;
        pkt.IsDeconstruction = isDeconstruction;
        await BroadcastToTargetsAsync(targets, pkt, nameof(MapConstructionChanged), logger).ConfigureAwait(false);
    }

    private bool TryResolveConnection(ulong connectionId, out IConnection? connection)
    {
        IConnectionHub? hub = _hub ?? _transportRegistry.ResolveHub();
        if (hub is null)
        {
            connection = null;
            return false;
        }

        _hub = hub;
        connection = hub.GetConnection(connectionId);
        if (connection is null && _logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("TryResolveConnection miss for ConnectionId={ConnectionId}", connectionId);
        }

        return connection is not null;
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

    private IBufferPoolManager? ResolveBufferPool() =>
        _bufferPool ??= InstanceManager.Instance.GetExistingInstance<IBufferPoolManager>();

    private static byte[] RentBuffer(IBufferPoolManager? bufferPool, int length) =>
        bufferPool is not null ? bufferPool.Rent(length) : ArrayPool<byte>.Shared.Rent(length);

    private static void ReturnBuffer(IBufferPoolManager? bufferPool, byte[] buffer)
    {
        if (bufferPool is not null)
        {
            bufferPool.Return(buffer);
        }
        else
        {
            ArrayPool<byte>.Shared.Return(buffer);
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
    }

    /// <inheritdoc/>
    public void SendConstructionChanged(
        ReadOnlySpan<ulong> recipientConnectionIds,
        int tileX,
        int tileY,
        byte structureType,
        byte rotation,
        byte stage,
        byte size,
        float progress,
        bool isDeconstruction)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchConstructionChangedAsync(targets!, tileX, tileY, structureType, rotation, stage, size, progress, isDeconstruction, _logger);
        }
    }

    private static async Task DispatchCombatHitBroadcastAsync(
        List<IDatagramTransport> datagramTargets,
        List<IConnection> streamTargets,
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId,
        byte statusEffectLevel,
        IBufferPoolManager? bufferPool,
        ILogger logger)
    {
        try
        {
            using PacketScope<CombatHit> lease = PacketFactory<CombatHit>.Acquire();
            CombatHit pkt = lease.Value;
            PopulateCombatHit(pkt, attackerNetworkId, defenderNetworkId, damage, remainingHealth, isCritical, isKilled, statusEffectId, statusEffectLevel);

            int totalTargets = datagramTargets.Count + streamTargets.Count;
            if (datagramTargets.Count > 0)
            {
                int length = pkt.Length;
                byte[] buffer = RentBuffer(bufferPool, length);
                try
                {
                    int written = pkt.Serialize(buffer.AsSpan(0, length));
                    ReadOnlyMemory<byte> payload = buffer.AsMemory(0, written);
                    if (totalTargets == 1)
                    {
                        await SendSingleDatagramAsync(datagramTargets[0], payload, nameof(CombatHit), logger).ConfigureAwait(false);
                    }
                    else
                    {
                        await FanOutCombatHitAsync(datagramTargets, streamTargets, payload, pkt, logger).ConfigureAwait(false);
                    }
                }
                finally
                {
                    ReturnBuffer(bufferPool, buffer);
                }

                return;
            }

            if (totalTargets == 1)
            {
                await SendSingleStreamAsync(streamTargets[0], pkt, nameof(CombatHit), logger).ConfigureAwait(false);
            }
            else
            {
                await FanOutCombatHitAsync(datagramTargets, streamTargets, ReadOnlyMemory<byte>.Empty, pkt, logger).ConfigureAwait(false);
            }
        }
        finally
        {
            ListPool<IDatagramTransport>.Instance.Return(datagramTargets);
            ListPool<IConnection>.Instance.Return(streamTargets);
        }
    }

    private static async Task FanOutCombatHitAsync(
        List<IDatagramTransport> datagramTargets,
        List<IConnection> streamTargets,
        ReadOnlyMemory<byte> datagramPayload,
        CombatHit pkt,
        ILogger logger)
    {
        List<Task> pending = ListPool<Task>.Instance.Rent(datagramTargets.Count + streamTargets.Count);
        try
        {
            for (int i = 0; i < datagramTargets.Count; i++)
            {
                pending.Add(SendSingleDatagramAsync(datagramTargets[i], datagramPayload, nameof(CombatHit), logger));
            }

            for (int i = 0; i < streamTargets.Count; i++)
            {
                pending.Add(SendSingleStreamAsync(streamTargets[i], pkt, nameof(CombatHit), logger));
            }

            await Task.WhenAll(pending).ConfigureAwait(false);
        }
        finally
        {
            ListPool<Task>.Instance.Return(pending, clearItems: true);
        }
    }

    private static async Task SendSingleDatagramAsync(
        IDatagramTransport transport,
        ReadOnlyMemory<byte> payload,
        string packetName,
        ILogger logger)
    {
        try
        {
            await transport.SendAsync(payload, DeliveryMethod.ReliableUnordered, channel: 2, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, packetName, ex);
        }
    }

    /// <summary>Fills a pooled combat hit; the status fields are reset on every use, so a recycled packet never keeps a level.</summary>
    internal static void PopulateCombatHit(
        CombatHit pkt,
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId,
        byte statusEffectLevel)
    {
        pkt.StatusEffectId = statusEffectId;
        pkt.StatusEffectLevel = statusEffectLevel;
        pkt.AttackerNetworkId = attackerNetworkId;
        pkt.DefenderNetworkId = defenderNetworkId;
        pkt.Damage = damage;
        pkt.RemainingHealth = remainingHealth;
        pkt.IsCritical = isCritical;
        pkt.IsKilled = isKilled;
    }

    private static async Task SendSerializedDatagramAsync(
        IDatagramTransport transport,
        IPacket packet,
        DeliveryMethod method,
        byte channel,
        IBufferPoolManager? bufferPool)
    {
        int length = packet.Length;
        byte[] buffer = RentBuffer(bufferPool, length);
        try
        {
            int written = packet.Serialize(buffer.AsSpan(0, length));
            await transport.SendAsync(buffer.AsMemory(0, written), method, channel, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            ReturnBuffer(bufferPool, buffer);
        }
    }

    private static async Task DispatchInventorySlotChangedAsync(
        IConnection connection,
        ushort slotIndex,
        uint itemId,
        int quantity,
        float durability,
        byte upgradeLevel,
        float freshnessSeconds,
        ILogger logger)
    {
        try
        {
            using PacketScope<InventorySlotChanged> lease = PacketFactory<InventorySlotChanged>.Acquire();
            InventorySlotChanged pkt = lease.Value;
            pkt.SlotIndex = slotIndex;
            pkt.ItemId = (ushort)itemId;
            pkt.Count = quantity;
            pkt.Durability = durability;
            pkt.UpgradeLevel = upgradeLevel;
            pkt.FreshnessSeconds = freshnessSeconds;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(InventorySlotChanged), ex);
        }
    }

    private static async Task DispatchPlayerStatsSyncAsync(
        IConnection connection,
        PlayerStatsSnapshot snapshot,
        CooldownColumns cooldowns,
        TypedObjectPool<CooldownColumns> pool,
        ILogger logger)
    {
        try
        {
            using PacketScope<PlayerStatsSync> lease = PacketFactory<PlayerStatsSync>.Acquire();
            PlayerStatsSync pkt = lease.Value;
            PopulatePlayerStatsSync(pkt, in snapshot, cooldowns);

            try
            {
                await SendStreamAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                ClearPlayerStatsColumns(pkt);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PlayerStatsSync), ex);
        }
        finally
        {
            if (!ReferenceEquals(cooldowns, CooldownColumns.Empty))
            {
                pool.Return(cooldowns);
            }
        }
    }

    internal static void PopulatePlayerStatsSync(
        PlayerStatsSync pkt,
        in PlayerStatsSnapshot snapshot,
        CooldownColumns cooldowns)
    {
        pkt.Level = snapshot.Level;
        pkt.Experience = snapshot.Experience;
        pkt.XpToNextLevel = snapshot.XpToNextLevel;
        pkt.CurrentHealth = snapshot.CurrentHealth;
        pkt.MaxHealth = snapshot.MaxHealth;
        pkt.CurrentMana = snapshot.CurrentMana;
        pkt.MaxMana = snapshot.MaxMana;
        pkt.CurrentStamina = snapshot.CurrentStamina;
        pkt.MaxStamina = snapshot.MaxStamina;
        pkt.Defense = snapshot.Defense;
        pkt.LeveledUp = snapshot.LeveledUp;
        pkt.Traits = snapshot.Traits;
        pkt.UnlockedSkillMask = snapshot.UnlockedSkillMask;
        pkt.UnspentStatPoints = snapshot.UnspentStatPoints;
        pkt.UnspentSkillPoints = snapshot.UnspentSkillPoints;
        pkt.ProgressionBlob = snapshot.ProgressionBlob;
        pkt.CooldownSkillIds = cooldowns.SkillIds;
        pkt.CooldownRemainingSeconds = cooldowns.RemainingSeconds;
        pkt.Food = snapshot.Needs.Food;
        pkt.MaxFood = snapshot.Needs.MaxFood;
        pkt.HungerState = snapshot.Needs.HungerState;
        pkt.Malnutrition = snapshot.Needs.Malnutrition;
        pkt.Mood = snapshot.Needs.Mood;
        pkt.FoodPoisoned = snapshot.Needs.FoodPoisoned;
        pkt.EatProgress = snapshot.Needs.EatProgress;
        pkt.Rest = snapshot.Needs.Rest;
        pkt.MaxRest = snapshot.Needs.MaxRest;
        pkt.RestState = snapshot.Needs.RestState;
        pkt.RestMode = snapshot.Needs.RestMode;
    }

    internal static void ClearPlayerStatsColumns(PlayerStatsSync pkt)
    {
        pkt.ProgressionBlob = ReadOnlyMemory<byte>.Empty;
        pkt.CooldownSkillIds = ReadOnlyMemory<ushort>.Empty;
        pkt.CooldownRemainingSeconds = ReadOnlyMemory<float>.Empty;
    }

    private static async Task DispatchWalletSyncAsync(IConnection connection, long gold, long diamonds, ulong sequence, ILogger logger)
    {
        try
        {
            using PacketScope<WalletSync> lease = PacketFactory<WalletSync>.Acquire();
            WalletSync pkt = lease.Value;
            pkt.Gold = gold;
            pkt.Diamonds = diamonds;
            pkt.Sequence = sequence;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(WalletSync), ex);
        }
    }

    private static async Task DispatchItemDurabilityAlertAsync(IConnection connection, DurabilityAlertKind kind, uint itemId, byte upgradeLevel, ILogger logger)
    {
        try
        {
            using PacketScope<ItemDurabilityAlert> lease = PacketFactory<ItemDurabilityAlert>.Acquire();
            ItemDurabilityAlert pkt = lease.Value;
            pkt.Kind = kind;
            pkt.ItemId = (ushort)itemId;
            pkt.UpgradeLevel = upgradeLevel;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(ItemDurabilityAlert), ex);
        }
    }

    private static async Task DispatchStaminaStatusAsync(IConnection connection, bool exhausted, uint refusalCount, ILogger logger)
    {
        try
        {
            using PacketScope<StaminaStatusSync> lease = PacketFactory<StaminaStatusSync>.Acquire();
            StaminaStatusSync pkt = lease.Value;
            pkt.Exhausted = exhausted;
            pkt.RefusalCount = refusalCount;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(StaminaStatusSync), ex);
        }
    }

    private static async Task DispatchPlayerDeathAsync(IConnection connection, PlayerDeathSnapshot death, ILogger logger)
    {
        try
        {
            using PacketScope<PlayerDeath> lease = PacketFactory<PlayerDeath>.Acquire();
            PlayerDeath pkt = lease.Value;
            pkt.Cause = death.Cause;
            pkt.KillerArchetypeId = death.KillerArchetypeId;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PlayerDeath), ex);
        }
    }

    private static async Task DispatchPlayerOxygenAsync(IConnection connection, PlayerOxygenSnapshot oxygen, ILogger logger)
    {
        try
        {
            using PacketScope<PlayerOxygenSync> lease = PacketFactory<PlayerOxygenSync>.Acquire();
            PlayerOxygenSync pkt = lease.Value;
            pkt.OxygenMs = oxygen.OxygenMs;
            pkt.MaxOxygenMs = oxygen.MaxOxygenMs;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PlayerOxygenSync), ex);
        }
    }

    private static async Task DispatchTraderStockAsync(
        IConnection connection,
        ulong traderNetworkId,
        TraderKind kind,
        long epoch,
        int secondsUntilRestock,
        bool canRepair,
        TraderStockColumns columns,
        TypedObjectPool<TraderStockColumns> pool,
        ILogger logger)
    {
        try
        {
            using PacketScope<TraderStock> lease = PacketFactory<TraderStock>.Acquire();
            PopulateTraderStock(lease.Value, traderNetworkId, kind, epoch, secondsUntilRestock, canRepair, columns);
            try
            {
                await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
            }
            finally
            {
                ClearTraderStockColumns(lease.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(TraderStock), ex);
        }
        finally
        {
            if (!ReferenceEquals(columns, TraderStockColumns.Empty))
            {
                pool.Return(columns);
            }
        }
    }

    internal static void PopulateTraderStock(
        TraderStock pkt,
        ulong traderNetworkId,
        TraderKind kind,
        long epoch,
        int secondsUntilRestock,
        bool canRepair,
        TraderStockColumns columns)
    {
        pkt.TraderNetworkId = traderNetworkId;
        pkt.Kind = kind;
        pkt.Epoch = epoch;
        pkt.SecondsUntilRestock = secondsUntilRestock;
        pkt.ItemIds = columns.ItemIds;
        pkt.UnitPrices = columns.UnitPrices;
        pkt.Stocked = columns.Stocked;
        pkt.Remaining = columns.Remaining;
        pkt.SellItemIds = columns.SellItemIds;
        pkt.SellPrices = columns.SellPrices;
        pkt.CanRepair = canRepair;
    }

    internal static void ClearTraderStockColumns(TraderStock pkt)
    {
        pkt.ItemIds = ReadOnlyMemory<ushort>.Empty;
        pkt.UnitPrices = ReadOnlyMemory<int>.Empty;
        pkt.Stocked = ReadOnlyMemory<ushort>.Empty;
        pkt.Remaining = ReadOnlyMemory<ushort>.Empty;
        pkt.SellItemIds = ReadOnlyMemory<ushort>.Empty;
        pkt.SellPrices = ReadOnlyMemory<int>.Empty;
    }

    /// <summary>Copies the owner's effect list (ADR-029 D9, with levels per ADR-036 D4) into the packet's parallel columns.</summary>
    internal static void PopulateStatusEffectSync(StatusEffectSync pkt, ReadOnlySpan<StatusEffectEntry> entries)
    {
        if (entries.Length == 0)
        {
            PopulateStatusEffectSync(pkt, StatusEffectColumns.Empty);
            return;
        }

        StatusEffectColumns columns = new();
        columns.CopyFrom(entries);
        PopulateStatusEffectSync(pkt, columns);
    }

    /// <summary>Assigns pre-populated <paramref name="columns"/> to the packet's parallel columns.</summary>
    internal static void PopulateStatusEffectSync(StatusEffectSync pkt, StatusEffectColumns columns)
    {
        pkt.EffectIds = columns.EffectIds;
        pkt.Stacks = columns.Stacks;
        pkt.RemainingMs = columns.RemainingMs;
        pkt.DurationMs = columns.DurationMs;
        pkt.Magnitudes = columns.Magnitudes;
        pkt.SourceKinds = columns.SourceKinds;
        pkt.SourceIds = columns.SourceIds;
        pkt.Levels = columns.Levels;
    }

    internal static void ClearStatusEffectColumns(StatusEffectSync pkt)
    {
        pkt.EffectIds = ReadOnlyMemory<ushort>.Empty;
        pkt.Stacks = ReadOnlyMemory<byte>.Empty;
        pkt.RemainingMs = ReadOnlyMemory<uint>.Empty;
        pkt.DurationMs = ReadOnlyMemory<uint>.Empty;
        pkt.Magnitudes = ReadOnlyMemory<float>.Empty;
        pkt.SourceKinds = ReadOnlyMemory<byte>.Empty;
        pkt.SourceIds = ReadOnlyMemory<ushort>.Empty;
        pkt.Levels = ReadOnlyMemory<byte>.Empty;
    }

    private static async Task DispatchStatusEffectsAsync(
        IConnection connection,
        StatusEffectColumns columns,
        TypedObjectPool<StatusEffectColumns> pool,
        ILogger logger)
    {
        try
        {
            using PacketScope<StatusEffectSync> lease = PacketFactory<StatusEffectSync>.Acquire();
            PopulateStatusEffectSync(lease.Value, columns);
            try
            {
                await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
            }
            finally
            {
                ClearStatusEffectColumns(lease.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(StatusEffectSync), ex);
        }
        finally
        {
            if (!ReferenceEquals(columns, StatusEffectColumns.Empty))
            {
                pool.Return(columns);
            }
        }
    }

    private static ValueTask SendStreamAsync<TPacket>(IConnection connection, TPacket packet)
        where TPacket : IPacket =>
        connection.SendAsync(packet, enableEncrypt: connection.Algorithm != CipherSuiteType.None, CancellationToken.None);

    private static void LogSendFailure(ILogger logger, string packetName, Exception ex)
    {
        if (logger.IsEnabled(LogLevel.Debug))
        {
            logger.LogDebug(ex, "Outbound push failed for {PacketType}", packetName);
        }
    }
}
