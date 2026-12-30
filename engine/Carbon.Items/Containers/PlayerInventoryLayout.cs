// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Traders.C2S;
using Carbon.Items.Definitions;

namespace Carbon.Items.Containers;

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

    /// <summary>Counts the plain units (<see cref="ItemSlot.IsPlain"/>) of <paramref name="itemId"/> in the bag (<c>0..BagLimit-1</c>).</summary>
    public static int CountItem(ReadOnlySpan<ItemSlot> slots, uint itemId) =>
        InventoryContainer.CountItem(slots[..Math.Min(BagLimit, slots.Length)], itemId);
}
