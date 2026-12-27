// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Trading;
using Carbon.Economy.Vendor;
using Carbon.Items.Crafting;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>
/// Crafting recipes whose ingredients can be bought from vendors or traders must never mint gold through trader buyback:
/// the output's maximum sell price stays strictly below the buyable ingredient list cost plus the crafting station fee.
/// </summary>
public sealed class RecipeArbitrageTests
{
    [Fact]
    public void Recipes_WithAllBuyableIngredients_NeverMintGoldThroughTraders()
    {
        TraderCatalog traders = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees, traders);

        int checkedCount = 0;
        foreach (CraftingRecipe recipe in ShippedConfig.Recipes.All)
        {
            if (recipe.Station == CraftingStation.Furnace)
            {
                continue;
            }

            long ingredientListCost = 0L;
            bool allBuyable = true;
            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                long buyPrice = prices.GetBuyPrice(ingredient.ItemId);
                if (buyPrice <= 0L)
                {
                    allBuyable = false;
                    break;
                }

                ingredientListCost += buyPrice * ingredient.Quantity;
            }

            if (!allBuyable)
            {
                continue;
            }

            long totalCost = ingredientListCost + prices.GetCraftingFee(recipe);
            long maxSell = prices.GetMaxSellPrice(recipe.Output.ItemId) * recipe.Output.Quantity;
            maxSell.Should().BeLessThan(totalCost, $"recipe {recipe.Id} ({recipe.Code}) must not create vendor-buy -> craft -> sell arbitrage");
            checkedCount++;
        }

        checkedCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Recipes_RecurringMaterialSinks_HaveNoBuyableArbitrage()
    {
        TraderCatalog traders = TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees, traders);

        int checkedSinks = 0;
        foreach (CraftingRecipe recipe in ShippedConfig.Recipes.All)
        {
            if (recipe.Id is < 261 or > 285)
            {
                continue;
            }

            long buyableIngredientListCost = 0L;
            bool hasAnyBuyable = false;
            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                long buyPrice = prices.GetBuyPrice(ingredient.ItemId);
                if (buyPrice > 0L)
                {
                    hasAnyBuyable = true;
                    buyableIngredientListCost += buyPrice * ingredient.Quantity;
                }
            }

            if (hasAnyBuyable)
            {
                long totalCost = buyableIngredientListCost + prices.GetCraftingFee(recipe);
                long maxSell = prices.GetMaxSellPrice(recipe.Output.ItemId) * recipe.Output.Quantity;
                maxSell.Should().BeLessThan(totalCost, $"sink recipe {recipe.Id} ({recipe.Code}) must not create buyable-ingredient arbitrage");
            }

            checkedSinks++;
        }

        checkedSinks.Should().BeGreaterThan(0);
    }
}
