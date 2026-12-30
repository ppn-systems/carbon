// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Economy.Vendor;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// How many times a recipe can be crafted now, by running the server's own craft step on a copy of the bag. For display
/// only; the server checks every craft.
/// </summary>
/// <param name="Max">Crafts possible in one request, <c>0</c> to <see cref="CraftingLimits.MaxPerRequest"/>.</param>
/// <param name="Block">Why none is possible; <see cref="CraftBlock.None"/> when <paramref name="Max"/> is above zero.</param>
internal readonly record struct CraftPlan(int Max, CraftBlock Block)
{
    /// <summary>Plans <paramref name="recipe"/>.</summary>
    /// <param name="scratch">A caller-owned container of <see cref="PlayerInventoryLayout.TotalCapacity"/> slots; overwritten.</param>
    /// <param name="slots">The player's slots.</param>
    /// <param name="recipe">Recipe.</param>
    /// <param name="stacks">Item stack sizes.</param>
    /// <param name="gold">The player's gold.</param>
    /// <param name="fee">Fee of one craft.</param>
    /// <param name="stationInReach">Whether the recipe's station is in reach.</param>
    /// <param name="storage">Where the chests in reach are counted (ADR-123); <see langword="null"/> for the bag alone.</param>
    public static CraftPlan Compute(
        InventoryContainer scratch,
        ReadOnlySpan<ItemSlot> slots,
        CraftingRecipe recipe,
        IStackSizeProvider stacks,
        long gold,
        long fee,
        bool stationInReach,
        IWorldInventoryView? storage = null)
    {
        ArgumentNullException.ThrowIfNull(scratch);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(stacks);
        if (!stationInReach)
        {
            return new CraftPlan(0, CraftBlock.Station);
        }

        if (!CraftStock.CanCraft(storage, slots, recipe))
        {
            return new CraftPlan(0, CraftBlock.Materials);
        }

        int affordable = fee > 0 ? (int)Math.Min(CraftingLimits.MaxPerRequest, gold / fee) : CraftingLimits.MaxPerRequest;
        if (affordable <= 0)
        {
            return new CraftPlan(0, CraftBlock.Gold);
        }

        for (int i = 0; i < scratch.Capacity; i++)
        {
            scratch.SetSlot(i, i < slots.Length ? slots[i] : ItemSlot.Empty);
        }

        Span<int> stored = stackalloc int[recipe.Ingredients.Count];
        for (int i = 0; i < stored.Length; i++)
        {
            stored[i] = storage?.CountInStorage(recipe.Ingredients[i].ItemId) ?? 0;
        }

        int max = CraftingQuantityRule.CountCrafts(scratch, recipe, stacks, affordable, stored);

        // Ingredients are there and nothing was crafted: the output does not fit.
        return new CraftPlan(max, max > 0 ? CraftBlock.None : CraftBlock.Room);
    }
}
