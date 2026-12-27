// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Items;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Networking.Session;

/// <summary>The one reader of an item from a row of a packet. Every value is taken as the server sends it.</summary>
internal static class ItemWireReading
{
    /// <summary>Builds the item of a stack.</summary>
    /// <returns>The item, or <see cref="ItemSlot.Empty"/> without an item or a quantity.</returns>
    public static ItemSlot ToItem(this in ItemStackWire stack, float freshnessSeconds = 0f) =>
        stack.ItemId == 0 || stack.Quantity <= 0
            ? ItemSlot.Empty
            : new ItemSlot(
                stack.ItemId,
                stack.Quantity,
                Durability: stack.Durability,
                UpgradeLevel: stack.UpgradeLevel,
                FreshnessSeconds: freshnessSeconds,
                Enchantments: new ItemEnchantments(stack.EnchantLines, stack.EnchantCount),
                Sockets: new ItemSockets(stack.Sockets));

    /// <summary>Builds the item of a slot, with its freshness.</summary>
    /// <returns>The item, or <see cref="ItemSlot.Empty"/> when the slot is empty.</returns>
    public static ItemSlot ToItem(this in ItemSlotWire slot) => slot.Stack.ToItem(slot.FreshnessSeconds);
}
