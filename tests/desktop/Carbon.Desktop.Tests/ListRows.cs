// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Tests;

/// <summary>Where a window's item list puts a shown row: <see cref="UiRowList"/>, asked the way the window asks it.</summary>
internal static class ListRows
{
    public static RectangleF Of(RectangleF bounds, int shown)
    {
        ScrollRange range = new();
        range.Resize(shown + 1, shown + 1);
        _ = new UiRowList(bounds, ItemRow.Height, ItemRow.Pitch, range).TryGetRect(shown, out RectangleF row);
        return row;
    }
}
