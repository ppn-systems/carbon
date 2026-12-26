// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// What the wire says of one item besides which it is and how many: the one reader of an item for a pushed slot, the
/// bag's list and items sent as columns. Every value is taken as the server sends it.
/// </summary>
internal readonly record struct WireItem(
    float Durability,
    byte UpgradeLevel,
    ulong EnchantLines,
    byte EnchantCount,
    ushort Sockets,
    float FreshnessSeconds)
{
    /// <summary>Builds the item.</summary>
    /// <returns>The item, or <see cref="ItemSlot.Empty"/> without an item or a quantity.</returns>
    public ItemSlot Read(uint itemId, int quantity) =>
        itemId == 0U || quantity <= 0
            ? ItemSlot.Empty
            : new ItemSlot(
                itemId,
                quantity,
                Durability: this.Durability,
                UpgradeLevel: this.UpgradeLevel,
                FreshnessSeconds: this.FreshnessSeconds,
                Enchantments: new ItemEnchantments(this.EnchantLines, this.EnchantCount),
                Sockets: new ItemSockets(this.Sockets));
}
