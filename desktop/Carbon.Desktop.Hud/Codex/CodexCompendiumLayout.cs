// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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

    /// <summary>Gets the area of the materials when <paramref name="sources"/> rows of sources stand below them.</summary>
    public RectangleF IngredientBounds(int sources, bool scrolls)
    {
        RectangleF column = this.UsesColumn;
        float top = column.Y + (CaptionHeight * 2f);
        float below = sources > 0 ? UiMetrics.CardInset + CaptionHeight + (sources * ItemRow.CompactPitch) : 0f;
        float width = column.Width - (scrolls ? UiScrollBar.Width + UiMetrics.Space1 : 0f);
        return new RectangleF(column.X, top, width, Math.Max(0f, column.Bottom - below - top));
    }

    /// <summary>Sizes <paramref name="range"/> for <paramref name="ingredients"/> materials over <paramref name="sources"/> sources.</summary>
    public void FitIngredients(ScrollRange range, int ingredients, int sources) => range.Resize(
        ingredients,
        Math.Max(1, UiRowList.Fitting(this.IngredientBounds(sources, scrolls: false).Height, ItemRow.Height, ItemRow.Pitch)));

    public UiRowList IngredientRows(ScrollRange range, int sources) =>
        new(this.IngredientBounds(sources, range.IsScrollable), ItemRow.Height, ItemRow.Pitch, range);

    public RectangleF IngredientTrack(ScrollRange range, int sources)
    {
        RectangleF bounds = this.IngredientBounds(sources, scrolls: true);
        return new RectangleF(bounds.Right + UiMetrics.Space1, bounds.Y, UiScrollBar.Width, (range.Visible * ItemRow.Pitch) - (ItemRow.Pitch - ItemRow.Height));
    }

    /// <summary>Gets the row of the material shown <paramref name="visible"/> places under the first one shown.</summary>
    public RectangleF IngredientRect(int visible)
    {
        RectangleF column = this.UsesColumn;
        return new RectangleF(column.X, column.Y + (CaptionHeight * 2f) + (visible * ItemRow.Pitch), column.Width, ItemRow.Height);
    }

    /// <summary>Gets the row of source <paramref name="index"/> under <paramref name="rows"/> visible materials.</summary>
    public RectangleF SourceRect(int rows, int index)
    {
        RectangleF column = this.UsesColumn;
        float top = rows > 0 ? this.IngredientRect(rows - 1).Bottom + UiMetrics.CardInset : column.Y;
        return new RectangleF(column.X, top + CaptionHeight + (index * ItemRow.CompactPitch), column.Width, ItemRow.CompactHeight);
    }
}
