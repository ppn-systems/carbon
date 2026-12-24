// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>The stacks a window may take from: the bag, never a worn slot.</summary>
internal static class BagSlots
{
    /// <summary>Gets the stack in bag slot <paramref name="slot"/>, or an empty one outside the bag.</summary>
    internal static ItemSlot Read(IWorldSession session, int slot)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(bag);
        return (uint)slot < PlayerInventoryLayout.BagLimit ? bag[slot] : ItemSlot.Empty;
    }
}
