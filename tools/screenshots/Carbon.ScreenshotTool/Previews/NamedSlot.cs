// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>The inventory slot a preview names after its colon.</summary>
internal static class NamedSlot
{
    public static bool TryParse(PreviewSeed seed, out int slot) =>
        int.TryParse(seed.Argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out slot) &&
        slot >= 0 && slot < PlayerInventoryLayout.TotalCapacity;

    /// <summary>Returns why the slot shows nothing, or <see langword="null"/>.</summary>
    public static string? Failure(PreviewSeed seed)
    {
        if (!TryParse(seed, out int slot))
        {
            return $"'{seed.Name}' names no inventory slot";
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        seed.Session.CopyInventorySlots(slots);
        return slots[slot].IsEmpty ? $"'{seed.Name}': slot {slot.ToString(CultureInfo.InvariantCulture)} is empty" : null;
    }
}
