// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Gear;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Application.World.Replication.Visibility;

namespace Carbon.Application.World.Replication;

/// <summary>
/// Stages what a player changed in the tick's buffers: the slots and stats for the player and the look for those nearby.
/// </summary>
internal sealed class PlayerUpdateReplicator : IPlayerUpdates
{
    private readonly OutboundTickBuffer _outbound;
    private readonly AreaOfInterest _area;
    private readonly PlayerStatsSnapshotBuilder _statsSnapshots;
    private readonly Action<PlayerState> _announceLevelUp;
    private readonly WorldTables _tables;
    private readonly List<ulong> _recipientsScratch = new(64);

    /// <summary>Initializes a new instance of the <see cref="PlayerUpdateReplicator"/> class.</summary>
    public PlayerUpdateReplicator(
        OutboundTickBuffer outbound,
        AreaOfInterest area,
        PlayerStatsSnapshotBuilder statsSnapshots,
        Action<PlayerState> announceLevelUp,
        WorldTables tables)
    {
        _outbound = outbound;
        _area = area;
        _statsSnapshots = statsSnapshots;
        _announceLevelUp = announceLevelUp;
        _tables = tables;
    }

    /// <summary>Stages the player's look for those nearby.</summary>
    public void StageEquipment(PlayerState state, Vector2 worldPos)
    {
        state.LookGear = GearSignature.Of(state);
        _area.CollectViewers(worldPos, _recipientsScratch);
        if (_recipientsScratch.Count == 0)
        {
            return;
        }

        (int offset, int count) = _outbound.Pending.AddRecipients(CollectionsMarshal.AsSpan(_recipientsScratch));

        EquipmentLook look = EquipmentLook.Of(state, _tables.ItemRules.Enchantments);
        _outbound.Pending.EquipmentChanges.Add(new OutboundEquipmentChange(
            offset,
            count,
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
            _announceLevelUp(state);
        }

        int cooldownOffset = _outbound.Pending.CooldownEntries.Count;
        _statsSnapshots.CollectCooldowns(state, _outbound.Pending.CooldownEntries);
        int cooldownCount = _outbound.Pending.CooldownEntries.Count - cooldownOffset;
        _outbound.Pending.StatsSyncs.Add(new OutboundStatsSync(state.Session.ConnectionId, snap, cooldownOffset, cooldownCount));
    }
}
