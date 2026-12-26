// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Inventory;

/// <summary>
/// What follows a work on a bag, said once: first <see cref="KeepLocked"/> (stats and the mark), then
/// <see cref="TellLocked"/> (changed slots, stats, purse and look). Call under the world lock.
/// </summary>
internal sealed class BagAftermath(
    CharacterProgressionService progression, ICharacterChanges changes, BagReplicator replicator, PlayerUpdateReplicator updates)
{
    /// <summary>
    /// Computes the stats again when the work asks for it, else only reads anew what the held slot holds, and marks the
    /// changed bag.
    /// </summary>
    public void KeepLocked(PlayerState state, bool recomputes)
    {
        if (recomputes)
        {
            progression.RecomputeDerivedStats(state);
        }
        else
        {
            progression.TakeIntoHand(state, state.Session.SelectedHotbarSlot);
        }

        changes.MarkDirty(state, inventoryChanged: true);
    }

    /// <summary>Tells the changed slots, in the order given, and then what else <paramref name="change"/> names.</summary>
    public void TellLocked(PlayerState state, List<(ushort SlotIndex, ItemSlot Slot)> changed, Vector2 position, in BagChange change)
    {
        ArgumentNullException.ThrowIfNull(changed);
        for (int i = 0; i < changed.Count; i++)
        {
            replicator.StageSlot(state, changed[i].SlotIndex);
        }

        if (change.SendsStats)
        {
            updates.StageStats(state, leveledUp: change.TellsLevelUp && state.HasLeveledUpPending);
        }

        if (change.PurseChanged)
        {
            replicator.StageWallet(state);
        }

        if (change.ShowsLook)
        {
            updates.StageEquipment(state, position);
        }
    }
}
