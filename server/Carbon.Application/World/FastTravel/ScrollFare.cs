// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.FastTravel;

/// <summary>The scroll that pays for a recall: it leaves the bag only when the journey starts (ADR-187 D2).</summary>
internal sealed class ScrollFare(WorldTables tables, BagReplicator replicator, ICharacterChanges changes)
{
    /// <summary>Gets whether the slot in hand holds a recall scroll. Call under the world lock.</summary>
    public bool HoldsScroll(PlayerState state) => this.IsScroll(state, state.Session.SelectedHotbarSlot);

    /// <summary>Takes one scroll, the one in hand first; false when the bag holds none. Call under the world lock.</summary>
    public bool TryTake(PlayerState state, out ItemSlot scroll)
    {
        int slot = this.HoldsScroll(state) ? state.Session.SelectedHotbarSlot : -1;
        for (int i = 0; slot < 0 && i < state.Inventory.Capacity; i++)
        {
            slot = this.IsScroll(state, i) ? i : -1;
        }

        scroll = slot < 0 ? default : state.Inventory.GetSlot(slot) with { Quantity = 1 };
        if (slot < 0 || !state.Inventory.TryConsumeOne(slot, out _))
        {
            return false;
        }

        replicator.StageSlot(state, (ushort)slot);
        changes.MarkDirty(state, inventoryChanged: true);
        return true;
    }

    private bool IsScroll(PlayerState state, int slot)
    {
        ItemSlot held = state.Inventory.GetSlot(slot);
        return !held.IsEmpty && held.Quantity > 0 &&
            tables.ItemRules.Items.TryGet(held.ItemId, out ItemArchetype? item) &&
            item.TriggersHomeRecall;
    }
}
