// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Economy.Vendor;

/// <summary>How many crafts of a recipe a bag holds materials and room for, by the server's own craft step.</summary>
public static class CraftingQuantityRule
{
    /// <summary>Crafts <paramref name="recipe"/> on <paramref name="scratch"/> until it fails or <paramref name="limit"/> is reached.</summary>
    /// <param name="scratch">A copy of the bag; it is changed.</param>
    /// <param name="recipe">Recipe.</param>
    /// <param name="stacks">Item stack sizes.</param>
    /// <param name="limit">The most crafts to count.</param>
    public static int CountCrafts(InventoryContainer scratch, CraftingRecipe recipe, IStackSizeProvider stacks, int limit)
    {
        ArgumentNullException.ThrowIfNull(scratch);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(stacks);

        CraftContext context = new(recipe.Station, ushort.MaxValue, ushort.MaxValue);
        int count = 0;
        while (count < limit && RecipeMatcher.TryCraft(scratch, recipe, stacks, context, PlayerInventoryLayout.BagLimit).IsOk)
        {
            count++;
        }

        return count;
    }

    /// <summary>As <see cref="CountCrafts(InventoryContainer, CraftingRecipe, IStackSizeProvider, int)"/>, with storage paying what the bag lacks.</summary>
    /// <param name="scratch">A copy of the bag; it is changed.</param>
    /// <param name="recipe">Recipe.</param>
    /// <param name="stacks">Item stack sizes.</param>
    /// <param name="limit">The most crafts to count.</param>
    /// <param name="stored">Per ingredient, the units of its item that storage holds; it is changed.</param>
    public static int CountCrafts(InventoryContainer scratch, CraftingRecipe recipe, IStackSizeProvider stacks, int limit, Span<int> stored)
    {
        ArgumentNullException.ThrowIfNull(scratch);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(stacks);

        CraftContext context = new(recipe.Station, ushort.MaxValue, ushort.MaxValue);
        Span<int> missing = stackalloc int[recipe.Ingredients.Count];
        int count = 0;
        while (count < limit)
        {
            int bag = Math.Min(PlayerInventoryLayout.BagLimit, scratch.Capacity);
            CraftingRecipe fromBag = StorageSplit.ForBag(recipe, scratch.Slots[..bag], stored, missing);
            if (!RecipeMatcher.TryCraft(scratch, fromBag, stacks, context, PlayerInventoryLayout.BagLimit).IsOk)
            {
                break;
            }

            for (int i = 0; i < missing.Length; i++)
            {
                for (int j = 0; j < stored.Length; j++)
                {
                    if (recipe.Ingredients[j].ItemId == recipe.Ingredients[i].ItemId)
                    {
                        stored[j] -= missing[i];
                    }
                }
            }

            count++;
        }

        return count;
    }
}
