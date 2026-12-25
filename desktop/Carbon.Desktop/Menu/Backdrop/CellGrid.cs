// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// The one pixel grid of the title scene: a cell is <c>max(2, round(height / 240))</c> window pixels, and every edge of
/// every layer lies on it. Scene code works in cells only.
/// </summary>
internal readonly record struct CellGrid(int Cell, int Columns, int Rows)
{
    /// <summary>Cells a still layer is painted past both sides, so parallax never shows its edge.</summary>
    public const int Margin = 8;

    /// <summary>Gets the width of a still layer: the columns and both margins.</summary>
    public int LayerColumns => this.Columns + (2 * Margin);

    /// <summary>Returns the grid of a window.</summary>
    public static CellGrid For(int width, int height)
    {
        int cell = Math.Max(2, (int)MathF.Round(height / 240f));
        return new CellGrid(cell, (Math.Max(1, width) + cell - 1) / cell, (Math.Max(1, height) + cell - 1) / cell);
    }
}
