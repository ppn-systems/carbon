// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Maps.Building.Storage;

namespace Carbon.Items.Storage;

/// <summary>
/// What goes from a bag into a chest and back (ADR-072). The two halves of a double chest are one row of slots: the primary's
/// first, then the secondary's. A refused move changes nothing. Pure and allocation-free.
/// </summary>
public static class ChestSlotRules
{
    /// <summary>Gets the chest form of a stack; every field is kept.</summary>
    /// <param name="slot">The stack.</param>
    public static StoredItemSlot ToStored(in ItemSlot slot) => new(
        (ushort)slot.ItemId,
        slot.Quantity,
        slot.InstanceId,
        slot.Durability,
        slot.UpgradeLevel,
        slot.FreshnessSeconds,
        slot.Enchantments.PackedLines,
        slot.Enchantments.AppliedCount,
        slot.Sockets.Packed);

    /// <summary>Gets the stack a chest slot holds; every field is kept.</summary>
    /// <param name="slot">The chest slot.</param>
    public static ItemSlot ToItemSlot(in StoredItemSlot slot) => new(
        slot.ItemId,
        slot.Quantity,
        slot.InstanceId,
        slot.Durability,
        slot.UpgradeLevel,
        slot.FreshnessSeconds,
        new ItemEnchantments(slot.EnchantLines, slot.EnchantCount),
        new ItemSockets(slot.Sockets));

    /// <summary>Moves a bag stack into a chest. An item that does not stack moves one unit.</summary>
    /// <param name="bag">The bag.</param>
    /// <param name="primary">The first half.</param>
    /// <param name="secondary">The second half of a double chest.</param>
    /// <param name="capacity">Slots of the chest, both halves together.</param>
    /// <param name="chestSlot">The slot to fill, or <see cref="byte.MaxValue"/> for wherever it fits.</param>
    /// <param name="bagSlot">The bag slot to move from.</param>
    /// <param name="quantity">Units to move; 0 moves the whole stack.</param>
    /// <param name="expectedItemId">Item the bag slot should hold; 0 does not ask.</param>
    /// <param name="rules">The item rules.</param>
    /// <returns>
    /// <see cref="OpStatus.Invalid"/> for a slot that is none, <see cref="OpStatus.Conflict"/> when the bag slot holds
    /// something else or the chest takes nothing.
    /// </returns>
    public static OpStatus PutFrom(
        InventoryContainer bag,
        ChestState primary,
        ChestState? secondary,
        int capacity,
        byte chestSlot,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId,
        ItemRules rules)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(primary);
        ArgumentNullException.ThrowIfNull(rules);
        if (bagSlot >= Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity))
        {
            return OpStatus.Invalid;
        }

        ItemSlot source = bag.GetSlot(bagSlot);
        if (source.IsEmpty || source.ItemId > ushort.MaxValue || (expectedItemId != 0 && source.ItemId != expectedItemId))
        {
            return OpStatus.Conflict;
        }

        int maxStack = Math.Max(1, rules.GetMaxStackSize(source.ItemId));
        int wanted = !source.IsStackable ? 1 : quantity == 0 ? source.Quantity : Math.Min(quantity, source.Quantity);
        int moved;
        if (chestSlot == byte.MaxValue)
        {
            moved = PutAnywhere(primary, secondary, capacity, in source, wanted, maxStack);
        }
        else if (chestSlot < capacity)
        {
            moved = Place(primary, secondary, chestSlot, in source, wanted, maxStack);
        }
        else
        {
            return OpStatus.Invalid;
        }

        if (moved <= 0)
        {
            return OpStatus.Conflict;
        }

        int left = source.Quantity - moved;
        bag.SetSlot(bagSlot, left > 0 ? source with { Quantity = left } : ItemSlot.Empty);
        return OpStatus.Ok;
    }

    /// <summary>Moves a chest stack into the bag.</summary>
    /// <param name="bag">The bag.</param>
    /// <param name="primary">The first half.</param>
    /// <param name="secondary">The second half of a double chest.</param>
    /// <param name="capacity">Slots of the chest, both halves together.</param>
    /// <param name="chestSlot">The slot to take from.</param>
    /// <param name="bagSlot">The bag slot to fill, or <see cref="ushort.MaxValue"/> for wherever it fits.</param>
    /// <param name="quantity">Units to move; 0 moves the whole stack.</param>
    /// <param name="expectedItemId">Item the chest slot should hold; 0 does not ask.</param>
    /// <param name="rules">The item rules.</param>
    /// <returns>
    /// <see cref="OpStatus.Invalid"/> for a slot that is none, <see cref="OpStatus.Conflict"/> when the chest slot holds
    /// something else or the named bag slot is in the way, <see cref="OpStatus.InventoryFull"/> when nothing fits anywhere.
    /// </returns>
    public static OpStatus TakeInto(
        InventoryContainer bag,
        ChestState primary,
        ChestState? secondary,
        int capacity,
        byte chestSlot,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId,
        ItemRules rules)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(primary);
        ArgumentNullException.ThrowIfNull(rules);
        if (chestSlot >= capacity)
        {
            return OpStatus.Invalid;
        }

        StoredItemSlot source = Get(primary, secondary, chestSlot);
        if (source.IsEmpty || (expectedItemId != 0 && source.ItemId != expectedItemId))
        {
            return OpStatus.Conflict;
        }

        int wanted = quantity == 0 ? source.Quantity : Math.Min(quantity, source.Quantity);
        int maxStack = Math.Max(1, rules.GetMaxStackSize(source.ItemId));
        ItemSlot incoming = ToItemSlot(in source) with { Quantity = wanted };

        int moved;
        if (bagSlot == ushort.MaxValue)
        {
            moved = wanted - PlayerInventoryLayout.TryAddBagItem(bag, in incoming, maxStack);
            if (moved <= 0)
            {
                return OpStatus.InventoryFull;
            }
        }
        else if (bagSlot < Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity))
        {
            ItemSlot target = bag.GetSlot(bagSlot);
            moved = StackTransfer.Place(ref target, in incoming, wanted, maxStack);
            if (moved <= 0)
            {
                return OpStatus.Conflict;
            }

            bag.SetSlot(bagSlot, in target);
        }
        else
        {
            return OpStatus.Invalid;
        }

        int left = source.Quantity - moved;
        Set(primary, secondary, chestSlot, left > 0 ? source with { Quantity = left } : StoredItemSlot.Empty);
        return OpStatus.Ok;
    }

    // Stacks of the item first, then empty slots.
    private static int PutAnywhere(ChestState primary, ChestState? secondary, int capacity, in ItemSlot source, int wanted, int maxStack)
    {
        int remaining = wanted;
        for (int i = 0; i < capacity && remaining > 0; i++)
        {
            if (!Get(primary, secondary, i).IsEmpty)
            {
                remaining -= Place(primary, secondary, i, in source, remaining, maxStack);
            }
        }

        for (int i = 0; i < capacity && remaining > 0; i++)
        {
            if (Get(primary, secondary, i).IsEmpty)
            {
                remaining -= Place(primary, secondary, i, in source, remaining, maxStack);
            }
        }

        return wanted - remaining;
    }

    private static int Place(ChestState primary, ChestState? secondary, int index, in ItemSlot source, int wanted, int maxStack)
    {
        StoredItemSlot stored = Get(primary, secondary, index);
        ItemSlot target = ToItemSlot(in stored);
        int moved = StackTransfer.Place(ref target, in source, wanted, maxStack);
        if (moved > 0)
        {
            Set(primary, secondary, index, ToStored(in target));
        }

        return moved;
    }

    private static StoredItemSlot Get(ChestState primary, ChestState? secondary, int index) =>
        index < ChestState.SlotCount ? primary.GetSlot(index) : Second(secondary).GetSlot(index - ChestState.SlotCount);

    private static void Set(ChestState primary, ChestState? secondary, int index, in StoredItemSlot slot)
    {
        if (index < ChestState.SlotCount)
        {
            primary.SetSlot(index, in slot);
        }
        else
        {
            Second(secondary).SetSlot(index - ChestState.SlotCount, in slot);
        }
    }

    // A capacity above one half promises a second one.
    private static ChestState Second(ChestState? secondary) =>
        secondary ?? throw new ArgumentException("A chest of more slots than one half needs its second half.", nameof(secondary));
}
