// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>Where a missing ingredient of each row comes from.</summary>
internal sealed class IngredientSources
{
    private readonly (uint Item, ItemRules? Rules, int Language)[] _keys = new (uint, ItemRules?, int)[MaxIngredientRows];
    private readonly string[] _lines = new string[MaxIngredientRows];

    /// <summary>
    /// Gets what a missing ingredient's row says about where it comes from: its "Found" line, that a furnace smelts it, or
    /// nothing for one crafted here. What is made by hand says nothing, wherever else it drops. Built again only when the row's item, the tables or the language change.
    /// </summary>
    public string Of(SyncedItemCatalog items, int row, uint itemId)
    {
        ArgumentNullException.ThrowIfNull(items);
        if ((uint)row >= MaxIngredientRows)
        {
            return string.Empty;
        }

        (uint, ItemRules?, int) key = (itemId, items.Rules, GameText.Current.Version);
        if (_keys[row] != key)
        {
            _keys[row] = key;
            _lines[row] = DescribeSource(items.Rules, itemId);
        }

        return _lines[row];
    }

    private static string DescribeSource(ItemRules rules, uint itemId)
    {
        // What anyone makes by hand is not hunted for: a click shows its recipe.
        if (IsMadeByHand(rules, itemId))
        {
            return string.Empty;
        }

        string found = rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) ? ItemSources.Line(entry.Code) : string.Empty;
        if (found.Length > 0)
        {
            return found;
        }

        bool smelted = false;
        ReadOnlySpan<CraftingRecipe> recipes = rules.Recipes.All;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (recipes[i].Output.ItemId == itemId)
            {
                if (recipes[i].Station != CraftingStation.Furnace)
                {
                    return string.Empty;
                }

                smelted = true;
            }
        }

        return smelted ? GameText.Get("found.smelted") : string.Empty;
    }

    private static bool IsMadeByHand(ItemRules rules, uint itemId)
    {
        ReadOnlySpan<CraftingRecipe> recipes = rules.Recipes.All;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (recipes[i].Output.ItemId == itemId && recipes[i].Station == CraftingStation.None)
            {
                return true;
            }
        }

        return false;
    }
}
