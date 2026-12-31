// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>
/// The crafting window's name search. Folded names and the folded query are rebuilt only when the recipes, the language or
/// the query change, so matching every frame allocates nothing.
/// </summary>
internal sealed class RecipeSearch
{
    private string[] _names = [];
    private object? _recipes;
    private int _languageVersion = -1;
    private string _query = string.Empty;
    private string _folded = string.Empty;

    /// <summary>Takes the typed text. Returns whether the query changed.</summary>
    public bool SetQuery(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (string.Equals(query, _query, StringComparison.Ordinal))
        {
            return false;
        }

        _query = query;
        _folded = SearchFold.Fold(query.Trim());
        return true;
    }

    /// <summary>Returns whether the output name of recipe <paramref name="index"/> contains the query.</summary>
    /// <param name="items">Item tables.</param>
    /// <param name="index">Index into the recipe catalog.</param>
    public bool Matches(SyncedItemCatalog items, int index)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (_folded.Length == 0)
        {
            return true;
        }

        object recipes = items.Rules.Recipes;
        int languageVersion = GameText.Current.Version;
        if (!ReferenceEquals(recipes, _recipes) || languageVersion != _languageVersion)
        {
            _recipes = recipes;
            _languageVersion = languageVersion;
            ReadOnlySpan<CraftingRecipe> all = items.Rules.Recipes.All;
            _names = new string[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                _names[i] = SearchFold.Fold(items.GetDisplayName(all[i].Output.ItemId));
            }
        }

        return _names[index].Contains(_folded, StringComparison.Ordinal);
    }
}
