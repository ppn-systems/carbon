// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Skills.S2C;
using Nalix.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Runtime.Networking.Sinks.Combat;

/// <summary>Hits, casts, acts and attack phases; hits go by datagram when the player has one.</summary>
internal sealed class CombatEventSink : ICombatEventSink
{
    private readonly StreamSender _sender;

    public CombatEventSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendCombatHitEvent(ReadOnlySpan<ulong> recipientConnectionIds, in CombatHitSnapshot hit)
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
            if (_sender.TryResolveDatagram(recipientId, out IDatagramTransport? dgramTransport))
            {
                datagramTargets.Add(dgramTransport!);
            }
            else if (_sender.TryResolveConnection(recipientId, out IConnection? conn) && conn is not null)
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

        _ = DispatchCombatHitBroadcastAsync(datagramTargets, streamTargets, hit, _sender.ResolveBufferPool(), _sender);
    }

    /// <inheritdoc/>
    public void SendEntityAttackPhaseEvent(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchAttackPhaseAsync(targets!, snapshot, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendChargeLitEvent(ReadOnlySpan<ulong> recipientConnectionIds, in ChargeLitSnapshot charge)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchChargeLitAsync(targets!, charge, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendSkillCastEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong casterNetworkId,
        byte abilitySlot,
        float aimX,
        float aimY,
        byte skillRank)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchSkillCastAsync(targets!, casterNetworkId, abilitySlot, aimX, aimY, skillRank, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerActedEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong networkId,
        PlayerAct act,
        ushort itemId,
        float aimX,
        float aimY)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchPlayerActedEventAsync(targets!, networkId, act, itemId, aimX, aimY, _sender);
        }
    }

    private static async Task DispatchChargeLitAsync(List<IConnection> targets, ChargeLitSnapshot charge, StreamSender sender)
    {
        try
        {
            using PacketScope<ChargeLitEvent> lease = PacketFactory<ChargeLitEvent>.Acquire();
            ChargeLitEvent pkt = lease.Value;
            pkt.FromX = charge.FromX;
            pkt.FromY = charge.FromY;
            pkt.X = charge.X;
            pkt.Y = charge.Y;
            pkt.ReachTiles = charge.ReachTiles;
            pkt.BlastTick = charge.BlastTick;
            await sender.BroadcastAsync(targets, pkt, nameof(ChargeLitEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ChargeLitEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchPlayerActedEventAsync(
        List<IConnection> targets,
        ulong networkId,
        PlayerAct act,
        ushort itemId,
        float aimX,
        float aimY,
        StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerActedEvent> lease = PacketFactory<PlayerActedEvent>.Acquire();
            PlayerActedEvent pkt = lease.Value;
            pkt.NetworkId = networkId;
            pkt.Act = act;
            pkt.ItemId = itemId;
            pkt.AimX = aimX;
            pkt.AimY = aimY;
            await sender.BroadcastAsync(targets, pkt, nameof(PlayerActedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerActedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchAttackPhaseAsync(
        List<IConnection> targets,
        AttackPhaseSnapshot snapshot,
        StreamSender sender)
    {
        try
        {
            using PacketScope<EntityAttackPhaseEvent> lease = PacketFactory<EntityAttackPhaseEvent>.Acquire();
            EntityAttackPhaseEvent pkt = lease.Value;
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
            pkt.VisualVfxId = (VfxClipId)snapshot.VisualVfxId;
            await sender.BroadcastAsync(targets, pkt, nameof(EntityAttackPhaseEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityAttackPhaseEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchSkillCastAsync(
        List<IConnection> targets,
        ulong casterNetworkId,
        byte abilitySlot,
        float aimX,
        float aimY,
        byte skillRank,
        StreamSender sender)
    {
        try
        {
            using PacketScope<SkillCastEvent> lease = PacketFactory<SkillCastEvent>.Acquire();
            SkillCastEvent pkt = lease.Value;
            pkt.CasterNetworkId = casterNetworkId;
            pkt.AbilitySlot = abilitySlot;
            pkt.AimX = aimX;
            pkt.AimY = aimY;
            pkt.SkillRank = skillRank;
            await sender.BroadcastAsync(targets, pkt, nameof(SkillCastEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(SkillCastEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchCombatHitBroadcastAsync(
        List<IDatagramTransport> datagramTargets,
        List<IConnection> streamTargets,
        CombatHitSnapshot hit,
        IBufferPoolManager? bufferPool,
        StreamSender sender)
    {
        try
        {
            using PacketScope<CombatHitEvent> lease = PacketFactory<CombatHitEvent>.Acquire();
            CombatHitEvent pkt = lease.Value;
            PopulateCombatHitEvent(pkt, in hit);

            int totalTargets = datagramTargets.Count + streamTargets.Count;
            if (datagramTargets.Count > 0)
            {
                int length = pkt.Length;
                byte[] buffer = StreamSender.RentBuffer(bufferPool, length);
                try
                {
                    int written = pkt.Serialize(buffer.AsSpan(0, length));
                    ReadOnlyMemory<byte> payload = buffer.AsMemory(0, written);
                    if (totalTargets == 1)
                    {
                        await SendSingleDatagramAsync(datagramTargets[0], payload, nameof(CombatHitEvent), sender).ConfigureAwait(false);
                    }
                    else
                    {
                        await FanOutCombatHitAsync(datagramTargets, streamTargets, payload, pkt, sender).ConfigureAwait(false);
                    }
                }
                finally
                {
                    StreamSender.ReturnBuffer(bufferPool, buffer);
                }

                return;
            }

            if (totalTargets == 1)
            {
                await sender.SendAsync(streamTargets[0], pkt, nameof(CombatHitEvent)).ConfigureAwait(false);
            }
            else
            {
                await FanOutCombatHitAsync(datagramTargets, streamTargets, ReadOnlyMemory<byte>.Empty, pkt, sender).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(CombatHitEvent), ex);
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
        CombatHitEvent pkt,
        StreamSender sender)
    {
        List<Task>? pending = null;
        int total = datagramTargets.Count + streamTargets.Count;
        for (int i = 0; i < datagramTargets.Count; i++)
        {
            ValueTask vt = SendSingleDatagramAsync(datagramTargets[i], datagramPayload, nameof(CombatHitEvent), sender);
            if (!vt.IsCompletedSuccessfully)
            {
                pending ??= ListPool<Task>.Instance.Rent(total - i);
                pending.Add(vt.AsTask());
            }
        }

        for (int i = 0; i < streamTargets.Count; i++)
        {
            ValueTask vt = sender.SendAsync(streamTargets[i], pkt, nameof(CombatHitEvent));
            if (!vt.IsCompletedSuccessfully)
            {
                pending ??= ListPool<Task>.Instance.Rent(streamTargets.Count - i);
                pending.Add(vt.AsTask());
            }
        }

        return pending is null ? ValueTask.CompletedTask : StreamSender.AwaitAllAsync(pending);
    }

    private static ValueTask SendSingleDatagramAsync(
        IDatagramTransport transport,
        ReadOnlyMemory<byte> payload,
        string packetName,
        StreamSender sender)
    {
        try
        {
            ValueTask vt = transport.SendAsync(payload, DeliveryMethod.ReliableUnordered, channel: 2, CancellationToken.None);
            if (vt.IsCompletedSuccessfully)
            {
                return ValueTask.CompletedTask;
            }

            return sender.ObserveAsync(vt, packetName);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(packetName, ex);
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Fills a pooled combat hit; the status fields are reset on every use, so a recycled packet never keeps a level.</summary>
    internal static void PopulateCombatHitEvent(CombatHitEvent pkt, in CombatHitSnapshot hit)
    {
        pkt.StatusEffectId = hit.StatusEffectId;
        pkt.StatusEffectLevel = hit.StatusEffectLevel;
        pkt.AttackerNetworkId = hit.AttackerNetworkId;
        pkt.DefenderNetworkId = hit.DefenderNetworkId;
        pkt.Damage = hit.Damage;
        pkt.RemainingHealth = hit.RemainingHealth;
        pkt.IsCritical = hit.IsCritical;
        pkt.IsKilled = hit.IsKilled;
    }
}
