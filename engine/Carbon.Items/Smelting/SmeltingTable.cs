// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;

namespace Carbon.Items.Smelting;

/// <summary>
/// The furnace rules compiled from <c>recipes.json</c> (ADR-053): every <see cref="CraftingStation.Furnace"/> recipe keyed
/// by its input item, and the fuel value of every fuel item. Lookups are allocation-free.
/// </summary>
public sealed class SmeltingTable
{
    private readonly FrozenDictionary<uint, SmeltingRecipe> _byInput;
    private readonly FrozenDictionary<uint, ushort> _fuelSmelts;
    private readonly SmeltingRecipe[] _recipes;

    private SmeltingTable(SmeltingRecipe[] recipes, FrozenDictionary<uint, SmeltingRecipe> byInput, FrozenDictionary<uint, ushort> fuelSmelts)
    {
        _recipes = recipes;
        _byInput = byInput;
        _fuelSmelts = fuelSmelts;
    }

    /// <summary>Gets an empty table (no furnace recipes, no fuels).</summary>
    public static SmeltingTable Empty { get; } = new([], FrozenDictionary<uint, SmeltingRecipe>.Empty, FrozenDictionary<uint, ushort>.Empty);

    /// <summary>Gets every furnace recipe in file order.</summary>
    public ReadOnlySpan<SmeltingRecipe> Recipes => _recipes;

    /// <summary>Gets every fuel item id and its smelts.</summary>
    public IReadOnlyDictionary<uint, ushort> Fuels => _fuelSmelts;

    /// <summary>Compiles the furnace recipes and fuels; throws <see cref="InvalidDataException"/> on bad data.</summary>
    /// <param name="definitions">Every recipe of <c>recipes.json</c> (non-furnace ones are skipped).</param>
    /// <param name="fuels">The fuel table.</param>
    /// <param name="items">Item catalog the codes resolve against.</param>
    /// <returns>The table.</returns>
    public static SmeltingTable Compile(IReadOnlyList<RecipeDefinition> definitions, IReadOnlyList<FuelDefinition> fuels, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(fuels);
        ArgumentNullException.ThrowIfNull(items);

        List<SmeltingRecipe> recipes = [];
        Dictionary<uint, SmeltingRecipe> byInput = [];
        for (int i = 0; i < definitions.Count; i++)
        {
            RecipeDefinition d = definitions[i];
            if (d.Station != CraftingStation.Furnace)
            {
                if (d.SmeltSeconds != 0f || d.Flux is not null)
                {
                    throw new InvalidDataException($"Recipe '{d.Code}' sets smeltSeconds/flux but is not a furnace recipe.");
                }

                continue;
            }

            if (d.Ingredients.Count != 1 || d.Outputs.Count != 1)
            {
                throw new InvalidDataException($"Furnace recipe '{d.Code}' needs exactly one ingredient and one output (one input slot, one output slot).");
            }

            if (d.SmeltSeconds <= 0f || d.FuelSmelts <= 0 || d.FuelSmelts > ushort.MaxValue)
            {
                throw new InvalidDataException($"Furnace recipe '{d.Code}' needs smeltSeconds > 0 and fuelSmelts > 0.");
            }

            ushort fluxId = 0;
            ushort fluxQty = 0;
            if (d.Flux is not null)
            {
                fluxId = Resolve(items, d.Code, d.Flux.Item);
                fluxQty = Quantity(d.Code, d.Flux.Qty);
            }

            ushort outputId = Resolve(items, d.Code, d.Outputs[0].Item);
            ushort outputQty = Quantity(d.Code, d.Outputs[0].Qty);
            ushort outputStack = items.TryGet(outputId, out ItemCatalogEntry? output) ? (ushort)Math.Clamp(output.MaxStack, 1, ushort.MaxValue) : (ushort)1;
            if (outputQty > outputStack)
            {
                throw new InvalidDataException($"Furnace recipe '{d.Code}' makes more than one stack per smelt.");
            }

            SmeltingRecipe recipe = new(
                d.Id,
                Resolve(items, d.Code, d.Ingredients[0].Item),
                Quantity(d.Code, d.Ingredients[0].Qty),
                outputId,
                outputQty,
                d.SmeltSeconds,
                (ushort)d.FuelSmelts,
                fluxId,
                fluxQty,
                outputStack);
            if (!byInput.TryAdd(recipe.InputItemId, recipe))
            {
                throw new InvalidDataException($"Furnace recipe '{d.Code}' smelts the same input as another furnace recipe.");
            }

            recipes.Add(recipe);
        }

        Dictionary<uint, ushort> fuelSmelts = [];
        for (int i = 0; i < fuels.Count; i++)
        {
            FuelDefinition f = fuels[i];
            if (f.Smelts <= 0 || f.Smelts > ushort.MaxValue)
            {
                throw new InvalidDataException($"Fuel '{f.Item}' needs smelts > 0.");
            }

            if (!fuelSmelts.TryAdd(Resolve(items, "fuels", f.Item), (ushort)f.Smelts))
            {
                throw new InvalidDataException($"Fuel '{f.Item}' is listed twice.");
            }
        }

        return new SmeltingTable([.. recipes], byInput.ToFrozenDictionary(), fuelSmelts.ToFrozenDictionary());
    }

    /// <summary>Gets the furnace recipe that smelts <paramref name="inputItemId"/>.</summary>
    /// <param name="inputItemId">The input item id.</param>
    /// <param name="recipe">The recipe.</param>
    /// <returns><see langword="true"/> when the item can be smelted.</returns>
    public bool TryGetByInput(uint inputItemId, out SmeltingRecipe recipe) => _byInput.TryGetValue(inputItemId, out recipe);

    /// <summary>Gets how many smelts one unit of <paramref name="itemId"/> burns for (0 when it is no fuel).</summary>
    /// <param name="itemId">The item id.</param>
    /// <returns>The smelts.</returns>
    public ushort FuelSmeltsOf(uint itemId) => _fuelSmelts.TryGetValue(itemId, out ushort smelts) ? smelts : (ushort)0;

    /// <summary>Gets whether <paramref name="itemId"/> may go in the fuel slot: a fuel or a recipe's flux.</summary>
    /// <param name="itemId">The item id.</param>
    /// <returns><see langword="true"/> for fuels and fluxes.</returns>
    public bool AcceptsAsFuel(uint itemId)
    {
        if (_fuelSmelts.ContainsKey(itemId))
        {
            return true;
        }

        for (int i = 0; i < _recipes.Length; i++)
        {
            if (_recipes[i].FluxItemId == itemId)
            {
                return true;
            }
        }

        return false;
    }

    private static ushort Resolve(ItemCatalog items, string recipeCode, string itemCode) =>
        items.TryGetByCode(itemCode, out ItemCatalogEntry? item) && item.Id <= ushort.MaxValue
            ? (ushort)item.Id
            : throw new InvalidDataException($"Furnace recipe '{recipeCode}' references unknown item '{itemCode}'.");

    private static ushort Quantity(string recipeCode, int qty) =>
        qty is > 0 and <= ushort.MaxValue ? (ushort)qty : throw new InvalidDataException($"Furnace recipe '{recipeCode}' has an out-of-range quantity.");
}
