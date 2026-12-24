// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Config;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;

namespace Carbon.Economy.Vendor;

/// <summary>
/// The one formula of the gold fee a craft costs (ADR-115 D3): the server charges it through <see cref="PriceBook"/> and the
/// client shows it from the synced documents.
/// </summary>
public static class CraftingFeeRule
{
    /// <summary>Gets the gold fee for crafting <paramref name="recipe"/> once.</summary>
    /// <param name="recipe">Recipe.</param>
    /// <param name="items">Item catalog the outputs are valued from.</param>
    /// <param name="fees">Fee tunables.</param>
    /// <returns>Flat station fee plus the value-proportional fee (stations only).</returns>
    public static long GetFee(CraftingRecipe recipe, ItemCatalog items, CraftingFeeConfig fees)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(fees);
        long flat = recipe.Station switch
        {
            CraftingStation.None => fees.None,
            CraftingStation.Workbench => fees.Workbench,
            CraftingStation.Forge => fees.Forge,
            CraftingStation.Stove => fees.Stove,
            CraftingStation.Alchemy => fees.Alchemy,
            CraftingStation.Furnace => 0, // a furnace burns fuel instead of gold (ADR-053)
            _ => 0
        };

        if (recipe.Station == CraftingStation.None)
        {
            return flat;
        }

        long proportional = GetOutputValue(recipe, items) * fees.OutputValueRateBps / 10_000;
        return (flat + proportional) * fees.RarityMultiplierPercent.For(GetRarestOutput(recipe, items)) / 100;
    }

    /// <summary>Gets the base value of every output of <paramref name="recipe"/>.</summary>
    /// <param name="recipe">Recipe.</param>
    /// <param name="items">Item catalog.</param>
    /// <returns>Sum of <c>basePrice × quantity</c>.</returns>
    public static long GetOutputValue(CraftingRecipe recipe, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(items);
        long total = 0;
        for (int i = 0; i < recipe.OutputCount; i++)
        {
            ItemSlot output = recipe.GetOutput(i);
            if (items.TryGet(output.ItemId, out ItemCatalogEntry? item))
            {
                total += item.BasePrice * output.Quantity;
            }
        }

        return total;
    }

    private static ItemRarity GetRarestOutput(CraftingRecipe recipe, ItemCatalog items)
    {
        ItemRarity rarest = ItemRarity.Common;
        for (int i = 0; i < recipe.OutputCount; i++)
        {
            if (items.TryGet(recipe.GetOutput(i).ItemId, out ItemCatalogEntry? item) && item.Rarity > rarest)
            {
                rarest = item.Rarity;
            }
        }

        return rarest;
    }
}
