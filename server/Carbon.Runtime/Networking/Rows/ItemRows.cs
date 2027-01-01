// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Items;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Storage;

namespace Carbon.Runtime.Networking.Rows;

/// <summary>The one writer of an item into a row of a packet. An empty slot writes an empty stack.</summary>
internal static class ItemRows
{
    public static ItemStackWire ToStackWire(this in ItemSlot item) => new()
    {
        ItemId = (ushort)item.ItemId,
        Quantity = item.Quantity,
        Durability = item.Durability,
        UpgradeLevel = item.UpgradeLevel,
        EnchantLines = item.Enchantments.PackedLines,
        EnchantCount = item.Enchantments.AppliedCount,
        Sockets = item.Sockets.Packed,
    };

    public static ItemSlotWire ToSlotWire(this in ItemSlot item, int slotIndex) => new()
    {
        SlotIndex = (ushort)slotIndex,
        Stack = item.ToStackWire(),
        FreshnessSeconds = item.FreshnessSeconds,
    };

    public static ItemSlotWire ToSlotWire(this in StoredItemSlot item, int slotIndex) => new()
    {
        SlotIndex = (ushort)slotIndex,
        Stack = new ItemStackWire
        {
            ItemId = item.ItemId,
            Quantity = item.Quantity,
            Durability = item.Durability,
            UpgradeLevel = item.UpgradeLevel,
            EnchantLines = item.EnchantLines,
            EnchantCount = item.EnchantCount,
            Sockets = item.Sockets,
        },
        FreshnessSeconds = item.FreshnessSeconds,
    };
}
