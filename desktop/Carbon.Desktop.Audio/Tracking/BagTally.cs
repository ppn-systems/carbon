// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>Counts what is in a bag, stacks in full.</summary>
public static class BagTally
{
    /// <summary>Gets the items in <paramref name="slots"/>.</summary>
    public static int Count(ReadOnlySpan<ItemSlot> slots)
    {
        int count = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            count += Math.Max(0, slots[i].Quantity);
        }

        return count;
    }
}
