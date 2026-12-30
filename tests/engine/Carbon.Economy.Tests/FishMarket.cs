// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Economy.Fishing;
using Carbon.Economy.Trading;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;

namespace Carbon.Economy.Tests;

/// <summary>
/// What a fisher can earn from the shipped config: each fish sold raw to whoever pays most, or cooked by any recipe that
/// takes a fish and sold as the dish, less the station fee. Rubbish is worth its sale or what it is salvaged into, and the
/// bait a bite uses is paid for (ADR-209 D9). Plants a player can grow or pick are free; the rest is bought.
/// </summary>
internal sealed class FishMarket
{
    private static readonly string[] s_homeGrown = ["wheat", "berries", "wild_mushroom"];

    private readonly uint[] _catches;
    private readonly double[] _raw;
    private readonly (double[] Uses, double Gold)[] _recipes;
    private readonly (FishingBait Bait, double Cost)[] _baits;

    private FishMarket(uint[] catches, double[] raw, (double[] Uses, double Gold)[] recipes, (FishingBait Bait, double Cost)[] baits)
    {
        _catches = catches;
        _raw = raw;
        _recipes = recipes;
        _baits = baits;
    }

    /// <summary>What an hour in one water lands, and what its bait costs.</summary>
    public readonly record struct Water(double[] Catches, double BaitCost);

    private static bool IsHomeGrown(uint itemId) =>
        ShippedConfig.Items.TryGet(itemId, out ItemCatalogEntry? item) && s_homeGrown.Contains(item.Code);

    public static FishMarket Load(FishingTable table)
    {
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees);
        GameEconomy economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));
        long Sale(uint itemId) => economy.Traders!.Profiles.Aggregate(
            prices.GetSellPrice(itemId), (best, trader) => Math.Max(best, prices.GetSellPrice(itemId, trader)));
        double Bought(CraftingRecipe recipe) => prices.GetCraftingFee(recipe) + recipe.Ingredients.ToArray()
            .Where(i => !IsHomeGrown(i.ItemId))
            .Sum(i => (double)prices.GetListPrice(i.ItemId) * i.Quantity);
        double Output(CraftingRecipe recipe) => Enumerable.Range(0, recipe.OutputCount)
            .Select(recipe.GetOutput)
            .Sum(o => (double)Sale(o.ItemId) * o.Quantity);

        uint[] fish = [.. table.Fish.ToArray().Select(f => f.ItemId)];
        uint[] rubbish = table.Rubbish.ToArray();
        uint[] catches = [.. fish, .. rubbish];
        double[] raw = [.. catches.Select(id => (double)Sale(id))];
        List<(double[] Uses, double Gold)> recipes = [];
        foreach (CraftingRecipe recipe in ShippedConfig.Recipes.All)
        {
            double[] uses = new double[catches.Length];
            double gold = -prices.GetCraftingFee(recipe);
            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                int index = Array.IndexOf(catches, ingredient.ItemId);
                if (index >= 0)
                {
                    uses[index] += ingredient.Quantity;
                }
                else if (!IsHomeGrown(ingredient.ItemId))
                {
                    gold -= prices.GetListPrice(ingredient.ItemId) * ingredient.Quantity;
                }
            }

            if (uses.All(u => u <= 0))
            {
                continue;
            }

            gold += Output(recipe);

            // Salvaging rubbish is not cooking: it is part of what the rubbish is worth.
            int salvaged = Array.FindIndex(uses, fish.Length, u => u > 0);
            if (salvaged >= 0)
            {
                raw[salvaged] = Math.Max(raw[salvaged], gold / uses[salvaged]);
                continue;
            }

            recipes.Add((uses, gold));
        }

        List<(FishingBait Bait, double Cost)> baits = [(FishingBait.None, 0)];
        foreach (FishingBait bait in table.Baits)
        {
            double cost = ShippedConfig.Recipes.All.ToArray()
                .Where(r => Enumerable.Range(0, r.OutputCount).Any(o => r.GetOutput(o).ItemId == bait.ItemId))
                .Min(r => Bought(r) / r.GetOutput(0).Quantity);
            baits.Add((bait, cost));
        }

        return new FishMarket(catches, raw, [.. recipes], [.. baits]);
    }

    /// <summary>
    /// The distinct hours this rod can have, over every water, hour and biome and each bait, reeling at once, each contest
    /// taking <paramref name="contestSeconds"/>. Rubbish has no contest.
    /// </summary>
    public Water[] CatchesPerHour(FishingTable table, FishingRod rod, double contestSeconds, bool perfect, bool withBait)
    {
        double meanWait = (rod.MinWaitSeconds + rod.MaxWaitSeconds) / 2.0;
        Dictionary<string, Water> waters = new(StringComparer.Ordinal);
        foreach ((FishingBait bait, double cost) in withBait ? _baits : _baits[..1])
        {
            double pieces = rod.Sizes.With(in bait).MeanPieces(perfect);
            for (WaterDepthTier tier = WaterDepthTier.Shore; tier <= WaterDepthTier.Abyss; tier++)
            {
                double rubbish = table.RubbishChance(tier, in rod);
                double casts = 3600.0 / ((meanWait * bait.WaitMultiplier) + ((1 - rubbish) * contestSeconds));
                for (int hour = 0; hour < 24; hour++)
                {
                    foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
                    {
                        double[] mix = new double[_catches.Length];
                        double weight = 0;
                        for (int i = 0; i < table.Fish.Length; i++)
                        {
                            FishSpec fish = table.Fish[i];
                            if (fish.Bites(tier, hour, biome, rod.Rank))
                            {
                                mix[i] = FishingTable.BiteWeight(in fish, bait.RareBoost);
                                weight += mix[i];
                            }
                        }

                        double[] perHour = [.. mix.Select(w => casts * (1 - rubbish) * pieces * w / weight)];
                        for (int i = table.Fish.Length; i < perHour.Length; i++)
                        {
                            perHour[i] = casts * rubbish / table.Rubbish.Length;
                        }

                        Water water = new(perHour, casts * cost);
                        _ = waters.TryAdd($"{water.BaitCost};{string.Join(';', perHour)}", water);
                    }
                }
            }
        }

        return [.. waters.Values];
    }

    public double RawValue(Water water) => water.Catches.Zip(_raw, (count, price) => count * price).Sum() - water.BaitCost;

    /// <summary>
    /// The most gold an hour can bring: a linear program over how the hour is shared between <paramref name="waters"/>,
    /// how many catches of each kind are sold raw and how often each recipe is cooked.
    /// </summary>
    public double BestGoldPerHour(Water[] waters)
    {
        // Rows: one per catch (sold + cooked - caught <= 0), then the hour (shares <= 1).
        int rows = _catches.Length + 1;
        List<(double[] Column, double Gold)> columns = [];
        for (int i = 0; i < _catches.Length; i++)
        {
            double[] sold = new double[rows];
            sold[i] = 1;
            columns.Add((sold, _raw[i]));
        }

        foreach ((double[] uses, double gold) in _recipes)
        {
            columns.Add(([.. uses, 0], gold));
        }

        foreach (Water water in waters)
        {
            columns.Add(([.. water.Catches.Select(c => -c), 1], -water.BaitCost));
        }

        double[] limits = new double[rows];
        limits[^1] = 1;
        return Maximize(columns, limits);
    }

    // Tableau simplex for "maximize gold, rows <= limits, all amounts >= 0" with limits >= 0. Bland's rule cannot cycle.
    private static double Maximize(List<(double[] Column, double Gold)> columns, double[] limits)
    {
        const double Epsilon = 1e-9;
        int rows = limits.Length;
        int width = columns.Count + rows;
        double[][] table = new double[rows + 1][];
        for (int r = 0; r <= rows; r++)
        {
            table[r] = new double[width + 1];
        }

        for (int c = 0; c < columns.Count; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                table[r][c] = columns[c].Column[r];
            }

            table[rows][c] = -columns[c].Gold;
        }

        int[] basis = new int[rows];
        for (int r = 0; r < rows; r++)
        {
            basis[r] = columns.Count + r;
            table[r][basis[r]] = 1;
            table[r][width] = limits[r];
        }

        while (true)
        {
            int entering = Array.FindIndex(table[rows], 0, width, v => v < -Epsilon);
            if (entering < 0)
            {
                return table[rows][width];
            }

            int leaving = -1;
            double tightest = double.PositiveInfinity;
            for (int r = 0; r < rows; r++)
            {
                if (table[r][entering] > Epsilon)
                {
                    double ratio = table[r][width] / table[r][entering];
                    if (ratio < tightest - Epsilon || (ratio <= tightest + Epsilon && leaving >= 0 && basis[r] < basis[leaving]))
                    {
                        tightest = ratio;
                        leaving = r;
                    }
                }
            }

            if (leaving < 0)
            {
                return double.PositiveInfinity;
            }

            double pivot = table[leaving][entering];
            table[leaving] = [.. table[leaving].Select(v => v / pivot)];
            for (int r = 0; r <= rows; r++)
            {
                double factor = table[r][entering];
                if (r != leaving && Math.Abs(factor) > Epsilon)
                {
                    table[r] = [.. table[r].Zip(table[leaving], (value, unit) => value - (factor * unit))];
                }
            }

            basis[leaving] = entering;
        }
    }
}
