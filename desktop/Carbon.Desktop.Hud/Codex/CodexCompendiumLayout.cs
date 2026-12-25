// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>Where the compendium draws and is hit: the grid on the left, the item card and its uses on the right.</summary>
internal readonly record struct CodexCompendiumLayout(CodexModalLayout Modal)
{
    public const int Filters = 4;
    public const int Columns = 8;
    public const int Ingredients = 5;
    public const float CaptionHeight = 20f;

    private const float Pitch = ItemCell.Small + ItemCell.Gap;

    public RectangleF FilterRect(int index)
    {
        // The long names get the room the short ones leave: all, gear, consumables, materials.
        (float offset, float width) = index switch
        {
            0 => (0f, 60f),
            1 => (64f, 72f),
            2 => (140f, 100f),
            _ => (244f, 92f),
        };
        RectangleF pane = this.Modal.LeftPane;
        return new RectangleF(pane.X + UiMetrics.CardInset + offset, pane.Y + UiMetrics.CardInset, width, UiChip.Height);
    }

    public float ProgressY => this.FilterRect(0).Bottom + UiMetrics.WindowCardGap;

    public float GridTop => this.ProgressY + CaptionHeight;

    public int VisibleRows => UiRowList.Fitting(this.Modal.LeftPane.Bottom - UiMetrics.CardInset - this.GridTop, ItemCell.Small, Pitch);

    public RectangleF Track => new(
        this.Modal.LeftPane.Right - UiMetrics.CardInset - UiScrollBar.Width,
        this.GridTop,
        UiScrollBar.Width,
        (this.VisibleRows * Pitch) - ItemCell.Gap);

    /// <summary>The cell at <paramref name="visible"/>, counted from the first one shown.</summary>
    public RectangleF CellRect(int visible) => new(
        this.Modal.LeftPane.X + UiMetrics.CardInset + (visible % Columns * Pitch),
        this.GridTop + (visible / Columns * Pitch),
        ItemCell.Small,
        ItemCell.Small);

    /// <summary>Gets the corner of the item card.</summary>
    public RectangleF CardArea => new(
        this.Modal.RightPane.X + UiMetrics.CardInset,
        this.Modal.RightPane.Y + UiMetrics.CardInset,
        ItemCardLayout.Width,
        this.Modal.RightPane.Height - (UiMetrics.CardInset * 2f));

    /// <summary>Gets the column beside the card: the recipe, then where the item is found.</summary>
    public RectangleF UsesColumn
    {
        get
        {
            float x = this.CardArea.Right + UiMetrics.CardInset;
            return new RectangleF(x, this.CardArea.Y, this.Modal.RightPane.Right - UiMetrics.CardInset - x, this.CardArea.Height);
        }
    }

    public RectangleF IngredientRect(int index)
    {
        RectangleF column = this.UsesColumn;
        return new RectangleF(column.X, column.Y + (CaptionHeight * 2f) + (index * ItemRow.Pitch), column.Width, ItemRow.Height);
    }

    /// <summary>Gets the row of source <paramref name="index"/> under a recipe of <paramref name="ingredients"/> rows.</summary>
    public RectangleF SourceRect(int ingredients, int index)
    {
        RectangleF column = this.UsesColumn;
        float top = ingredients > 0 ? this.IngredientRect(ingredients - 1).Bottom + UiMetrics.CardInset : column.Y;
        return new RectangleF(column.X, top + CaptionHeight + (index * ItemRow.CompactPitch), column.Width, ItemRow.CompactHeight);
    }
}
