// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Items.Creative;

/// <summary>
/// The three hands of Creative Mode on a player's inventory (ADR-078): clear the bag, set one slot, add to the bag. Each
/// works on a draft of the whole inventory, which the caller commits when the hand is not refused.
/// </summary>
public static class CreativeBag
{
    /// <summary>Empties the hotbar and the backpack; what is worn stays.</summary>
    public static void Clear(in InventoryDraft inventory)
    {
        InventoryDraft bag = inventory.First(PlayerInventoryLayout.BagLimit);
        for (int i = 0; i < bag.Slots.Length; i++)
        {
            bag.Set(i, ItemSlot.Empty);
        }
    }

    /// <summary>Puts a new stack into a slot, or empties it when no item or no quantity is named.</summary>
    /// <param name="items">The item rules.</param>
    /// <param name="inventory">A draft of the whole inventory.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="itemId">The item, or <c>0</c> to empty the slot.</param>
    /// <param name="quantity">Units, cut to one stack; <c>0</c> empties the slot.</param>
    /// <returns><see langword="false"/> when the slot or the item does not exist, or the slot does not take the item.</returns>
    public static bool TrySetSlot(ItemRules items, in InventoryDraft inventory, int slot, uint itemId, int quantity)
    {
        ArgumentNullException.ThrowIfNull(items);
        if ((uint)slot >= (uint)inventory.Slots.Length)
        {
            return false;
        }

        if (itemId == 0 || quantity == 0)
        {
            inventory.Set(slot, ItemSlot.Empty);
            return true;
        }

        if (!items.Items.TryGet(itemId, out ItemArchetype? _))
        {
            return false;
        }

        ItemSlot stack = items.FreshStack(itemId, Math.Clamp(quantity, 1, items.GetMaxStackSize(itemId)));
        if (!PlayerInventoryLayout.CanAcceptSlotItem(items, slot, in stack))
        {
            return false;
        }

        inventory.Set(slot, in stack);
        return true;
    }

    /// <summary>
    /// Adds up to one stack to the hotbar and the backpack, into plain stacks of the item first. What does not fit is lost.
    /// </summary>
    /// <param name="items">The item rules.</param>
    /// <param name="inventory">A draft of the whole inventory.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="quantity">Units, cut to between one and one stack.</param>
    /// <returns>Whether any of it went in, and if not, why.</returns>
    public static CreativeAdd TryAdd(ItemRules items, in InventoryDraft inventory, uint itemId, int quantity)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (itemId == 0 || !items.Items.TryGet(itemId, out ItemArchetype? _))
        {
            return CreativeAdd.UnknownItem;
        }

        int maxStack = items.GetMaxStackSize(itemId);
        ItemSlot stack = items.FreshStack(itemId, Math.Clamp(quantity, 1, maxStack));
        return inventory.First(PlayerInventoryLayout.BagLimit).Add(in stack, maxStack) < stack.Quantity
            ? CreativeAdd.Added
            : CreativeAdd.NoRoom;
    }
}
