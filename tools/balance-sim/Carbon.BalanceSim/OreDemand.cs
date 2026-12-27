// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Economy;
using Carbon.Items.Crafting;

namespace Carbon.BalanceSim;

/// <summary>
/// What the veins must give for an item: it is followed down its recipes, what is held is taken off on the way, and the
/// ore a vein gives is counted.
/// </summary>
internal sealed class OreDemand(GameEconomy economy, VeinField field)
{
    private const int MaxDepth = 6;

    /// <summary>Gets a count of nothing, one entry per vein.</summary>
    public double[] Empty() => new double[field.Veins.Count];

    /// <summary>Adds what an item takes from the veins.</summary>
    /// <param name="itemId">Item wanted.</param>
    /// <param name="quantity">Units wanted.</param>
    /// <param name="stock">Units held of an item.</param>
    /// <param name="left">Units of each item held that earlier wants have not taken.</param>
    /// <param name="units">Units each vein must give, added to.</param>
    public void Add(uint itemId, long quantity, Func<uint, long> stock, Dictionary<uint, long> left, double[] units) =>
        this.Follow(itemId, quantity, stock, left, units, 0);

    private void Follow(uint itemId, long quantity, Func<uint, long> stock, Dictionary<uint, long> left, double[] units, int depth)
    {
        long have = left.TryGetValue(itemId, out long rest) ? rest : stock(itemId);
        long taken = Math.Min(have, quantity);
        left[itemId] = have - taken;
        quantity -= taken;
        if (quantity <= 0L)
        {
            return;
        }

        for (int v = 0; v < field.Veins.Count; v++)
        {
            if (economy.Items.ResolveId(field.Veins[v].Ore) == itemId)
            {
                units[v] += quantity;
                return;
            }
        }

        if (depth >= MaxDepth)
        {
            return;
        }

        foreach (CraftingRecipe recipe in economy.Recipes.All)
        {
            if (recipe.Output.ItemId != itemId)
            {
                continue;
            }

            long crafts = (quantity + recipe.Output.Quantity - 1) / recipe.Output.Quantity;
            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                this.Follow(ingredient.ItemId, ingredient.Quantity * crafts, stock, left, units, depth + 1);
            }

            return;
        }
    }
}
