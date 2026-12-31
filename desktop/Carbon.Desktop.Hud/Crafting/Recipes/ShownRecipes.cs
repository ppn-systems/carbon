// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>The rows of the recipe list that show, in order. A value: walking it in a frame allocates nothing.</summary>
internal ref struct ShownRecipes
{
    private readonly UiRowList _rows;
    private readonly CraftList _list;
    private readonly ReadOnlySpan<CraftingRecipe> _recipes;
    private readonly int _end;
    private int _next;

    public ShownRecipes(UiRowList rows, CraftList list, ReadOnlySpan<CraftingRecipe> recipes)
    {
        _rows = rows;
        _list = list;
        _recipes = recipes;
        _next = list.Range.First;
        _end = list.Range.First + rows.Drawn;
    }

    public ShownRecipe Current { get; private set; }

    public readonly ShownRecipes GetEnumerator() => this;

    public bool MoveNext()
    {
        while (_next < _end)
        {
            int row = _next++;
            if (_rows.TryGetRect(row, out RectangleF rect))
            {
                this.Current = new ShownRecipe(row - _list.Range.First, rect, _recipes[_list[row]]);
                return true;
            }
        }

        return false;
    }
}
