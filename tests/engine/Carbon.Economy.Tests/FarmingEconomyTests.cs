// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json;
using Carbon.Contracts.Maps.Farming;
using Carbon.Economy.Trading;
using Carbon.Economy.Vendor;
using Carbon.Items.Crafting;
using Carbon.Items.Serialization;
using Carbon.Maps.Farming;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>What the farm may earn (ADR-103 D7), worked out from the shipped config.</summary>
public sealed class FarmingEconomyTests
{
    private const int ReferenceLevel = 10;
    private const double MaxShareOfHunting = 0.4;

    [Fact]
    public void SixtyFourPlots_PlantedRoundTheClock_EarnAtMostFortyPercentOfHunting()
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        FarmingRules farming = FarmingRules.LoadFromJson(ShippedConfig.Read("farming.json"));
        FarmingOddsDocument odds = FarmingRules.LoadOdds(ShippedConfig.Read("farming_odds.json"));
        TraderCatalog traders = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees, traders);

        // Hours of one plot behind one unit of each crop, with the average harvest.
        Dictionary<string, double> plotHours = new(StringComparer.Ordinal);
        double meanYield = (odds.ProduceMin + odds.ProduceMax) / 2.0;
        double best = 0;
        foreach (CropKind kind in Enum.GetValues<CropKind>())
        {
            if (!farming.TryGet(kind, out CropDocument crop))
            {
                continue;
            }

            plotHours[crop.Produce] = crop.GrowMinutes / 60.0 / meanYield;
            best = Math.Max(best, prices.GetMaxSellPrice(Id(crop.Produce)) / plotHours[crop.Produce]);
        }

        RecipeCatalogDocument recipes = JsonSerializer.Deserialize(ShippedConfig.Read("recipes.json"), ItemsJsonContext.Default.RecipeCatalogDocument)!;
        foreach (RecipeDefinition recipe in recipes.Recipes)
        {
            // Bread and the dishes of ADR-103: older recipes that only season with wheat earn from what was hunted or fished.
            if (recipe.Code != "bread" && recipe.Id is < 207 or > 213)
            {
                continue;
            }

            double hours = 0;
            long value = 0;
            foreach (RecipeItemAmount input in recipe.Ingredients)
            {
                if (plotHours.TryGetValue(input.Item, out double each))
                {
                    hours += each * input.Qty;
                }
                else
                {
                    value -= prices.GetMaxSellPrice(Id(input.Item)) * input.Qty;
                }
            }

            foreach (RecipeItemAmount output in recipe.Outputs)
            {
                value += prices.GetMaxSellPrice(Id(output.Item)) * output.Qty;
            }

            if (hours > 0)
            {
                best = Math.Max(best, value / hours);
            }
        }

        double farmGoldPerHour = best * farming.PlotLimit;
        farmGoldPerHour.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(MaxShareOfHunting * economy.HunterIncome.GoldPerHour(ReferenceLevel, ReferenceLevel));
    }

    private static uint Id(string code) => ShippedConfig.Items.ResolveId(code);
}
