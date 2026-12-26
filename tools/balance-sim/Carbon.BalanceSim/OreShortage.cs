// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Economy;
using Carbon.Items.Crafting;

namespace Carbon.BalanceSim;

/// <summary>
/// The ore the next kit and the next forge step still lack: every missing piece and material is followed down its recipes,
/// what is held is taken off on the way, and what a vein gives is counted.
/// </summary>
internal sealed class OreShortage(GameEconomy economy, GearLadder ladder, CharacterState state, Wardrobe wardrobe, Forging forging, VeinField field)
{
    private const int MaxDepth = 6;

    /// <summary>Gets the units lacking of each vein's ore.</summary>
    /// <returns>One entry per vein, in the order of the field.</returns>
    public double[] ByVein()
    {
        double[] missing = new double[field.Veins.Count];
        Dictionary<uint, long> held = [];
        int kit = Math.Min(ladder.TierCount, wardrobe.LowestBest + 1);
        for (int s = 0; s < GearLadder.Slots.Length; s++)
        {
            if (wardrobe.TierOf(s) < kit && ladder.Kit(kit, s) is { } piece)
            {
                this.Follow(piece.Id, 1L, held, missing, 0);
            }
        }

        foreach ((uint itemId, long quantity) in forging.NextStepMaterials())
        {
            this.Follow(itemId, quantity, held, missing, 0);
        }

        return missing;
    }

    private void Follow(uint itemId, long quantity, Dictionary<uint, long> held, double[] missing, int depth)
    {
        long have = held.TryGetValue(itemId, out long left) ? left : state.Stock.Count(itemId);
        long taken = Math.Min(have, quantity);
        held[itemId] = have - taken;
        quantity -= taken;
        if (quantity <= 0L)
        {
            return;
        }

        for (int v = 0; v < field.Veins.Count; v++)
        {
            if (economy.Items.ResolveId(field.Veins[v].Ore) == itemId)
            {
                missing[v] += quantity;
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
                this.Follow(ingredient.ItemId, ingredient.Quantity * crafts, held, missing, depth + 1);
            }

            return;
        }
    }
}
