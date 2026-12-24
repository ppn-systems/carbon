// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>What the bag and the chests in reach hold together (ADR-123), for display; the server checks every craft.</summary>
internal static class CraftStock
{
    /// <summary>Whether bag and storage together hold one craft's ingredients.</summary>
    public static bool CanCraft(IWorldInventoryView? storage, ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe)
    {
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i];
            if (PlayerInventoryLayout.CountItem(slots, ingredient.ItemId) + (storage?.CountInStorage(ingredient.ItemId) ?? 0) < ingredient.Quantity)
            {
                return false;
            }
        }

        return true;
    }
}
