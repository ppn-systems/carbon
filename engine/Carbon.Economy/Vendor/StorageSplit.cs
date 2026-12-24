// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Economy.Vendor;

/// <summary>Splits one craft of a recipe between the bag, which pays first, and nearby storage (ADR-123).</summary>
public static class StorageSplit
{
    /// <summary>Whether bag and storage together hold one craft's ingredients; upgraded gear in the bag does not count.</summary>
    /// <param name="recipe">Recipe.</param>
    /// <param name="bag">The player's slots; only the bag's are counted.</param>
    /// <param name="stored">Per ingredient, the units of its item that storage holds.</param>
    public static bool Covers(CraftingRecipe recipe, ReadOnlySpan<ItemSlot> bag, ReadOnlySpan<int> stored)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i];
            if (PlayerInventoryLayout.CountItem(bag, ingredient.ItemId) + stored[i] < ingredient.Quantity)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>What the bag pays for one craft of <paramref name="recipe"/>.</summary>
    /// <param name="recipe">Recipe.</param>
    /// <param name="bag">The bag's slots.</param>
    /// <param name="stored">Per ingredient, the units of its item that storage holds.</param>
    /// <param name="missing">Per ingredient, the units storage pays; written.</param>
    /// <returns>
    /// The recipe with only the bag's share as ingredients; <paramref name="recipe"/> itself when the bag pays all of it or
    /// bag and storage together are short.
    /// </returns>
    public static CraftingRecipe ForBag(CraftingRecipe recipe, ReadOnlySpan<ItemSlot> bag, ReadOnlySpan<int> stored, Span<int> missing)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        RecipeIngredient[]? fromBag = null;
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i];

            // An item listed twice is paid for twice, from the same bag and the same chests.
            int before = 0;
            for (int j = 0; j < i; j++)
            {
                before += recipe.Ingredients[j].ItemId == ingredient.ItemId ? recipe.Ingredients[j].Quantity : 0;
            }

            int held = InventoryContainer.CountItem(bag, ingredient.ItemId);
            missing[i] = Math.Max(0, ingredient.Quantity - Math.Max(0, held - before));
            if (missing[i] == 0)
            {
                continue;
            }

            if (stored[i] < before + ingredient.Quantity - held)
            {
                return recipe;
            }

            if (fromBag is null)
            {
                fromBag = new RecipeIngredient[recipe.Ingredients.Count];
                for (int j = 0; j < fromBag.Length; j++)
                {
                    fromBag[j] = recipe.Ingredients[j];
                }
            }

            fromBag[i] = ingredient with { Quantity = ingredient.Quantity - missing[i] };
        }

        return fromBag is null ? recipe : recipe with { Ingredients = fromBag };
    }
}
