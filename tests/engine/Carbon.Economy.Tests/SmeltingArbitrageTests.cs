// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Economy.Trading;
using Carbon.Economy.Vendor;
using Carbon.Items.Definitions;
using Carbon.Items.Smelting;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>
/// Smelting must not mint gold through traders (ADR-053): buying ore (and fuel) at the cheapest stock price a trader can
/// roll, smelting 1 ore into 1 ingot, and selling the ingot to the trader that pays most for it always loses gold.
/// </summary>
public sealed class SmeltingArbitrageTests
{
    [Fact]
    public void Smelting_BuyOreSmeltSellIngot_NeverMintsGold()
    {
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy);
        TraderCatalog traders = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);
        SmeltingTable table = ShippedConfig.Recipes.Smelting;

        // Cheapest gold that buys one smelt of fuel from a trader.
        double fuelPerSmelt = double.MaxValue;
        foreach (KeyValuePair<uint, ushort> fuel in table.Fuels)
        {
            if (CheapestStockPrice(traders, prices, fuel.Key) is double unit)
            {
                fuelPerSmelt = Math.Min(fuelPerSmelt, unit / fuel.Value);
            }
        }

        fuelPerSmelt.Should().BeLessThan(double.MaxValue, "some fuel is sold by a trader");
        int checkedRecipes = 0;
        foreach (SmeltingRecipe recipe in table.Recipes)
        {
            if (CheapestStockPrice(traders, prices, recipe.InputItemId) is not double input)
            {
                continue;
            }

            double flux = recipe.FluxItemId == 0 ? 0d : CheapestStockPrice(traders, prices, recipe.FluxItemId) ?? 0d;
            double cost = (input * recipe.InputQty) + (fuelPerSmelt * recipe.FuelSmelts) + (flux * recipe.FluxQty);
            double resale = BestSellPrice(traders, prices, recipe.OutputItemId) * recipe.OutputQty;
            resale.Should().BeLessThan(cost, $"buying the input of furnace recipe {recipe.RecipeId} and selling the ingot must lose gold");
            checkedRecipes++;
        }

        checkedRecipes.Should().BeGreaterThan(0, "the ore broker stocks smeltable ore");
    }

    [Fact]
    public void Smelting_Ingot_NeverSellsForLessThanItsOre()
    {
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy);
        TraderCatalog traders = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);
        foreach (SmeltingRecipe recipe in ShippedConfig.Recipes.Smelting.Recipes)
        {
            (BestSellPrice(traders, prices, recipe.OutputItemId) * recipe.OutputQty).Should().BeGreaterThanOrEqualTo(
                BestSellPrice(traders, prices, recipe.InputItemId) * recipe.InputQty,
                $"smelting (furnace recipe {recipe.RecipeId}) must never lower what the stack sells for");
        }
    }

    [Fact]
    public void Smelting_IngotBasePrice_CoversOreAndFuel()
    {
        SmeltingTable table = ShippedConfig.Recipes.Smelting;

        // The dearest fuel unit at base price (a plank: 2g for 1 unit).
        double fuelUnit = 0d;
        foreach (KeyValuePair<uint, ushort> fuel in table.Fuels)
        {
            fuelUnit = Math.Max(fuelUnit, (double)Base(fuel.Key) / fuel.Value);
        }

        foreach (SmeltingRecipe recipe in table.Recipes)
        {
            double inputs = (Base(recipe.InputItemId) * recipe.InputQty) + (fuelUnit * recipe.FuelSmelts) + (Base(recipe.FluxItemId) * recipe.FluxQty);
            ((double)Base(recipe.OutputItemId) * recipe.OutputQty).Should().BeGreaterThanOrEqualTo(
                inputs,
                $"furnace recipe {recipe.RecipeId}: the ingot is worth at least its ore and the fuel it burns");
        }
    }

    [Fact]
    public void SmeltingTable_EveryOre_SmeltsOneToOne()
    {
        foreach (SmeltingRecipe recipe in ShippedConfig.Recipes.Smelting.Recipes)
        {
            recipe.InputQty.Should().Be(1, $"furnace recipe {recipe.RecipeId} smelts 1 input into 1 output");
            recipe.OutputQty.Should().Be(1);
        }
    }

    private static long Base(uint itemId) => itemId != 0 && ShippedConfig.Items.TryGet(itemId, out ItemCatalogEntry? item) ? item.BasePrice : 0L;

    // The lowest unit price any trader can roll for its stock of the item: list × (100 − variance) %.
    private static double? CheapestStockPrice(TraderCatalog traders, PriceBook prices, uint itemId)
    {
        double? best = null;
        foreach (TraderProfile profile in traders.Profiles)
        {
            foreach (TraderStockEntry entry in profile.Entries)
            {
                if (entry.ItemId == itemId)
                {
                    double unit = prices.GetListPrice(itemId) * (100 - profile.PriceVariancePercent) / 100d;
                    best = best is double b ? Math.Min(b, unit) : unit;
                }
            }
        }

        return best;
    }

    private static long BestSellPrice(TraderCatalog traders, PriceBook prices, uint itemId)
    {
        long best = prices.GetSellPrice(itemId);
        foreach (TraderProfile profile in traders.Profiles)
        {
            best = Math.Max(best, prices.GetSellPrice(itemId, profile));
        }

        return best;
    }
}
