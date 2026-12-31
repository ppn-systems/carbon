// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Economy.Vendor;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>What the bag and the chests in reach hold together (ADR-123), for display; the server checks every craft.</summary>
internal static class CraftStock
{
    /// <summary>Whether bag and storage together hold one craft's ingredients.</summary>
    public static bool CanCraft(IWorldInventoryView? storage, ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe)
    {
        Span<int> stored = stackalloc int[recipe.Ingredients.Count];
        for (int i = 0; i < stored.Length; i++)
        {
            stored[i] = storage?.CountInStorage(recipe.Ingredients[i].ItemId) ?? 0;
        }

        return StorageSplit.Covers(recipe, slots, stored);
    }
}
