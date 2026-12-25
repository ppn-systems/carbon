// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Economy;
using Carbon.Items.Definitions;

namespace Carbon.BalanceSim;

/// <summary>Refines the reagents of the kit being worked on, so a large piece never needs every raw material at once.</summary>
internal sealed class ReagentBench(
    GameEconomy economy,
    GearLadder ladder,
    CraftPlanner planner,
    CharacterState state,
    Purse purse,
    Workshop workshop,
    FarmPlan farmPlan,
    Wardrobe wardrobe)
{
    /// <summary>Makes the sub-ingredients of the next pieces one unit at a time.</summary>
    // Incrementally refines and smelts craftable sub-ingredients (ingots, stone_core, ash_essence, hides, toxins)
    // one unit at a time into the stockpile for the active target kit tier so high-quantity pieces (e.g. chitin_cuirass)
    // never require holding 900+ raw reagents in a single atomic transaction.
    public void PrepareTargetKit()
    {
        int targetKitTier = Math.Min(ladder.TierCount, wardrobe.LowestBest + 1);
        long safeRepairGold = purse.WeaponRepairReserve() * 2L;
        for (int s = 0; s < GearLadder.Slots.Length; s++)
        {
            int nextTier = wardrobe.NextTier(s, targetKitTier);
            if (nextTier > targetKitTier || wardrobe.TierOf(s) >= targetKitTier)
            {
                continue;
            }

            IReadOnlyList<ItemCatalogEntry> candidates = wardrobe.Candidates(nextTier, s);

            if (candidates.Count == 0)
            {
                continue;
            }

            ItemCatalogEntry targetPiece = candidates[0];
            Items.Crafting.CraftingRecipe? gearRecipe = null;
            foreach (Items.Crafting.CraftingRecipe candidateRecipe in economy.Recipes.All)
            {
                if (candidateRecipe.Output.ItemId == targetPiece.Id)
                {
                    gearRecipe = candidateRecipe;
                    break;
                }
            }

            if (gearRecipe is null)
            {
                continue;
            }

            foreach (Items.Crafting.RecipeIngredient ing in gearRecipe.Ingredients)
            {
                if (!planner.IsCraftable(ing.ItemId))
                {
                    if (state.Stock.Count(ing.ItemId) < ing.Quantity)
                    {
                        farmPlan.Queue(ing.ItemId);
                    }

                    continue;
                }

                int safety = 0;
                while (state.Stock.Count(ing.ItemId) < ing.Quantity && safety++ < 64)
                {
                    if (!planner.TryPlanCraft(state.Stock, ing.ItemId, 1L, state.Hero.Level, out CraftPlan plan, allowVendorBuy: false, scoreSource: farmPlan.Score) ||
                        plan.VendorGold > 50L ||
                        state.Wallet.Gold - plan.Gold < safeRepairGold)
                    {
                        if (plan.Missing != 0U)
                        {
                            farmPlan.Queue(plan.Missing);
                        }

                        break;
                    }

                    workshop.PayAndCommit(plan);
                }
            }
        }
    }
}
