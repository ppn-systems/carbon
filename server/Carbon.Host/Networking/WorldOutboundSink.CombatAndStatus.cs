// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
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
    public void SendEntityAttackPhase(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchAttackPhaseAsync(targets!, snapshot, _logger);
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
        float aimY) =>
        this.SendSkillCastBroadcast(recipientConnectionIds, casterNetworkId, abilitySlot, aimX, aimY, skillRank: 1);

    /// <inheritdoc/>
    public void SendSkillCastBroadcast(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong casterNetworkId,
        byte abilitySlot,
        float aimX,
        float aimY,
        byte skillRank)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchSkillCastAsync(targets!, casterNetworkId, abilitySlot, aimX, aimY, skillRank, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerActed(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong networkId,
        PlayerAct act,
        ushort itemId,
        float aimX,
        float aimY)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchPlayerActedAsync(targets!, networkId, act, itemId, aimX, aimY, _logger);
        }
    }

    private static async Task DispatchPlayerActedAsync(
        List<IConnection> targets,
        ulong networkId,
        PlayerAct act,
        ushort itemId,
        float aimX,
        float aimY,
        ILogger logger)
    {
        try
        {
            using PacketScope<PlayerActed> lease = PacketFactory<PlayerActed>.Acquire();
            PlayerActed pkt = lease.Value;
            pkt.NetworkId = networkId;
            pkt.Act = act;
            pkt.ItemId = itemId;
            pkt.AimX = aimX;
            pkt.AimY = aimY;
            await BroadcastToTargetsAsync(targets, pkt, nameof(PlayerActed), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PlayerActed), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    private static async Task DispatchAttackPhaseAsync(
        List<IConnection> targets,
        AttackPhaseSnapshot snapshot,
        ILogger logger)
    {
        try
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
            pkt.VisualVfxId = snapshot.VisualVfxId;
            await BroadcastToTargetsAsync(targets, pkt, nameof(EntityAttackPhase), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(EntityAttackPhase), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    private static async Task DispatchSkillCastAsync(
        List<IConnection> targets,
        ulong casterNetworkId,
        byte abilitySlot,
        float aimX,
        float aimY,
        byte skillRank,
        ILogger logger)
    {
        try
        {
            using PacketScope<SkillCastBroadcast> lease = PacketFactory<SkillCastBroadcast>.Acquire();
            SkillCastBroadcast pkt = lease.Value;
            pkt.CasterNetworkId = casterNetworkId;
            pkt.AbilitySlot = abilitySlot;
            pkt.AimX = aimX;
            pkt.AimY = aimY;
            pkt.SkillRank = skillRank;
            await BroadcastToTargetsAsync(targets, pkt, nameof(SkillCastBroadcast), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(SkillCastBroadcast), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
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
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(CombatHit), ex);
        }
        finally
        {
            ListPool<IDatagramTransport>.Instance.Return(datagramTargets);
            ListPool<IConnection>.Instance.Return(streamTargets);
        }
    }

    private static ValueTask FanOutCombatHitAsync(
        List<IDatagramTransport> datagramTargets,
        List<IConnection> streamTargets,
        ReadOnlyMemory<byte> datagramPayload,
        CombatHit pkt,
        ILogger logger)
    {
        List<Task>? pending = null;
        int total = datagramTargets.Count + streamTargets.Count;
        for (int i = 0; i < datagramTargets.Count; i++)
        {
            ValueTask vt = SendSingleDatagramAsync(datagramTargets[i], datagramPayload, nameof(CombatHit), logger);
            if (!vt.IsCompletedSuccessfully)
            {
                pending ??= ListPool<Task>.Instance.Rent(total - i);
                pending.Add(vt.AsTask());
            }
        }

        for (int i = 0; i < streamTargets.Count; i++)
        {
            ValueTask vt = SendSingleStreamAsync(streamTargets[i], pkt, nameof(CombatHit), logger);
            if (!vt.IsCompletedSuccessfully)
            {
                pending ??= ListPool<Task>.Instance.Rent(streamTargets.Count - i);
                pending.Add(vt.AsTask());
            }
        }

        return pending is null ? ValueTask.CompletedTask : AwaitPendingAsync(pending);
    }

    private static ValueTask SendSingleDatagramAsync(
        IDatagramTransport transport,
        ReadOnlyMemory<byte> payload,
        string packetName,
        ILogger logger)
    {
        try
        {
            ValueTask vt = transport.SendAsync(payload, DeliveryMethod.ReliableUnordered, channel: 2, CancellationToken.None);
            if (vt.IsCompletedSuccessfully)
            {
                return ValueTask.CompletedTask;
            }

            return AwaitStreamWithLogAsync(vt, packetName, logger);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, packetName, ex);
            return ValueTask.CompletedTask;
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
}
