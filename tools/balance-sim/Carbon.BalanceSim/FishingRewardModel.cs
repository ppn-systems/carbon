// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Economy;
using Carbon.Economy.Fishing;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;

namespace Carbon.BalanceSim;

/// <summary>
/// Fishing (ADR-083): the best rod in the best water, hour and biome, reeling the moment a fish bites, each fish sold raw
/// or as the dish that pays most for it. <c>FishingTableTests</c> keeps the finer half-of-hunting limit.
/// </summary>
internal static class FishingRewardModel
{
    /// <summary>Seconds from a bite to the next cast.</summary>
    private const double SecondsBetweenCasts = 1d;

    private static readonly string[] s_homeGrown = ["wheat", "berries", "wild_mushroom"];

    public static double CastsPerHour(in FishingRod rod) =>
        3600d / (((rod.MinWaitSeconds + rod.MaxWaitSeconds) * 0.5d) + SecondsBetweenCasts);

    public static IReadOnlyList<IncomeSourceRow> Measure(GameEconomy economy, SimulationResult run)
    {
        if (economy.Fishing is not { } table)
        {
            return [];
        }

        double perHour = GoldPerHour(economy, table);
        return [.. IncomeSourceRow.Bands(run).Select(b => new IncomeSourceRow("fishing", b.MinLevel, b.MaxLevel, perHour, b.Hunting, Repeatable: true, "best rod, water, hour and biome"))];
    }

    private static double GoldPerHour(GameEconomy economy, FishingTable table)
    {
        FishSpec[] fish = table.Fish.ToArray();
        double[] prices = [.. fish.Select(f => BestPrice(economy, fish, f.ItemId))];
        FishingRod rod = table.Rods[^1];
        double best = 0d;
        for (WaterDepthTier tier = WaterDepthTier.Shore; tier <= WaterDepthTier.Abyss; tier++)
        {
            for (int hour = 0; hour < 24; hour++)
            {
                foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
                {
                    double weight = 0d;
                    double value = 0d;
                    for (int i = 0; i < fish.Length; i++)
                    {
                        if (fish[i].Bites(tier, hour, biome, rod.Rank))
                        {
                            weight += fish[i].Weight;
                            value += fish[i].Weight * prices[i];
                        }
                    }

                    best = weight <= 0d ? best : Math.Max(best, value / weight);
                }
            }
        }

        return best * CastsPerHour(rod);
    }

    // Raw, or per fish of a recipe whose only fish is this one, less the station fee and the bought ingredients.
    private static double BestPrice(GameEconomy economy, FishSpec[] fish, uint itemId)
    {
        double best = economy.Prices.GetMaxSellPrice(itemId);
        foreach (CraftingRecipe recipe in economy.Recipes.All)
        {
            int used = 0;
            bool otherFish = false;
            double gold = -economy.Prices.GetCraftingFee(recipe);
            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                if (ingredient.ItemId == itemId)
                {
                    used += ingredient.Quantity;
                }
                else if (fish.Any(f => f.ItemId == ingredient.ItemId))
                {
                    otherFish = true;
                }
                else if (!economy.Items.TryGet(ingredient.ItemId, out ItemCatalogEntry? item) || !s_homeGrown.Contains(item.Code))
                {
                    gold -= economy.Prices.GetListPrice(ingredient.ItemId) * ingredient.Quantity;
                }
            }

            if (used == 0 || otherFish)
            {
                continue;
            }

            for (int i = 0; i < recipe.OutputCount; i++)
            {
                ItemSlot dish = recipe.GetOutput(i);
                gold += economy.Prices.GetMaxSellPrice(dish.ItemId) * dish.Quantity;
            }

            best = Math.Max(best, gold / used);
        }

        return best;
    }
}
