// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Where the ingredient rows of the chosen recipe stand, for drawing, hover, clicks and focus alike. A row that is short
/// and says where its material is found is tall, with that line under its name, while the pane has room for all rows so;
/// otherwise every row is compact and the item's card names the sources.
/// </summary>
internal sealed class IngredientRows
{
    /// <summary>The height of a row that carries its source on lines of its own.</summary>
    public const float TallHeight = 52f;

    private const float SourceTop = 22f;
    private const float SourceHeight = 28f;
    private const float SourceLeft = 32f;
    private const float SourceRight = 6f;
    private const float Gap = ItemRow.CompactPitch - ItemRow.CompactHeight;

    private readonly IngredientSources _sources = new();
    private readonly string[] _lines = new string[MaxIngredientRows];

    /// <summary>Gets how many ingredients have a row.</summary>
    public int Count { get; private set; }

    /// <summary>Reads which rows are short and where their material comes from, for <paramref name="quantity"/> crafts.</summary>
    public void Plan(IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe, int quantity)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(recipe);
        this.Count = Math.Min(recipe.Ingredients.Count, MaxIngredientRows);
        for (int i = 0; i < this.Count; i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i];
            int held = PlayerInventoryLayout.CountItem(slots, ingredient.ItemId) + world.CountInStorage(ingredient.ItemId);
            _lines[i] = held >= ingredient.Quantity * quantity ? string.Empty : _sources.Of(world.Items, i, ingredient.ItemId);
        }
    }

    /// <summary>Gets where row <paramref name="index"/>'s material is found, or nothing when it is not short.</summary>
    public string Source(int index) => index < this.Count ? _lines[index] : string.Empty;

    /// <summary>Gets whether row <paramref name="index"/> shows its source under its name.</summary>
    public bool IsTall(in PlayerModalLayout layout, int index) => this.Source(index).Length > 0 && this.Fits(in layout);

    /// <summary>Gets the whole of row <paramref name="index"/>.</summary>
    public RectangleF Rect(in PlayerModalLayout layout, int index)
    {
        RectangleF first = GetIngredientRect(in layout, 0);
        if (!this.Fits(in layout))
        {
            return GetIngredientRect(in layout, index);
        }

        float top = first.Y;
        for (int i = 0; i < index; i++)
        {
            top += this.HeightOf(i) + Gap;
        }

        return new RectangleF(first.X, top, first.Width, this.HeightOf(index));
    }

    /// <summary>Gets the line of a row that holds its icon, name and count.</summary>
    public static RectangleF NameLine(in RectangleF row) => new(row.X, row.Y, row.Width, ItemRow.CompactHeight);

    /// <summary>Gets the two lines of a tall row that say where its material is found.</summary>
    public static RectangleF SourceLines(in RectangleF row) =>
        new(row.X + SourceLeft, row.Y + SourceTop, row.Width - SourceLeft - SourceRight, SourceHeight);

    private float HeightOf(int index) => this.Source(index).Length > 0 ? TallHeight : ItemRow.CompactHeight;

    // Whether every row fits above the stepper with its own height.
    private bool Fits(in PlayerModalLayout layout)
    {
        float height = 0f;
        for (int i = 0; i < this.Count; i++)
        {
            height += this.HeightOf(i) + (i > 0 ? Gap : 0f);
        }

        return GetIngredientRect(in layout, 0).Y + height <= GetStepperRect(in layout).Y - UiMetrics.Space1;
    }
}
