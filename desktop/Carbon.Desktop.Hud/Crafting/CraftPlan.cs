// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// How many times a recipe can be crafted now, by running the server's own craft step on a copy of the bag. For display
/// only; the server checks every craft.
/// </summary>
/// <param name="Max">Crafts possible in one request, <c>0</c> to <see cref="MaxQuantity"/>.</param>
/// <param name="Block">Why none is possible; <see cref="CraftBlock.None"/> when <paramref name="Max"/> is above zero.</param>
internal readonly record struct CraftPlan(int Max, CraftBlock Block)
{
    /// <summary>The most crafts one request may ask for (<c>AuthoritativeWorld</c> refuses more).</summary>
    public const int MaxQuantity = 64;

    /// <summary>Plans <paramref name="recipe"/>.</summary>
    /// <param name="scratch">A caller-owned container of <see cref="PlayerInventoryLayout.TotalCapacity"/> slots; overwritten.</param>
    /// <param name="slots">The player's slots.</param>
    /// <param name="recipe">Recipe.</param>
    /// <param name="stacks">Item stack sizes.</param>
    /// <param name="gold">The player's gold as last synced; <c>0</c> limits nothing.</param>
    /// <param name="fee">Fee of one craft.</param>
    /// <param name="stationInReach">Whether the recipe's station is in reach.</param>
    public static CraftPlan Compute(
        InventoryContainer scratch,
        ReadOnlySpan<ItemSlot> slots,
        CraftingRecipe recipe,
        IStackSizeProvider stacks,
        long gold,
        long fee,
        bool stationInReach)
    {
        ArgumentNullException.ThrowIfNull(scratch);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(stacks);
        if (!stationInReach)
        {
            return new CraftPlan(0, CraftBlock.Station);
        }

        if (!PlayerInventoryLayout.CanCraft(slots, recipe))
        {
            return new CraftPlan(0, CraftBlock.Materials);
        }

        // A balance of zero may only mean that no WalletSync has arrived (none is sent on world entry, issue #410), so
        // it blocks nothing and the server decides.
        int affordable = fee > 0 && gold > 0 ? (int)Math.Min(MaxQuantity, gold / fee) : MaxQuantity;
        if (affordable <= 0)
        {
            return new CraftPlan(0, CraftBlock.Gold);
        }

        for (int i = 0; i < scratch.Capacity; i++)
        {
            scratch.SetSlot(i, i < slots.Length ? slots[i] : ItemSlot.Empty);
        }

        CraftContext context = new(recipe.Station, ushort.MaxValue, ushort.MaxValue);
        int max = 0;
        while (max < affordable && RecipeMatcher.TryCraft(scratch, recipe, stacks, context, PlayerInventoryLayout.BagLimit).IsOk)
        {
            max++;
        }

        // Ingredients are there and nothing was crafted: the output does not fit.
        return new CraftPlan(max, max > 0 ? CraftBlock.None : CraftBlock.Room);
    }
}
