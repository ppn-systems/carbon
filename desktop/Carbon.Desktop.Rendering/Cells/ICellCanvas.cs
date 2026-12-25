// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Cells;

/// <summary>Where a scene in cells paints: rectangles of whole cells, so no edge can leave the grid.</summary>
internal interface ICellCanvas
{
    /// <summary>Fills <paramref name="width"/> by <paramref name="height"/> cells from cell (x, y).</summary>
    void Fill(int x, int y, int width, int height, ColorRgba color);
}
