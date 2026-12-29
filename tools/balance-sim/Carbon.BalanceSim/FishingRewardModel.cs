// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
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
/// Fishing (ADR-083): the best rod in the best water, hour and biome, reeling the moment a fish bites and winning a typical contest (ADR-208), each fish sold raw
/// or as the dish that pays most for it, with the bait that pays best or none (ADR-209 D9); rubbish is sold or salvaged.
/// <c>FishingTableTests</c> keeps the finer half-of-hunting limit.
/// </summary>
internal static class FishingRewardModel
{
    /// <summary>Seconds from a bite to the next cast.</summary>
    private const double SecondsBetweenCasts = 1d;

    private static readonly string[] s_homeGrown = ["wheat", "berries", "wild_mushroom"];

    public static double CastsPerHour(double waitSeconds, double contestSeconds) =>
        3600d / (waitSeconds + contestSeconds + SecondsBetweenCasts);

    /// <summary>The catches of fish an hour brings at most: in the deepest water, with the bait that shortens the wait most.</summary>
    public static double MostFishPerHour(FishingTable table, in FishingRod rod)
    {
        double rubbish = table.RubbishChance(WaterDepthTier.Abyss, in rod);
        float shortest = table.Baits.ToArray().Select(b => b.WaitMultiplier).Append(1f).Min();
        double wait = (rod.MinWaitSeconds + rod.MaxWaitSeconds) * 0.5d * shortest;
        return CastsPerHour(wait, (1d - rubbish) * table.TypicalFightSeconds) * (1d - rubbish);
    }

    public static IReadOnlyList<IncomeSourceRow> Measure(GameEconomy economy, SimulationResult run)
    {
        if (economy.Fishing is not { } table)
        {
            return [];
        }

        FishSpec[] fish = table.Fish.ToArray();
        double[] prices = [.. fish.Select(f => BestPrice(economy, fish, f.ItemId))];
        uint[] rubbishItems = table.Rubbish.ToArray();
        double rubbishValue = rubbishItems.Length == 0 ? 0d : rubbishItems.Average(id => BestPrice(economy, fish, id));
        (FishingBait Bait, double Cost)[] baits = [(FishingBait.None, 0d), .. table.Baits.ToArray().Select(b => (b, BaitCost(economy, b.ItemId)))];
        return [.. IncomeSourceRow.Bands(run).Select(b =>
        {
            FishingRod rod = BestRodForLevel(economy, table, b.MinLevel);
            string rodCode = economy.Items.TryGet(rod.ItemId, out ItemCatalogEntry? entry)
                ? entry.Code
                : rod.ItemId.ToString(CultureInfo.InvariantCulture);
            double perHour = baits.Max(b => GoldPerHour(table, fish, prices, rubbishValue, rod, b.Bait, b.Cost));
            return new IncomeSourceRow("fishing", b.MinLevel, b.MaxLevel, perHour, b.Hunting, Repeatable: true, $"{rodCode}, best water, hour and biome");
        })];
    }

    private static FishingRod BestRodForLevel(GameEconomy economy, FishingTable table, int minLevel)
    {
        FishingRod chosen = table.Rods[0];
        foreach (FishingRod rod in table.Rods)
        {
            if (economy.Items.TryGet(rod.ItemId, out ItemCatalogEntry? entry) && entry.RequiredLevel <= minLevel)
            {
                chosen = rod;
            }
        }

        return chosen;
    }

    private static double GoldPerHour(
        FishingTable table, FishSpec[] fish, double[] prices, double rubbishValue, in FishingRod rod, in FishingBait bait, double baitCost)
    {
        double pieces = rod.Sizes.With(in bait).MeanPieces(perfect: false);
        double wait = (rod.MinWaitSeconds + rod.MaxWaitSeconds) * 0.5d * bait.WaitMultiplier;
        double best = 0d;
        for (WaterDepthTier tier = WaterDepthTier.Shore; tier <= WaterDepthTier.Abyss; tier++)
        {
            double rubbish = table.RubbishChance(tier, in rod);
            double casts = CastsPerHour(wait, (1d - rubbish) * table.TypicalFightSeconds);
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
                            int share = FishingTable.BiteWeight(in fish[i], bait.RareBoost);
                            weight += share;
                            value += share * prices[i];
                        }
                    }

                    if (weight > 0d)
                    {
                        double perCast = ((1d - rubbish) * pieces * (value / weight)) + (rubbish * rubbishValue) - baitCost;
                        best = Math.Max(best, perCast * casts);
                    }
                }
            }
        }

        return best;
    }

    // The cheapest way to make one: the bought ingredients and the station fee, shared by what comes out.
    private static double BaitCost(GameEconomy economy, uint itemId) => economy.Recipes.All.ToArray()
        .Where(recipe => recipe.OutputCount > 0 && recipe.GetOutput(0).ItemId == itemId)
        .Min(recipe => (economy.Prices.GetCraftingFee(recipe) + recipe.Ingredients.ToArray()
            .Where(i => !economy.Items.TryGet(i.ItemId, out ItemCatalogEntry? item) || !s_homeGrown.Contains(item.Code))
            .Sum(i => (double)economy.Prices.GetListPrice(i.ItemId) * i.Quantity)) / recipe.GetOutput(0).Quantity);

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
