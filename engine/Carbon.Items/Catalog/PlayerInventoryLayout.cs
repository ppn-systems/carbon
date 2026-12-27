// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Traders.C2S;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Items.Catalog;

/// <summary>
/// Authoritative 42-slot player inventory layout partitioning Hotbar (<c>0..8</c>), 3x9 Backpack (<c>9..35</c>),
/// 4 dedicated Armor paper-doll slots (<c>36..39</c>) and 2 Accessory slots (<c>40..41</c>, ADR-020).
/// </summary>
public static class PlayerInventoryLayout
{
    /// <summary>Hotbar slot count (<c>0..8</c>).</summary>
    public const int HotbarCount = 9;

    /// <summary>First backpack slot index (<c>9</c>).</summary>
    public const int BackpackStart = 9;

    /// <summary>Exclusive end of bag storage (hotbar + backpack = 36 slots).</summary>
    public const int BagLimit = SellItemsToTrader.MaxItems;

    /// <summary>Dedicated Head armor slot index.</summary>
    public const int HeadSlot = 36;

    /// <summary>Dedicated Chest armor slot index.</summary>
    public const int ChestSlot = 37;

    /// <summary>Dedicated Legs armor slot index.</summary>
    public const int LegsSlot = 38;

    /// <summary>Dedicated Feet armor slot index.</summary>
    public const int FeetSlot = 39;

    /// <summary>The number of armor slots, <see cref="HeadSlot"/> through <see cref="FeetSlot"/>.</summary>
    public const int ArmorSlotCount = FeetSlot - HeadSlot + 1;

    /// <summary>First accessory (ring/amulet) slot index (ADR-020).</summary>
    public const int Accessory1Slot = 40;

    /// <summary>Second accessory (ring/amulet) slot index (ADR-020).</summary>
    public const int Accessory2Slot = 41;

    /// <summary>Total capacity of a player's inventory (<c>42</c>).</summary>
    public const int TotalCapacity = 42;

    /// <summary>Returns the required <see cref="EquipmentSlotKind"/> for <paramref name="slotIndex"/>, or <see cref="EquipmentSlotKind.None"/> for general bag slots.</summary>
    public static EquipmentSlotKind GetRequiredEquipKind(int slotIndex) => slotIndex switch
    {
        HeadSlot => EquipmentSlotKind.Head,
        ChestSlot => EquipmentSlotKind.Chest,
        LegsSlot => EquipmentSlotKind.Legs,
        FeetSlot => EquipmentSlotKind.Feet,
        Accessory1Slot => EquipmentSlotKind.Accessory1,
        Accessory2Slot => EquipmentSlotKind.Accessory2,
        _ => EquipmentSlotKind.None,
    };

    /// <summary>Returns whether <paramref name="kind"/> is one of the two interchangeable accessory kinds.</summary>
    public static bool IsAccessoryKind(EquipmentSlotKind kind) =>
        kind is EquipmentSlotKind.Accessory1 or EquipmentSlotKind.Accessory2;

    /// <summary>
    /// Returns the equipment slot index an item of <paramref name="kind"/> goes to on quick-equip: the matching armor
    /// slot, or the first empty accessory slot (the first accessory slot when both are taken); <c>-1</c> otherwise.
    /// </summary>
    public static int GetQuickEquipSlotIndex(ReadOnlySpan<ItemSlot> slots, EquipmentSlotKind kind)
    {
        int armor = GetArmorSlotIndex(kind);
        if (armor >= 0)
        {
            return armor < slots.Length ? armor : -1;
        }

        if (!IsAccessoryKind(kind) || Accessory2Slot >= slots.Length)
        {
            return -1;
        }

        return slots[Accessory1Slot].IsEmpty || !slots[Accessory2Slot].IsEmpty ? Accessory1Slot : Accessory2Slot;
    }

    /// <summary>Returns the dedicated armor slot index for <paramref name="kind"/>, or <c>-1</c> if non-armor.</summary>
    public static int GetArmorSlotIndex(EquipmentSlotKind kind) => kind switch
    {
        EquipmentSlotKind.Head => HeadSlot,
        EquipmentSlotKind.Chest => ChestSlot,
        EquipmentSlotKind.Legs => LegsSlot,
        EquipmentSlotKind.Feet => FeetSlot,
        EquipmentSlotKind.None
        or EquipmentSlotKind.MainHand
        or EquipmentSlotKind.OffHand
        or EquipmentSlotKind.Tool
        or EquipmentSlotKind.Accessory1
        or EquipmentSlotKind.Accessory2
        or _ => -1,
    };

    /// <summary>
    /// Validates whether <paramref name="slot"/> may occupy <paramref name="slotIndex"/> (ADR-080: equip level locks retired).
    /// </summary>
    public static bool CanAcceptSlotItem(ItemRules rules, int slotIndex, in ItemSlot slot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        EquipmentSlotKind required = GetRequiredEquipKind(slotIndex);
        if (required == EquipmentSlotKind.None || slot.IsEmpty)
        {
            return true;
        }

        if (!rules.Items.TryGet(slot.ItemId, out ItemArchetype? def))
        {
            return false;
        }

        // Rings and amulets fit either accessory slot.
        return def.EquipSlot == required || (IsAccessoryKind(required) && IsAccessoryKind(def.EquipSlot));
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
    /// Inserts or merges <paramref name="incoming"/> strictly into bag slots (<c>0..35</c>),
    /// never spilling into equipped armor slots (<c>36..39</c>).
    /// </summary>
    public static int TryAddBagItem(InventoryContainer inventory, in ItemSlot incoming, int maxStackSize)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (incoming.IsEmpty)
        {
            return 0;
        }

        return inventory.Spread(in incoming, maxStackSize, Math.Min(BagLimit, inventory.Capacity));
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
        int bagCap = Math.Min(BagLimit, inventory.Capacity);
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

    /// <summary>Counts the plain units (<see cref="ItemSlot.IsPlain"/>) of <paramref name="itemId"/> in the bag (<c>0..BagLimit-1</c>).</summary>
    public static int CountItem(ReadOnlySpan<ItemSlot> slots, uint itemId) =>
        InventoryContainer.CountItem(slots[..Math.Min(BagLimit, slots.Length)], itemId);
}
