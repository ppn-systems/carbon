// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Contracts.Items.Bags;
using Carbon.Contracts.Items.Bags.S2C;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Entities.Death.S2C;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Days.S2C;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Runtime.Networking.Rows;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Runtime.Networking.Sinks.Replication;

/// <summary>What one player's own state shows.</summary>
internal sealed class PlayerStateSink : IPlayerStateSink
{
    private readonly StreamSender _sender;
    private readonly TypedObjectPool<CooldownRows> _cooldownRows;

    public PlayerStateSink(StreamSender sender)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _cooldownRows = ObjectPool.Default.CreateTypedPool<CooldownRows>();
    }

    /// <inheritdoc/>
    public void SendInventorySlotChangedEvent(ulong connectionId, in ItemSlotWire slot)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchInventorySlotChangedEventAsync(conn, slot, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerStatsChangedEvent(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default)
    {
        if (!_sender.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        CooldownRows rows;
        if (cooldowns.IsEmpty)
        {
            rows = CooldownRows.Empty;
        }
        else
        {
            rows = _cooldownRows.Get();
            rows.CopyFrom(cooldowns);
        }

        _ = DispatchPlayerStatsChangedEventAsync(conn, snapshot, rows, _cooldownRows, _sender);
    }

    /// <inheritdoc/>
    public void SendJourneyChangedEvent(ulong connectionId, JourneyPhase phase, JourneyKind kind, JourneyStop reason, JourneyGoal goal, ulong goalId, uint milliseconds)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchJourneyChangedEventAsync(conn, new JourneyNewsColumns(phase, kind, reason, goal, goalId, milliseconds), _sender);
        }
    }

    private static async Task DispatchJourneyChangedEventAsync(IConnection connection, JourneyNewsColumns news, StreamSender sender)
    {
        try
        {
            using PacketScope<JourneyChangedEvent> lease = PacketFactory<JourneyChangedEvent>.Acquire();
            JourneyChangedEvent packet = lease.Value;
            packet.Phase = news.Phase;
            packet.Kind = news.Kind;
            packet.Stop = news.Stop;
            packet.Goal = news.Goal;
            packet.GoalId = news.GoalId;
            packet.Milliseconds = news.Milliseconds;
            await StreamSender.WriteAsync(connection, packet).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(JourneyChangedEvent), ex);
        }
    }

    /// <inheritdoc/>
    public void SendNightSleepChangedEvent(ulong connectionId, NightSleepState state)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchNightSleepChangedEventAsync(conn, state, _sender);
        }
    }

    private static async Task DispatchNightSleepChangedEventAsync(IConnection connection, NightSleepState state, StreamSender sender)
    {
        try
        {
            using PacketScope<NightSleepChangedEvent> lease = PacketFactory<NightSleepChangedEvent>.Acquire();
            NightSleepChangedEvent packet = lease.Value;
            packet.State = state;
            await StreamSender.WriteAsync(connection, packet).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(NightSleepChangedEvent), ex);
        }
    }

    private readonly record struct JourneyNewsColumns(
        JourneyPhase Phase, JourneyKind Kind, JourneyStop Stop, JourneyGoal Goal, ulong GoalId, uint Milliseconds);

    /// <inheritdoc/>
    public void SendItemDurabilityAlertEvent(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchItemDurabilityAlertEventAsync(conn, kind, itemId, upgradeLevel, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendItemBagOpenedEvent(ulong connectionId, ushort bagItemId, ItemBagDropWire[] drops, ushort[] passing)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchItemBagOpenedEventAsync(conn, bagItemId, drops, passing, _sender);
        }
    }

    private static async Task DispatchItemBagOpenedEventAsync(
        IConnection connection, ushort bagItemId, ItemBagDropWire[] drops, ushort[] passing, StreamSender sender)
    {
        try
        {
            using PacketScope<ItemBagOpenedEvent> lease = PacketFactory<ItemBagOpenedEvent>.Acquire();
            ItemBagOpenedEvent packet = lease.Value;
            packet.BagItemId = bagItemId;
            packet.Drops = drops;
            packet.Passing = passing;
            await StreamSender.WriteAsync(connection, packet).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ItemBagOpenedEvent), ex);
        }
    }

    /// <inheritdoc/>
    public void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchStaminaStatusAsync(conn, exhausted, refusalCount, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendSoakChangedEvent(ulong connectionId, uint milliseconds)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchSoakChangedAsync(conn, milliseconds, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchActionRefusedAsync(conn, requestOpCode, status, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerDiedEvent(ulong connectionId, in PlayerDeathSnapshot death)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerDiedEventAsync(conn, death, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerOxygenAsync(conn, oxygen, _sender);
        }
    }

    private static async Task DispatchInventorySlotChangedEventAsync(IConnection connection, ItemSlotWire slot, StreamSender sender)
    {
        try
        {
            using PacketScope<InventorySlotChangedEvent> lease = PacketFactory<InventorySlotChangedEvent>.Acquire();
            InventorySlotChangedEvent pkt = lease.Value;
            pkt.Slot = slot;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(InventorySlotChangedEvent), ex);
        }
    }

    private static async Task DispatchPlayerStatsChangedEventAsync(
        IConnection connection,
        PlayerStatsSnapshot snapshot,
        CooldownRows cooldowns,
        TypedObjectPool<CooldownRows> pool,
        StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerStatsChangedEvent> lease = PacketFactory<PlayerStatsChangedEvent>.Acquire();
            PlayerStatsChangedEvent pkt = lease.Value;
            PopulatePlayerStatsChangedEvent(pkt, in snapshot, cooldowns);

            try
            {
                await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                ClearPlayerStatsRows(pkt);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerStatsChangedEvent), ex);
        }
        finally
        {
            if (!ReferenceEquals(cooldowns, CooldownRows.Empty))
            {
                pool.Return(cooldowns);
            }
        }
    }

    internal static void PopulatePlayerStatsChangedEvent(
        PlayerStatsChangedEvent pkt,
        in PlayerStatsSnapshot snapshot,
        CooldownRows cooldowns)
    {
        pkt.Power = snapshot.Power;
        pkt.Potential = snapshot.Potential;
        pkt.CurrentHealth = snapshot.CurrentHealth;
        pkt.MaxHealth = snapshot.MaxHealth;
        pkt.CurrentMana = snapshot.CurrentMana;
        pkt.MaxMana = snapshot.MaxMana;
        pkt.CurrentStamina = snapshot.CurrentStamina;
        pkt.MaxStamina = snapshot.MaxStamina;
        pkt.Traits = snapshot.Traits;
        pkt.UnlockedSkillMask = snapshot.UnlockedSkillMask;
        pkt.TrainingSkillId = snapshot.TrainingSkillId;
        pkt.TrainingTargetRank = snapshot.TrainingTargetRank;
        pkt.TrainingFinishAtUnixMs = snapshot.TrainingFinishUtcMs;
        pkt.ProgressionBlob = snapshot.ProgressionBlob;
        pkt.Cooldowns = cooldowns.Rows;
        pkt.Food = snapshot.Needs.Food;
        pkt.MaxFood = snapshot.Needs.MaxFood;
        pkt.HungerState = snapshot.Needs.HungerState;
        pkt.FoodPoisoned = snapshot.Needs.FoodPoisoned;
        pkt.EatProgress = snapshot.Needs.EatProgress;
        pkt.Rest = snapshot.Needs.Rest;
        pkt.MaxRest = snapshot.Needs.MaxRest;
        pkt.RestState = snapshot.Needs.RestState;
        pkt.RestMode = snapshot.Needs.RestMode;
        pkt.EquippedSkillIds = snapshot.EquippedSkillIds;
    }

    internal static void ClearPlayerStatsRows(PlayerStatsChangedEvent pkt)
    {
        pkt.ProgressionBlob = ReadOnlyMemory<byte>.Empty;
        pkt.Cooldowns = ReadOnlyMemory<SkillCooldownWire>.Empty;
        pkt.EquippedSkillIds = ReadOnlyMemory<ushort>.Empty;
    }

    private static async Task DispatchItemDurabilityAlertEventAsync(IConnection connection, DurabilityAlertKind kind, uint itemId, byte upgradeLevel, StreamSender sender)
    {
        try
        {
            using PacketScope<ItemDurabilityAlertEvent> lease = PacketFactory<ItemDurabilityAlertEvent>.Acquire();
            ItemDurabilityAlertEvent pkt = lease.Value;
            pkt.Kind = kind;
            pkt.ItemId = (ushort)itemId;
            pkt.UpgradeLevel = upgradeLevel;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ItemDurabilityAlertEvent), ex);
        }
    }

    private static async Task DispatchStaminaStatusAsync(IConnection connection, bool exhausted, uint refusalCount, StreamSender sender)
    {
        try
        {
            using PacketScope<StaminaChangedEvent> lease = PacketFactory<StaminaChangedEvent>.Acquire();
            StaminaChangedEvent pkt = lease.Value;
            pkt.Exhausted = exhausted;
            pkt.RefusalCount = refusalCount;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(StaminaChangedEvent), ex);
        }
    }

    private static async Task DispatchSoakChangedAsync(IConnection connection, uint milliseconds, StreamSender sender)
    {
        try
        {
            using PacketScope<SoakChangedEvent> lease = PacketFactory<SoakChangedEvent>.Acquire();
            SoakChangedEvent pkt = lease.Value;
            pkt.Milliseconds = milliseconds;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(SoakChangedEvent), ex);
        }
    }

    private static async Task DispatchActionRefusedAsync(IConnection connection, ushort requestOpCode, OpStatus status, StreamSender sender)
    {
        try
        {
            using PacketScope<MutationResult> lease = PacketFactory<MutationResult>.Acquire();
            MutationResult pkt = lease.Value;
            pkt.RequestOpCode = requestOpCode;
            pkt.Status = status;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MutationResult), ex);
        }
    }

    private static async Task DispatchPlayerDiedEventAsync(IConnection connection, PlayerDeathSnapshot death, StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerDiedEvent> lease = PacketFactory<PlayerDiedEvent>.Acquire();
            PlayerDiedEvent pkt = lease.Value;
            pkt.Cause = death.Cause;
            pkt.KillerArchetypeId = death.KillerArchetypeId;
            pkt.GoldDropped = death.GoldDropped;
            pkt.LootLifetimeSeconds = death.LootLifetimeSeconds;
            pkt.ReviveDiamonds = death.ReviveDiamonds;
            pkt.EndedOnDay = death.EndedOnDay;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerDiedEvent), ex);
        }
    }

    private static async Task DispatchPlayerOxygenAsync(IConnection connection, PlayerOxygenSnapshot oxygen, StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerOxygenChangedEvent> lease = PacketFactory<PlayerOxygenChangedEvent>.Acquire();
            PlayerOxygenChangedEvent pkt = lease.Value;
            pkt.OxygenMs = oxygen.OxygenMs;
            pkt.MaxOxygenMs = oxygen.MaxOxygenMs;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerOxygenChangedEvent), ex);
        }
    }
}
