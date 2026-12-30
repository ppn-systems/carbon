// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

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

        if (!InventorySlotRules.TryMoveOrEquipSlot(rules, inventory, fromSlot, toSlot))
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
        if (!InventorySlotRules.TrySplitStack(rules, inventory, fromSlot, toSlot, quantity))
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

    /// <summary>
    /// Validates whether <paramref name="slot"/> may occupy <paramref name="slotIndex"/> (ADR-080: equip level locks retired).
    /// </summary>
    public static bool CanAcceptSlotItem(ItemRules rules, int slotIndex, in ItemSlot slot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        EquipmentSlotKind required = PlayerInventoryLayout.GetRequiredEquipKind(slotIndex);
        if (required == EquipmentSlotKind.None || slot.IsEmpty)
        {
            return true;
        }

        if (!rules.Items.TryGet(slot.ItemId, out ItemArchetype? def))
        {
            return false;
        }

        // Rings and amulets fit either accessory slot.
        return def.EquipSlot == required || (PlayerInventoryLayout.IsAccessoryKind(required) && PlayerInventoryLayout.IsAccessoryKind(def.EquipSlot));
    }

    /// <summary>
    /// Moves, merges, swaps, or equips between <paramref name="fromSlot"/> and <paramref name="toSlot"/>
    /// while strictly enforcing armor slot constraints (<c>36..39</c>).
    /// </summary>
    public static bool TryMoveOrEquipSlot(ItemRules rules, InventoryContainer inventory, int fromSlot, int toSlot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        if (fromSlot == toSlot ||
            (uint)fromSlot >= (uint)inventory.Capacity ||
            (uint)toSlot >= (uint)inventory.Capacity)
        {
            return false;
        }

        ItemSlot source = inventory.GetSlot(fromSlot);
        if (source.IsEmpty)
        {
            return false;
        }

        ItemSlot target = inventory.GetSlot(toSlot);
        if (!CanAcceptSlotItem(rules, toSlot, in source) || !CanAcceptSlotItem(rules, fromSlot, in target))
        {
            return false;
        }

        int maxStack = rules.GetMaxStackSize(source.ItemId);
        return inventory.TryMoveOrSwap(fromSlot, toSlot, maxStack);
    }

    /// <summary>
    /// Moves <paramref name="quantity"/> units of the stack in bag slot <paramref name="fromSlot"/> into bag slot
    /// <paramref name="toSlot"/>, which must be empty or hold the same stackable item with room for all of them.
    /// <paramref name="quantity"/> must leave at least one unit behind (moving the whole stack is a move).
    /// Quantity is conserved: nothing is created or destroyed.
    /// </summary>
    /// <returns><see langword="true"/> when the split was applied; otherwise nothing changed.</returns>
    public static bool TrySplitStack(ItemRules rules, InventoryContainer inventory, int fromSlot, int toSlot, int quantity)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        int bagCap = Math.Min(PlayerInventoryLayout.BagLimit, inventory.Capacity);
        if (fromSlot == toSlot || (uint)fromSlot >= (uint)bagCap || (uint)toSlot >= (uint)bagCap)
        {
            return false;
        }

        ItemSlot source = inventory.GetSlot(fromSlot);
        if (source.IsEmpty || !source.IsStackable || quantity <= 0 || quantity >= source.Quantity)
        {
            return false;
        }

        ItemSlot target = inventory.GetSlot(toSlot);
        // All of the units or none: a slot without room for every one of them is in the way.
        if (!target.IsEmpty && StackTransfer.Room(in target, in source, rules.GetMaxStackSize(source.ItemId)) < quantity)
        {
            return false;
        }

        inventory.SetSlot(fromSlot, source with { Quantity = source.Quantity - quantity });
        inventory.SetSlot(toSlot, target.IsEmpty ? source with { Quantity = quantity } : target.MergeWith(in source, quantity));
        return true;
    }
}
