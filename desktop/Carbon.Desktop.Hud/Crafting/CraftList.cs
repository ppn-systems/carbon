// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The recipes the list shows, in the order they were given when the window opened or a filter changed: what can be made
/// stands first and nothing moves afterwards, so a row never changes under the pointer.
/// </summary>
internal sealed class CraftList
{
    private readonly List<(int Rank, int Recipe)> _rows = new(256);
    private (object? Recipes, int Language, int Tab, CraftingStation? Station, bool ReadyOnly, string Query) _key;
    private bool _stale = true;

    /// <summary>Gets the part of the list that shows.</summary>
    public ScrollRange Range { get; } = new();

    /// <summary>Gets how many recipes pass the filters.</summary>
    public int Count => _rows.Count;

    /// <summary>Gets the table index of the recipe at <paramref name="row"/>.</summary>
    public int this[int row] => _rows[row].Recipe;

    /// <summary>Asks for a new order, from the top: the window opened.</summary>
    public void Invalidate() => _stale = true;

    /// <summary>
    /// Builds the list again when a filter, the tables or the language changed since it was built.
    /// </summary>
    /// <param name="key">What the rows depend on.</param>
    /// <param name="recipeCount">Recipes in the table.</param>
    /// <param name="rank">The rank of a recipe, lower first, or a negative number when the filters leave it out.</param>
    /// <returns><see langword="true"/> when it was built again.</returns>
    public bool Refresh((object? Recipes, int Language, int Tab, CraftingStation? Station, bool ReadyOnly, string Query) key, int recipeCount, Func<int, int> rank)
    {
        ArgumentNullException.ThrowIfNull(rank);
        if (!_stale && key == _key)
        {
            return false;
        }

        _stale = false;
        _key = key;
        _rows.Clear();
        for (int i = 0; i < recipeCount; i++)
        {
            int of = rank(i);
            if (of >= 0)
            {
                _rows.Add((of, i));
            }
        }

        // The recipe index breaks ties, so the table's order stays within a rank.
        _rows.Sort(static (a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Recipe.CompareTo(b.Recipe));
        this.Range.Resize(_rows.Count, CraftingModalLayout.VisibleRows);
        _ = this.Range.MoveTo(0);
        return true;
    }

    /// <summary>Gets whether another listed recipe makes the same item as the one of <paramref name="row"/>.</summary>
    public bool SharesOutput(ReadOnlySpan<CraftingRecipe> recipes, int row)
    {
        uint output = recipes[_rows[row].Recipe].Output.ItemId;
        for (int i = 0; i < _rows.Count; i++)
        {
            if (i != row && recipes[_rows[i].Recipe].Output.ItemId == output)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the row that holds the recipe at table index <paramref name="recipe"/>, or -1.</summary>
    public int RowOf(int recipe)
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].Recipe == recipe)
            {
                return i;
            }
        }

        return -1;
    }
}
