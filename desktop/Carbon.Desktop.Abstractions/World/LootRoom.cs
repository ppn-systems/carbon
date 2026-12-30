// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>Whether the bag has room for a ground drop, so the client can say why it stays there. The server decides.</summary>
public static class LootRoom
{
    /// <summary>Gets whether at least one unit of <paramref name="loot"/> fits the bag; gold and diamonds always do.</summary>
    /// <param name="slots">The inventory slots.</param>
    /// <param name="maxStack">The drop's largest stack size.</param>
    /// <param name="loot">The ground drop.</param>
    /// <returns><see langword="false"/> when no bag slot can take any of it.</returns>
    public static bool Fits(ReadOnlySpan<ItemSlot> slots, int maxStack, in RemoteEntityView loot)
    {
        if (loot.LootCurrency != LootCurrency.None)
        {
            return true;
        }

        ItemSlot unit = new(loot.ArchetypeId, 1, UpgradeLevel: loot.WeaponUpgradeLevel);
        return StackTransfer.HasRoom(slots[..Math.Min(PlayerInventoryLayout.BagLimit, slots.Length)], in unit, maxStack);
    }
}
