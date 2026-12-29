// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>
/// A picture in art cells on a tile being baked: cell (0, 0) is the picture's top left corner, given in picture units, and
/// what lies outside the tile is left to its neighbours.
/// </summary>
internal readonly struct TileCells(TileCanvas canvas, float left, float top) : ICellCanvas
{
    /// <summary>The side of a cell in picture units.</summary>
    public const float Cell = 1.5f;

    /// <inheritdoc/>
    public void Fill(int x, int y, int width, int height, ColorRgba color) =>
        canvas.Fill(left + (x * Cell), top + (y * Cell), left + ((x + width) * Cell), top + ((y + height) * Cell), color);
}
