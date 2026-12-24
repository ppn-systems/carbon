// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Config;
using Carbon.Economy.Trading;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;

namespace Carbon.Economy.Vendor;

/// <summary>
/// Integer price rules derived from item base prices and <see cref="EconomyConfig"/>: vendor buy/sell spread,
/// and crafting station fees (the gold sinks; the repair fee is in <c>repair.json</c>, ADR-028).
/// </summary>
public sealed class PriceBook
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PriceBook"/> class.
    /// </summary>
    /// <param name="items">Item catalog.</param>
    /// <param name="config">Economy tunables.</param>
    /// <param name="traders">Optional trader catalog used to compute maximum specialized buyback prices.</param>
    public PriceBook(ItemCatalog items, EconomyConfig config, TraderCatalog? traders = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(config);
        this.Items = items;
        this.Config = config;
        this.Traders = traders;
    }

    /// <summary>Gets the item catalog.</summary>
    public ItemCatalog Items { get; }

    /// <summary>Gets the economy tunables.</summary>
    public EconomyConfig Config { get; }

    /// <summary>Gets the optional trader catalog used for maximum buyback pricing.</summary>
    public TraderCatalog? Traders { get; }

    /// <summary>
    /// Gets the unit price a vendor charges, or <c>-1</c> when vendors do not sell the item.
    /// </summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="buyerLevel">Buyer level; consumables are priced by <c>vendor.consumablePriceBands</c> (0 = base price).</param>
    /// <returns>Unit buy price.</returns>
    public long GetBuyPrice(uint itemId, int buyerLevel = 0) =>
        this.Items.TryGet(itemId, out ItemCatalogEntry? item) && item.VendorBuyable ? this.GetListPrice(itemId, buyerLevel) : -1;

    /// <summary>
    /// Gets the list price of an item whether or not the generic vendor sells it: base price × buy markup, consumables
    /// by the buyer's level band. Traders (ADR-025) price their stock from it. <c>-1</c> for unknown items.
    /// </summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="buyerLevel">Buyer level (0 = base band).</param>
    /// <returns>Unit list price.</returns>
    public long GetListPrice(uint itemId, int buyerLevel = 0)
    {
        if (!this.Items.TryGet(itemId, out ItemCatalogEntry? item))
        {
            return -1;
        }

        long percent = this.Config.Vendor.BuyMarkupPercent;
        if (item.Category == ItemCategory.Consumable)
        {
            percent = percent * this.Config.GetConsumablePricePercent(buyerLevel) / 100;
        }

        long price = CeilDiv(item.BasePrice * percent, 100);
        return item.BasePrice > 0 ? Math.Max(1, price) : 0;
    }

    /// <summary>
    /// Gets the unit price a vendor or trader pays (always below the buy price), or <c>0</c> for unknown items
    /// or items the specified trader does not buy back.
    /// </summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="trader">Optional trader profile enforcing buyback specialization and ratio.</param>
    /// <returns>Unit sell price.</returns>
    public long GetSellPrice(uint itemId, TraderProfile? trader = null)
    {
        if (!this.Items.TryGet(itemId, out ItemCatalogEntry? item))
        {
            return 0;
        }

        if (trader is not null && !trader.AcceptsItem(item))
        {
            return 0;
        }

        int ratio = trader?.BuyRatioPercent ?? this.Config.Vendor.SellRatioPercent;
        return item.BasePrice * ratio / 100;
    }

    /// <summary>
    /// Gets the highest unit buyback price across the baseline vendor ratio and all loaded trader profiles,
    /// or <c>0</c> for unknown items.
    /// </summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Maximum unit sell price.</returns>
    public long GetMaxSellPrice(uint itemId)
    {
        if (!this.Items.TryGet(itemId, out ItemCatalogEntry? item))
        {
            return 0;
        }

        long max = item.BasePrice * this.Config.Vendor.SellRatioPercent / 100;
        if (this.Traders is not null)
        {
            foreach (TraderProfile profile in this.Traders.Profiles)
            {
                if (profile.AcceptsItem(item))
                {
                    long price = item.BasePrice * profile.BuyRatioPercent / 100;
                    if (price > max)
                    {
                        max = price;
                    }
                }
            }
        }

        return max;
    }

    /// <summary>
    /// Gets the base value of every output of <paramref name="recipe"/>.
    /// </summary>
    /// <param name="recipe">Recipe.</param>
    /// <returns>Sum of <c>basePrice × quantity</c>.</returns>
    public long GetOutputValue(CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        long total = 0;
        for (int i = 0; i < recipe.OutputCount; i++)
        {
            ItemSlot output = recipe.GetOutput(i);
            if (this.Items.TryGet(output.ItemId, out ItemCatalogEntry? item))
            {
                total += item.BasePrice * output.Quantity;
            }
        }

        return total;
    }

    /// <summary>
    /// Gets the base value of every ingredient of <paramref name="recipe"/>.
    /// </summary>
    /// <param name="recipe">Recipe.</param>
    /// <returns>Sum of <c>basePrice × quantity</c>.</returns>
    internal long GetIngredientValue(CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        long total = 0;
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i];
            if (this.Items.TryGet(ingredient.ItemId, out ItemCatalogEntry? item))
            {
                total += item.BasePrice * ingredient.Quantity;
            }
        }

        return total;
    }

    /// <summary>
    /// Gets the gold fee charged for crafting <paramref name="recipe"/> at its station.
    /// </summary>
    /// <param name="recipe">Recipe.</param>
    /// <returns>Flat station fee plus the value-proportional fee (stations only).</returns>
    public long GetCraftingFee(CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        CraftingFeeConfig fees = this.Config.CraftingFees;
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

        long proportional = this.GetOutputValue(recipe) * fees.OutputValueRateBps / 10_000;
        return (flat + proportional) * fees.RarityMultiplierPercent.For(this.GetRarestOutput(recipe)) / 100;
    }

    private ItemRarity GetRarestOutput(CraftingRecipe recipe)
    {
        ItemRarity rarest = ItemRarity.Common;
        for (int i = 0; i < recipe.OutputCount; i++)
        {
            if (this.Items.TryGet(recipe.GetOutput(i).ItemId, out ItemCatalogEntry? item) && item.Rarity > rarest)
            {
                rarest = item.Rarity;
            }
        }

        return rarest;
    }

    private static long CeilDiv(long value, long divisor) => (value + divisor - 1) / divisor;
}
