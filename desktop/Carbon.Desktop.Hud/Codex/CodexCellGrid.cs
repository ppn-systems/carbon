// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>
/// Cells of one size in as many rows as they need, scrolled by rows: drawing, hovering, clicks and focus read it alike.
/// </summary>
/// <param name="Bounds">The area of the cells, without the scroll bar.</param>
/// <param name="Range">Which rows show.</param>
/// <param name="CellWidth">How wide a cell is.</param>
/// <param name="CellHeight">How high a cell is.</param>
internal readonly record struct CodexCellGrid(
    RectangleF Bounds, ScrollRange Range, float CellWidth = ItemCell.Medium, float CellHeight = ItemCell.Medium)
{
    /// <summary>Gets how many cells stand in a row.</summary>
    public int Columns => Math.Max(1, (int)((this.Bounds.Width + ItemCell.Gap) / (this.CellWidth + ItemCell.Gap)));

    /// <summary>Gets the scroll bar's place, beside the cells.</summary>
    public RectangleF Track => new(
        this.Bounds.Right + UiMetrics.Space1, this.Bounds.Y, UiScrollBar.Width, (Math.Max(1, this.Range.Visible) * (this.CellHeight + ItemCell.Gap)) - ItemCell.Gap);

    /// <summary>Sizes the scroll range for <paramref name="total"/> cells.</summary>
    public void Fit(int total) =>
        this.Range.Resize((total + this.Columns - 1) / this.Columns, Math.Max(1, UiRowList.Fitting(this.Bounds.Height, this.CellHeight, this.CellHeight + ItemCell.Gap)));

    /// <summary>Gets the cell at <paramref name="visible"/>, counted from the first one shown, and which item of the list it holds.</summary>
    public bool TryGet(int visible, int total, out int index, out RectangleF cell)
    {
        int columns = this.Columns;
        index = (this.Range.First * columns) + visible;
        if (visible >= this.Range.Visible * columns || index >= total)
        {
            cell = default;
            return false;
        }

        cell = new RectangleF(
            this.Bounds.X + (visible % columns * (this.CellWidth + ItemCell.Gap)),
            this.Bounds.Y + (visible / columns * (this.CellHeight + ItemCell.Gap)),
            this.CellWidth,
            this.CellHeight);
        return true;
    }

    /// <summary>Finds the item of the drawn cell under <paramref name="point"/>.</summary>
    public bool TryHit(Vector2 point, int total, out int index)
    {
        for (int i = 0; this.TryGet(i, total, out index, out RectangleF cell); i++)
        {
            if (cell.Contains(point))
            {
                return true;
            }
        }

        index = -1;
        return false;
    }
}
