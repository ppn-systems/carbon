// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Economy.Fishing;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Fishing;

/// <summary>The bait in a fisher's bag (ADR-209 D8): the first one, hotbar first, and one of it spent by each bite.</summary>
internal sealed class BaitSupply(BagReplicator replicator, ICharacterChanges characters)
{
    /// <summary>Gets the item id of the bait a cast puts on, or <c>0</c> with none in the bag.</summary>
    public static uint First(FishingTable table, PlayerState state)
    {
        ReadOnlySpan<ItemSlot> slots = state.Inventory.Slots;
        int bag = Math.Min(PlayerInventoryLayout.BagLimit, slots.Length);
        for (int i = 0; i < bag; i++)
        {
            if (!slots[i].IsEmpty && table.TryGetBait(slots[i].ItemId, out _))
            {
                return slots[i].ItemId;
            }
        }

        return 0U;
    }

    /// <summary>Spends one of the bait a bite took, and tells and saves the slot.</summary>
    public void UseOneLocked(PlayerState state, uint baitId)
    {
        if (baitId == 0U || state.IsCreative)
        {
            return;
        }

        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        int bag = Math.Min(PlayerInventoryLayout.BagLimit, before.Length);
        for (int i = 0; i < bag; i++)
        {
            if (before[i].ItemId == baitId && state.Inventory.TryConsumeOne(i, out _))
            {
                characters.MarkDirty(state, inventoryChanged: replicator.Stage(state, before) > 0);
                return;
            }
        }
    }

    /// <summary>Whether the bag still holds the bait that was put on.</summary>
    public static bool Holds(PlayerState state, uint baitId) =>
        PlayerInventoryLayout.CountItem(state.Inventory.Slots, baitId) > 0;
}
