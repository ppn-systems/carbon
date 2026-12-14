// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Economy;
using Carbon.Items.Crafting;
using Carbon.Items.Smelting;

namespace Carbon.BalanceSim;

/// <summary>
/// Works out how the character gets a list of items from its <see cref="Stockpile"/>: units already held first, then
/// any <c>recipes.json</c> recipe (furnace smelts burn fuel, station crafts pay <see cref="Economy.Vendor.PriceBook.GetCraftingFee"/>),
/// then the generic vendor. A plan is a dry run; <see cref="CraftPlan"/> is committed only when the wallet covers it.
/// Crafting skill levels are assumed met (the average player levels them alongside combat).
/// </summary>
internal sealed class CraftPlanner
{
    private const int MaxDepth = 8;
    private readonly GameEconomy _economy;
    private readonly Dictionary<uint, List<CraftingRecipe>> _recipesByOutput = [];
    private readonly uint _fuelItemId;
    private readonly int _fuelSmeltsPerUnit;

    public CraftPlanner(GameEconomy economy)
    {
        _economy = economy;
        foreach (CraftingRecipe recipe in economy.Recipes.All)
        {
            if (!_recipesByOutput.TryGetValue(recipe.Output.ItemId, out List<CraftingRecipe>? list))
            {
                list = [];
                _recipesByOutput[recipe.Output.ItemId] = list;
            }

            list.Add(recipe);
        }

        // The furnace burns the cheapest vendor fuel per smelt (coal in the shipped config).
        double best = double.MaxValue;
        foreach (KeyValuePair<uint, ushort> fuel in economy.Recipes.Smelting.Fuels)
        {
            long price = economy.Prices.GetBuyPrice(fuel.Key);
            if (price > 0 && fuel.Value > 0 && (double)price / fuel.Value < best)
            {
                best = (double)price / fuel.Value;
                _fuelItemId = fuel.Key;
                _fuelSmeltsPerUnit = fuel.Value;
            }
        }
    }

    /// <summary>Gets whether any recipe makes <paramref name="itemId"/>.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns><see langword="true"/> when craftable.</returns>
    public bool IsCraftable(uint itemId) => _recipesByOutput.ContainsKey(itemId);

    /// <summary>Plans getting <paramref name="wants"/>.</summary>
    /// <param name="stock">Held materials.</param>
    /// <param name="wants">Items and quantities.</param>
    /// <param name="level">Character stage (consumable vendor bands).</param>
    /// <param name="plan">The plan when every item has a route.</param>
    /// <param name="allowVendorBuy">Whether missing materials may be bought from traders for gold.</param>
    /// <param name="scoreSource">Optional reachability scorer for choosing which missing ingredient to farm.</param>
    /// <returns><see langword="true"/> when every item can be had (gold aside).</returns>
    public bool TryPlan(
        Stockpile stock,
        IReadOnlyList<(uint ItemId, long Quantity)> wants,
        int level,
        out CraftPlan plan,
        bool allowVendorBuy = true,
        Func<uint, int>? scoreSource = null)
    {
        ArgumentNullException.ThrowIfNull(stock);
        ArgumentNullException.ThrowIfNull(wants);
        plan = new CraftPlan(stock);
        foreach ((uint itemId, long quantity) in wants)
        {
            if (!this.Acquire(plan, itemId, quantity, level, 0, [], allowVendorBuy, scoreSource))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Plans crafting <paramref name="additionalQuantity"/> new units of <paramref name="outputItemId"/> from its
    /// recipe ingredients without consuming already-held units of <paramref name="outputItemId"/> itself.
    /// </summary>
    public bool TryPlanCraft(
        Stockpile stock,
        uint outputItemId,
        long additionalQuantity,
        int level,
        out CraftPlan plan,
        bool allowVendorBuy = false,
        Func<uint, int>? scoreSource = null)
    {
        ArgumentNullException.ThrowIfNull(stock);
        plan = new CraftPlan(stock);
        if (!_recipesByOutput.TryGetValue(outputItemId, out List<CraftingRecipe>? recipes))
        {
            plan.Missing = outputItemId;
            return false;
        }

        uint bestMissing = 0U;
        int bestScore = int.MinValue;
        HashSet<uint> visiting = [outputItemId];
        IEnumerable<CraftingRecipe> ordered = recipes.Count > 1 ? SortByAvailableCover(plan, recipes) : recipes;
        foreach (CraftingRecipe recipe in ordered)
        {
            CraftPlan.Mark mark = plan.Save();
            if (this.TryCraft(plan, recipe, additionalQuantity, level, 0, visiting, allowVendorBuy, scoreSource))
            {
                plan.Produce(outputItemId, additionalQuantity);
                return true;
            }

            uint subMissing = plan.Missing;
            plan.Restore(mark);
            if (subMissing != 0U)
            {
                int score = scoreSource?.Invoke(subMissing) ?? 0;
                if (bestMissing == 0U || score > bestScore)
                {
                    bestMissing = subMissing;
                    bestScore = score;
                }
            }
        }

        plan.Missing = bestMissing != 0U ? bestMissing : outputItemId;
        return false;
    }

    private bool Acquire(
        CraftPlan plan,
        uint itemId,
        long quantity,
        int level,
        int depth,
        HashSet<uint> visiting,
        bool allowVendorBuy,
        Func<uint, int>? scoreSource)
    {
        long take = Math.Min(plan.Available(itemId), quantity);
        if (take > 0)
        {
            plan.Take(itemId, take);
            quantity -= take;
        }

        if (quantity <= 0)
        {
            return true;
        }

        uint bestRecipeMissing = 0U;
        int bestRecipeScore = int.MinValue;
        if (depth < MaxDepth && _recipesByOutput.TryGetValue(itemId, out List<CraftingRecipe>? recipes) && visiting.Add(itemId))
        {
            IEnumerable<CraftingRecipe> ordered = recipes.Count > 1
                ? SortByAvailableCover(plan, recipes)
                : recipes;
            foreach (CraftingRecipe recipe in ordered)
            {
                CraftPlan.Mark mark = plan.Save();
                if (this.TryCraft(plan, recipe, quantity, level, depth, visiting, allowVendorBuy, scoreSource))
                {
                    _ = visiting.Remove(itemId);
                    return true;
                }

                uint subMissing = plan.Missing;
                plan.Restore(mark);
                if (subMissing != 0U)
                {
                    int score = scoreSource?.Invoke(subMissing) ?? (recipe.UnlockLevel <= level ? 1 : 0);
                    if (bestRecipeMissing == 0U || score > bestRecipeScore)
                    {
                        bestRecipeMissing = subMissing;
                        bestRecipeScore = score;
                    }
                }
            }

            _ = visiting.Remove(itemId);
        }

        if (allowVendorBuy || itemId == _fuelItemId)
        {
            int priceStage = Math.Clamp(level, 1, _economy.Config.MaxLevel);
            long price = _economy.Prices.GetBuyPrice(itemId, priceStage);
            if (price > 0)
            {
                plan.Buy(itemId, quantity, price * quantity);
                return true;
            }
        }

        if (plan.Missing == 0U)
        {
            int directScore = scoreSource?.Invoke(itemId) ?? 0;
            plan.Missing = bestRecipeMissing != 0U && bestRecipeScore > directScore
                ? bestRecipeMissing
                : directScore >= 0 || bestRecipeMissing == 0U
                    ? itemId
                    : bestRecipeMissing;
        }

        return false;
    }

    private bool TryCraft(
        CraftPlan plan,
        CraftingRecipe recipe,
        long quantity,
        int level,
        int depth,
        HashSet<uint> visiting,
        bool allowVendorBuy,
        Func<uint, int>? scoreSource)
    {
        long crafts = (quantity + recipe.Output.Quantity - 1) / recipe.Output.Quantity;
        foreach (RecipeIngredient ingredient in recipe.Ingredients)
        {
            if (!this.Acquire(plan, ingredient.ItemId, ingredient.Quantity * crafts, level, depth + 1, visiting, allowVendorBuy, scoreSource))
            {
                return false;
            }
        }

        if (recipe.Station == CraftingStation.Furnace)
        {
            if (!_economy.Recipes.Smelting.TryGetByInput(recipe.Ingredients[0].ItemId, out SmeltingRecipe smelt))
            {
                return false;
            }

            plan.FurnaceSeconds += smelt.SmeltSeconds * crafts;
            long fuelUnits = _fuelSmeltsPerUnit <= 0 ? 0 : ((smelt.FuelSmelts * crafts) + _fuelSmeltsPerUnit - 1) / _fuelSmeltsPerUnit;
            if (fuelUnits > 0 && !this.Acquire(plan, _fuelItemId, fuelUnits, level, depth + 1, visiting, allowVendorBuy, scoreSource))
            {
                return false;
            }
        }
        else
        {
            plan.FeeGold += _economy.Prices.GetCraftingFee(recipe) * crafts;
        }

        plan.Produce(recipe.Output.ItemId, (crafts * recipe.Output.Quantity) - quantity);
        if (recipe.Byproducts is { } byproducts)
        {
            foreach (Items.Containers.ItemSlot extra in byproducts)
            {
                plan.Produce(extra.ItemId, extra.Quantity * crafts);
            }
        }

        plan.Crafts += crafts;
        return true;
    }

    private static List<CraftingRecipe> SortByAvailableCover(CraftPlan plan, List<CraftingRecipe> recipes)
    {
        List<CraftingRecipe> copy = [.. recipes];
        copy.Sort((a, b) => MinIngredientCover(plan, b).CompareTo(MinIngredientCover(plan, a)));
        return copy;
    }

    private static long MinIngredientCover(CraftPlan plan, CraftingRecipe recipe)
    {
        long min = long.MaxValue;
        foreach (RecipeIngredient ing in recipe.Ingredients)
        {
            long cover = ing.Quantity > 0 ? plan.Available(ing.ItemId) / ing.Quantity : long.MaxValue;
            if (cover < min)
            {
                min = cover;
            }
        }

        return min == long.MaxValue ? 0L : min;
    }
}

/// <summary>A dry-run acquisition: what it takes from the stockpile, buys, crafts and pays.</summary>
internal sealed class CraftPlan
{
    private readonly Stockpile _stock;
    private Dictionary<uint, long> _taken = [];
    private Dictionary<uint, long> _produced = [];
    private Dictionary<uint, long> _bought = [];

    public CraftPlan(Stockpile stock) => _stock = stock;

    /// <summary>Gets or sets the station fees.</summary>
    public long FeeGold { get; set; }

    /// <summary>Gets the vendor gold.</summary>
    public long VendorGold { get; private set; }

    /// <summary>Gets the total gold.</summary>
    public long Gold => this.FeeGold + this.VendorGold;

    /// <summary>Gets or sets the furnace seconds.</summary>
    public double FurnaceSeconds { get; set; }

    /// <summary>Gets or sets the number of crafts.</summary>
    public long Crafts { get; set; }

    /// <summary>Gets or sets the first material with no route (a drop the character does not have yet), or 0.</summary>
    public uint Missing { get; set; }

    /// <summary>Gets the units still free for this plan.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Units.</returns>
    public long Available(uint itemId) => _stock.Count(itemId) - _taken.GetValueOrDefault(itemId) + _produced.GetValueOrDefault(itemId);

    /// <summary>Takes units for the plan.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Units.</param>
    public void Take(uint itemId, long quantity) => _taken[itemId] = _taken.GetValueOrDefault(itemId) + quantity;

    /// <summary>Adds units produced beyond what was asked (they become available).</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Units.</param>
    public void Produce(uint itemId, long quantity)
    {
        if (quantity > 0)
        {
            _produced[itemId] = _produced.GetValueOrDefault(itemId) + quantity;
        }
    }

    /// <summary>Buys units from the vendor.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Units.</param>
    /// <param name="gold">Total price.</param>
    public void Buy(uint itemId, long quantity, long gold)
    {
        _bought[itemId] = _bought.GetValueOrDefault(itemId) + quantity;
        this.VendorGold += gold;
    }

    /// <summary>Gets whether committing this plan leaves at least <paramref name="floor"/> units of every consumed resource in the stockpile.</summary>
    public bool KeepsResourceFloor(Carbon.Items.Catalog.ItemCatalog items, long floor)
    {
        foreach ((uint id, long taken) in _taken)
        {
            if (taken <= 0 || !items.TryGet(id, out Carbon.Items.Definitions.ItemCatalogEntry? item) || item.Category != Carbon.Items.Definitions.ItemCategory.Resource)
            {
                continue;
            }

            long remaining = _stock.Count(id) - taken + _produced.GetValueOrDefault(id);
            if (remaining < floor)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Applies the plan to the stockpile (the caller has charged <see cref="Gold"/>).</summary>
    public void Commit()
    {
        // Produced units first stand in for taken ones of the same item, so a byproduct used later in the plan is
        // never counted as both obtained and consumed.
        foreach ((uint id, long produced) in _produced)
        {
            long taken = _taken.GetValueOrDefault(id);
            long netUse = Math.Min(produced, taken);
            _taken[id] = taken - netUse;
            _stock.Obtain(id, produced - netUse);
        }

        foreach ((uint id, long taken) in _taken)
        {
            if (taken > 0)
            {
                _stock.Consume(id, taken);
            }
        }
    }

    /// <summary>Saves the plan state before trying a recipe.</summary>
    /// <returns>The saved state.</returns>
    public Mark Save() => new(new(_taken), new(_produced), new(_bought), this.FeeGold, this.VendorGold, this.FurnaceSeconds, this.Crafts, this.Missing);

    /// <summary>Restores a saved state.</summary>
    /// <param name="mark">State from <see cref="Save"/>.</param>
    public void Restore(Mark mark)
    {
        ArgumentNullException.ThrowIfNull(mark);
        _taken = mark.Taken;
        _produced = mark.Produced;
        _bought = mark.Bought;
        this.FeeGold = mark.FeeGold;
        this.VendorGold = mark.VendorGold;
        this.FurnaceSeconds = mark.FurnaceSeconds;
        this.Crafts = mark.Crafts;
        this.Missing = mark.Missing;
    }

    /// <summary>Saved plan state.</summary>
    /// <param name="Taken">Taken units.</param>
    /// <param name="Produced">Produced units.</param>
    /// <param name="Bought">Bought units.</param>
    /// <param name="FeeGold">Fees.</param>
    /// <param name="VendorGold">Vendor gold.</param>
    /// <param name="FurnaceSeconds">Furnace seconds.</param>
    /// <param name="Crafts">Crafts.</param>
    /// <param name="Missing">First missing material id.</param>
    internal sealed record Mark(
        Dictionary<uint, long> Taken,
        Dictionary<uint, long> Produced,
        Dictionary<uint, long> Bought,
        long FeeGold,
        long VendorGold,
        double FurnaceSeconds,
        long Crafts,
        uint Missing);
}
