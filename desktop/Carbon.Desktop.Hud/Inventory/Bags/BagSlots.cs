// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Inventory.Bags;

/// <summary>The stacks a window may take from: the bag, never a worn slot.</summary>
internal static class BagSlots
{
    /// <summary>Gets the stack in bag slot <paramref name="slot"/>, or an empty one outside the bag.</summary>
    internal static ItemSlot Read(IWorldInventoryView inventory, int slot)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        return (uint)slot < PlayerInventoryLayout.BagLimit ? bag[slot] : ItemSlot.Empty;
    }
}
