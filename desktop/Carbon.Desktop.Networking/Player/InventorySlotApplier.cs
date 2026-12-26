// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Networking.Player;

/// <summary>Applies the server's <see cref="InventorySlotChanged"/> push to the local inventory. The caller holds the world lock.</summary>
internal static class InventorySlotApplier
{
    /// <summary>Writes the pushed slot.</summary>
    /// <param name="pkt">The push.</param>
    /// <param name="inventory">The local inventory.</param>
    /// <returns>Whether the slot's item, forge level or quantity changed; wear and freshness alone do not count.</returns>
    public static bool Apply(InventorySlotChanged pkt, InventoryContainer inventory)
    {
        if (pkt.SlotIndex >= inventory.Capacity)
        {
            return false;
        }

        ItemSlot previous = inventory.GetSlot(pkt.SlotIndex);
        ItemSlot next = new WireItem(
            pkt.Durability, pkt.UpgradeLevel, pkt.EnchantLines, pkt.EnchantCount, pkt.Sockets, pkt.FreshnessSeconds)
            .Read(pkt.ItemId, pkt.Count);
        inventory.SetSlot(pkt.SlotIndex, in next);

        return previous.ItemId != next.ItemId || previous.Quantity != next.Quantity || previous.UpgradeLevel != next.UpgradeLevel;
    }
}
