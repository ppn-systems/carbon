// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Social;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Items.Enhancement;

namespace Carbon.Application.World.Replication;

/// <summary>
/// Replicates what a player changed: the slots and stats to the player and the look to those nearby, either staged in
/// the tick's buffers or copied out of the lock and sent at once.
/// </summary>
internal sealed class PlayerUpdateReplicator : ISlotSender
{
    /// <summary>Changed slots a caller holds on the stack while they cross the lock.</summary>
    public const int StackSlotCap = 16;

    /// <summary>Cooldowns a caller holds on the stack while they cross the lock.</summary>
    public const int StackCooldownCap = 32;

    /// <summary>Recipients a caller holds on the stack while they cross the lock.</summary>
    public const int StackRecipientCap = 64;

    private readonly OutboundTickBuffer _outbound;
    private readonly AreaOfInterest _area;
    private readonly PlayerStatsSnapshotBuilder _statsSnapshots;
    private readonly CharacterProgressionService _progression;
    private readonly IWorldOutboundSink _sink;
    private readonly Func<ItemRules> _itemRules;
    private readonly IWorldClock _clock;
    private readonly List<ulong> _recipientsScratch = new(64);
    private readonly List<CooldownEntry> _cooldownScratch = new(16);

    /// <summary>Initializes a new instance of the <see cref="PlayerUpdateReplicator"/> class.</summary>
    public PlayerUpdateReplicator(
        OutboundTickBuffer outbound,
        AreaOfInterest area,
        PlayerStatsSnapshotBuilder statsSnapshots,
        CharacterProgressionService progression,
        IWorldOutboundSink sink,
        Func<ItemRules> itemRules,
        IWorldClock clock)
    {
        _outbound = outbound;
        _area = area;
        _statsSnapshots = statsSnapshots;
        _progression = progression;
        _sink = sink;
        _itemRules = itemRules;
        _clock = clock;
    }

    /// <summary>Sends changed slots to their owner at once. Call outside the world lock.</summary>
    public void SendSlots(ulong connectionId, ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots)
    {
        IPlayerStateSink sink = _sink;
        for (int i = 0; i < slots.Length; i++)
        {
            (ushort idx, ItemSlot slot) = slots[i];
            sink.SendInventorySlotChanged(
                connectionId,
                idx,
                slot.ItemId,
                slot.Quantity,
                slot.Durability,
                ItemEnhancementPolicy.GetUpgradeLevel(in slot),
                slot.FreshnessSeconds,
                slot.Enchantments.PackedLines,
                slot.Enchantments.AppliedCount,
                slot.Sockets.Packed);
        }
    }

    /// <summary>Stages changed slots for the tick's dispatch. Call under the world lock.</summary>
    public void StageSlots(ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> slots)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            (ushort idx, ItemSlot slot) = slots[i];
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, idx, slot));
        }
    }

    /// <summary>Stages the player's look for those nearby.</summary>
    public void StageEquipment(PlayerState state, Vector2 worldPos)
    {
        _area.CollectViewers(worldPos, _recipientsScratch);
        if (_recipientsScratch.Count == 0)
        {
            return;
        }

        int offset = _outbound.Pending.Recipients.Count;
        for (int i = 0; i < _recipientsScratch.Count; i++)
        {
            _outbound.Pending.Recipients.Add(_recipientsScratch[i]);
        }

        EquipmentLook look = EquipmentLook.Of(state, _itemRules().Enchantments);
        _outbound.Pending.EquipmentChanges.Add(new OutboundEquipmentChange(
            offset,
            _recipientsScratch.Count,
            look.NetworkId,
            look.HeadId,
            look.ChestId,
            look.LegsId,
            look.FeetId,
            look.WeaponId,
            look.WeaponUpgrade,
            look.Power,
            look.MaxHealth,
            look.WeaponEnchantLines,
            look.ArmorFx));
    }

    /// <summary>Stages the player's stats and cooldowns, with the level up notice when it just happened.</summary>
    public void StageStats(PlayerState state, bool leveledUp)
    {
        PlayerStatsSnapshot snap = _statsSnapshots.Build(state, clearLevelUpPending: leveledUp);
        if (leveledUp)
        {
            this.StageLevelUpNotice(state);
        }

        int cooldownOffset = _outbound.Pending.CooldownEntries.Count;
        _statsSnapshots.CollectCooldowns(state, _outbound.Pending.CooldownEntries);
        int cooldownCount = _outbound.Pending.CooldownEntries.Count - cooldownOffset;
        _outbound.Pending.StatsSyncs.Add(new OutboundStatsSync(state.Session.ConnectionId, snap, cooldownOffset, cooldownCount));
    }

    /// <summary>Builds the player's stats as they are now, to be sent after the lock.</summary>
    public PlayerStatsSnapshot BuildStats(PlayerState state, bool clearLevelUpPending) => _statsSnapshots.Build(state, clearLevelUpPending);

    /// <summary>Copies the player's cooldowns into a buffer that outlives the lock.</summary>
    public void SnapshotCooldowns(PlayerState state, ref PostLockBuffer<CooldownEntry> buffer)
    {
        _cooldownScratch.Clear();
        _statsSnapshots.CollectCooldowns(state, _cooldownScratch);
        buffer.CopyFrom(_cooldownScratch);
    }

    /// <summary>Stages the stats in a drain; otherwise copies them out to be sent after the lock.</summary>
    public void PrepareStats(
        PlayerState state,
        ref PlayerStatsSnapshot immediateSync,
        ref PostLockBuffer<CooldownEntry> cooldowns,
        ref bool dispatchImmediate)
    {
        if (_clock.IsDrainingCommands)
        {
            this.StageStats(state, leveledUp: false);
            return;
        }

        immediateSync = _statsSnapshots.Build(state, clearLevelUpPending: false);
        this.SnapshotCooldowns(state, ref cooldowns);
        dispatchImmediate = true;
    }

    /// <summary>Sends what <see cref="PrepareStats"/> copied out. Call outside the world lock.</summary>
    public void DispatchStats(
        ulong connectionId,
        bool dispatchImmediate,
        in PlayerStatsSnapshot immediateSync,
        ReadOnlySpan<CooldownEntry> cooldowns)
    {
        if (!dispatchImmediate)
        {
            return;
        }

        IPlayerStateSink playerSink = _sink;
        playerSink.SendPlayerStatsSync(connectionId, in immediateSync, cooldowns);
    }

    private void StageLevelUpNotice(PlayerState state)
    {
        int offset = _outbound.Pending.Recipients.Count;
        _outbound.Pending.Recipients.Add(state.Session.ConnectionId);
        string[] args = _progression.Config.PowerRealms.Resolve(state.Power).NoticeArgs;
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, 1, SystemNoticeKind.LevelUp, args, _clock.CurrentTick));
    }
}
