// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Social.Notices;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.WorldBoss.Spawning;

/// <summary>
/// The horn that pays for a called boss: it is owed from the announcement on and leaves the bag only when the boss appears, so
/// that a world closed or paused in between loses nothing (ADR-201). Call under the world lock.
/// </summary>
internal sealed class WorldBossHornBag(
    PlayerRegistry players,
    WorldTables tables,
    BagReplicator replicator,
    ICharacterChanges changes,
    BagLocks bags,
    WorldBossAnnouncements lines)
{
    private long? _owedTurn;
    private Guid _blower;
    private ulong _connection;

    /// <summary>Gets whether <paramref name="characterId"/> is in the world with a horn in the bag.</summary>
    public bool Holds(Guid characterId) => players.FindByCharacter(characterId) is { } state && this.SlotOfHorn(state) >= 0;

    /// <summary>Notes that the boss of <paramref name="turn"/> is to be paid with a horn of <paramref name="characterId"/>.</summary>
    public void Owe(long turn, Guid characterId, ulong connectionId)
    {
        _owedTurn = turn;
        _blower = characterId;
        _connection = connectionId;
    }

    /// <summary>
    /// Takes the horn owed for <paramref name="turn"/>, the one in hand first. True for a turn that owes none; false when the
    /// boss is not to come: the player has left or holds no horn, or the bag is locked. The player is told which.
    /// </summary>
    public bool TrySettleLocked(long turn)
    {
        if (_owedTurn != turn)
        {
            return true;
        }

        _owedTurn = null;
        if (players.FindByCharacter(_blower) is not { } state)
        {
            lines.Tell(_connection, SystemNoticeKind.WorldBossHornGone);
            return false;
        }

        if (bags.IsBagLocked(state.Session.ConnectionId))
        {
            lines.Tell(state.Session.ConnectionId, SystemNoticeKind.WorldBossHornBagBusy);
            return false;
        }

        int slot = this.SlotOfHorn(state);
        if (slot < 0 || !state.Inventory.TryConsumeOne(slot, out _))
        {
            lines.Tell(state.Session.ConnectionId, SystemNoticeKind.WorldBossHornGone);
            return false;
        }

        replicator.StageSlot(state, (ushort)slot);
        changes.MarkDirty(state, inventoryChanged: true);
        return true;
    }

    private int SlotOfHorn(PlayerState state)
    {
        if (this.IsHorn(state, state.Session.SelectedHotbarSlot))
        {
            return state.Session.SelectedHotbarSlot;
        }

        for (int i = 0; i < state.Inventory.Capacity; i++)
        {
            if (this.IsHorn(state, i))
            {
                return i;
            }
        }

        return -1;
    }

    private bool IsHorn(PlayerState state, int slot)
    {
        ItemSlot held = state.Inventory.GetSlot(slot);
        return !held.IsEmpty && held.Quantity > 0 &&
            tables.ItemRules.Items.TryGet(held.ItemId, out ItemArchetype? item) &&
            item.CallsWorldBoss;
    }
}
