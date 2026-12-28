// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Social.Notices;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.WorldBoss;

/// <summary>
/// The horn that pays for a called boss: it leaves the bag only when the boss is announced (ADR-201). Call under the world
/// lock.
/// </summary>
internal sealed class WorldBossHornBag(
    PlayerRegistry players,
    WorldTables tables,
    BagReplicator replicator,
    ICharacterChanges changes,
    BagLocks bags,
    WorldBossAnnouncements lines)
{
    /// <summary>
    /// Takes one horn from the bag of <paramref name="characterId"/>, the one in hand first. False when the player has left
    /// or holds none, or when the bag is locked, which the player is told.
    /// </summary>
    public bool TryTakeLocked(Guid characterId)
    {
        if (players.FindByCharacter(characterId) is not { } state)
        {
            return false;
        }

        if (bags.IsBagLocked(state.Session.ConnectionId))
        {
            lines.Tell(state.Session.ConnectionId, SystemNoticeKind.WorldBossHornBagBusy);
            return false;
        }

        int slot = this.IsHorn(state, state.Session.SelectedHotbarSlot) ? state.Session.SelectedHotbarSlot : -1;
        for (int i = 0; slot < 0 && i < state.Inventory.Capacity; i++)
        {
            slot = this.IsHorn(state, i) ? i : -1;
        }

        if (slot < 0 || !state.Inventory.TryConsumeOne(slot, out _))
        {
            return false;
        }

        replicator.StageSlot(state, (ushort)slot);
        changes.MarkDirty(state, inventoryChanged: true);
        return true;
    }

    private bool IsHorn(PlayerState state, int slot)
    {
        ItemSlot held = state.Inventory.GetSlot(slot);
        return !held.IsEmpty && held.Quantity > 0 &&
            tables.ItemRules.Items.TryGet(held.ItemId, out ItemArchetype? item) &&
            item.CallsWorldBoss;
    }
}
