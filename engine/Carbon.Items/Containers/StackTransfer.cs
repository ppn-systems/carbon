// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;

namespace Carbon.Items.Containers;

/// <summary>
/// How much of a stack a slot takes, and the moving of it. An empty slot takes up to a full stack, a slot with plain units of
/// the same item takes what is left of its stack, any other slot takes nothing. Pure and allocation-free.
/// </summary>
public static class StackTransfer
{
    /// <summary>Slot meaning "anywhere": of the bag, or of the guild vault.</summary>
    public const int AnySlot = -1;

    /// <summary>Gets how many units of <paramref name="incoming"/> the slot <paramref name="target"/> takes.</summary>
    /// <param name="target">What the slot holds.</param>
    /// <param name="incoming">The stack offered; its quantity is not looked at.</param>
    /// <param name="maxStack">Largest stack of the item.</param>
    public static int Room(in ItemSlot target, in ItemSlot incoming, int maxStack) =>
        target.IsEmpty ? Math.Max(1, maxStack)
        : target.ItemId == incoming.ItemId && target.IsStackable && incoming.IsStackable ? Math.Max(0, maxStack - target.Quantity)
        : 0;

    /// <summary>Gets whether one of the slots takes at least one more unit of <paramref name="incoming"/>.</summary>
    /// <param name="targets">The slots asked.</param>
    /// <param name="incoming">The stack offered; its quantity is not looked at.</param>
    /// <param name="maxStack">Largest stack of the item.</param>
    public static bool HasRoom(ReadOnlySpan<ItemSlot> targets, in ItemSlot incoming, int maxStack)
    {
        for (int i = 0; i < targets.Length; i++)
        {
            if (Room(in targets[i], in incoming, maxStack) > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Moves up to <paramref name="wanted"/> units of <paramref name="incoming"/> into the slot, as many as it has
    /// <see cref="Room"/> for. A merged stack keeps the stalest freshness.
    /// </summary>
    /// <param name="target">The slot, changed in place.</param>
    /// <param name="incoming">The stack offered; every field but its quantity goes with the units.</param>
    /// <param name="wanted">Units offered.</param>
    /// <param name="maxStack">Largest stack of the item.</param>
    /// <returns>Units moved.</returns>
    public static int Place(ref ItemSlot target, in ItemSlot incoming, int wanted, int maxStack)
    {
        int moved = Math.Min(wanted, Room(in target, in incoming, maxStack));
        if (moved <= 0)
        {
            return 0;
        }

        target = target.IsEmpty ? incoming with { Quantity = moved } : target.MergeWith(in incoming, moved);
        return moved;
    }

    /// <summary>
    /// As <see cref="Place"/>, except that an item that does not stack goes into an empty slot with all of its units: how a
    /// named slot of a bag or of the guild vault takes it.
    /// </summary>
    /// <param name="target">The slot, changed in place.</param>
    /// <param name="incoming">The stack offered.</param>
    /// <param name="wanted">Units offered.</param>
    /// <param name="maxStack">Largest stack of the item.</param>
    /// <returns>Units moved.</returns>
    public static int PlaceWhole(ref ItemSlot target, in ItemSlot incoming, int wanted, int maxStack)
    {
        if (target.IsEmpty && !incoming.IsStackable && wanted > 0)
        {
            target = incoming with { Quantity = wanted };
            return wanted;
        }

        return Place(ref target, in incoming, wanted, maxStack);
    }

    /// <summary>
    /// Puts <paramref name="stack"/> into the bag, preferring <paramref name="bagSlot"/>; what that slot does not take goes
    /// wherever it fits.
    /// </summary>
    /// <param name="bag">The bag, changed in place.</param>
    /// <param name="stack">The stack to place.</param>
    /// <param name="bagSlot">Preferred slot; <see cref="AnySlot"/>, like any slot outside the bag, names none.</param>
    /// <param name="maxStack">Largest stack of the item.</param>
    /// <returns>Units that did not fit.</returns>
    public static int PutInBag(InventoryContainer bag, in ItemSlot stack, int bagSlot, int maxStack)
    {
        ArgumentNullException.ThrowIfNull(bag);
        int remaining = stack.Quantity;
        if (bagSlot >= 0 && bagSlot < Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity))
        {
            ItemSlot target = bag.GetSlot(bagSlot);
            remaining -= PlaceWhole(ref target, in stack, remaining, maxStack);
            bag.SetSlot(bagSlot, target);
        }

        if (remaining <= 0)
        {
            return 0;
        }

        ItemSlot rest = stack with { Quantity = remaining };
        return PlayerInventoryLayout.TryAddBagItem(bag, in rest, maxStack);
    }
}
