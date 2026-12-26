// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;

namespace Carbon.Items.Catalog;

/// <summary>
/// The pure slot rules behind a player's inventory commands (ADR-020): move or equip, split, sort, destroy. Each rule
/// changes the container or nothing, and reports the changed slots in a fixed order (the clients apply them as a diff).
/// Zero heap allocations.
/// </summary>
public static class InventorySlotRules
{
    /// <summary>Appends every slot that differs between <paramref name="before"/> and <paramref name="after"/>, in index order.</summary>
    public static void CollectModifiedSlots(
        ReadOnlySpan<ItemSlot> before,
        ReadOnlySpan<ItemSlot> after,
        List<(ushort SlotIndex, ItemSlot Slot)> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        for (int i = 0; i < after.Length; i++)
        {
            if (before[i] != after[i])
            {
                output.Add(((ushort)i, after[i]));
            }
        }
    }

    /// <summary>Gets whether <paramref name="slot"/> is an equipment slot or the held hotbar slot.</summary>
    public static bool IsHeldOrWorn(ushort slot, byte selectedHotbarSlot) =>
        slot >= PlayerInventoryLayout.BagLimit || slot == selectedHotbarSlot;

    /// <summary>Gets whether <paramref name="modified"/> touches an equipment slot or the held hotbar slot (stats and look change).</summary>
    public static bool TouchesGear(List<(ushort SlotIndex, ItemSlot Slot)> modified, byte selectedHotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(modified);
        for (int i = 0; i < modified.Count; i++)
        {
            if (IsHeldOrWorn(modified[i].SlotIndex, selectedHotbarSlot))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether <paramref name="slot"/> still holds the item the client saw (ADR-020 D2): true when it saw none
    /// (<c>0</c>), when the slot is outside the bag, which the rule that runs then refuses, and when the slot is empty.
    /// </summary>
    public static bool StillHolds(InventoryContainer inventory, ushort slot, ushort expectedItemId)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (expectedItemId == 0 || slot >= inventory.Capacity)
        {
            return true;
        }

        ItemSlot held = inventory.GetSlot(slot);
        return held.IsEmpty || held.ItemId == expectedItemId;
    }

    /// <summary>Moves, swaps, merges or equips a slot, enforcing armor slot constraints.</summary>
    public static OpStatus Move(
        ItemRules rules,
        InventoryContainer inventory,
        ushort fromSlot,
        ushort toSlot,
        List<(ushort SlotIndex, ItemSlot Slot)> modified)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(modified);
        if (fromSlot >= inventory.Capacity || toSlot >= inventory.Capacity)
        {
            return OpStatus.Invalid;
        }

        modified.Clear();
        ReadOnlySpan<ItemSlot> before = inventory.Slots;
        Span<ItemSlot> beforeSnap = stackalloc ItemSlot[before.Length];
        before.CopyTo(beforeSnap);

        if (!PlayerInventoryLayout.TryMoveOrEquipSlot(rules, inventory, fromSlot, toSlot))
        {
            return OpStatus.Invalid;
        }

        CollectModifiedSlots(beforeSnap, inventory.Slots, modified);
        return OpStatus.Ok;
    }

    /// <summary>Moves part of a bag stack into an empty bag slot or onto a matching stack with room; reports source then target.</summary>
    public static OpStatus Split(
        ItemRules rules,
        InventoryContainer inventory,
        ushort fromSlot,
        ushort toSlot,
        int quantity,
        List<(ushort SlotIndex, ItemSlot Slot)> modified)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(modified);
        if (fromSlot >= inventory.Capacity || toSlot >= inventory.Capacity)
        {
            return OpStatus.Invalid;
        }

        if (inventory.GetSlot(fromSlot).IsEmpty)
        {
            return OpStatus.NotFound;
        }

        modified.Clear();
        if (!PlayerInventoryLayout.TrySplitStack(rules, inventory, fromSlot, toSlot, quantity))
        {
            return OpStatus.Invalid;
        }

        modified.Add((fromSlot, inventory.GetSlot(fromSlot)));
        modified.Add((toSlot, inventory.GetSlot(toSlot)));
        return OpStatus.Ok;
    }

    /// <summary>Merges partial stacks and sorts the backpack (<c>9..35</c>); the hotbar and equipment are untouched.</summary>
    public static OpStatus Sort(ItemRules rules, InventoryContainer inventory, List<(ushort SlotIndex, ItemSlot Slot)> modified)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(modified);
        modified.Clear();
        ReadOnlySpan<ItemSlot> before = inventory.Slots;
        Span<ItemSlot> beforeSnap = stackalloc ItemSlot[before.Length];
        before.CopyTo(beforeSnap);
        if (InventorySorting.SortBackpack(rules, inventory))
        {
            CollectModifiedSlots(beforeSnap, inventory.Slots, modified);
        }

        return OpStatus.Ok;
    }

    /// <summary>Destroys all of a slot (or <paramref name="quantity"/> of it) permanently; nothing reaches the ground.</summary>
    public static OpStatus Destroy(InventoryContainer inventory, ushort slotIndex, int quantity, List<(ushort SlotIndex, ItemSlot Slot)> modified)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(modified);
        if (slotIndex >= inventory.Capacity)
        {
            return OpStatus.Invalid;
        }

        ItemSlot slot = inventory.GetSlot(slotIndex);
        if (slot.IsEmpty)
        {
            return OpStatus.NotFound;
        }

        int destroyQty = quantity <= 0 || quantity >= slot.Quantity ? slot.Quantity : quantity;
        ItemSlot remainder = slot.Quantity > destroyQty ? slot with { Quantity = slot.Quantity - destroyQty } : ItemSlot.Empty;
        inventory.SetSlot(slotIndex, in remainder);
        modified.Clear();
        modified.Add((slotIndex, remainder));
        return OpStatus.Ok;
    }
}
