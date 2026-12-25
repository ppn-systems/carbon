// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// Paints cells of one size on a canvas of another: every edge moves to the nearest art pixel of the view, so a shape
/// keeps its size in the world and stays on the grid, and neighbours keep touching.
/// </summary>
internal sealed class ZoomedCells : ICellCanvas
{
    private ICellCanvas? _canvas;
    private float _scale = 1f;

    /// <summary>Sets what is painted on and how many of its art pixels one painted cell is.</summary>
    public void Begin(ICellCanvas canvas, float scale) => (_canvas, _scale) = (canvas, scale);

    /// <inheritdoc/>
    public void Fill(int x, int y, int width, int height, ColorRgba color)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        int left = this.Edge(x);
        int top = this.Edge(y);

        // A line one cell thin must not vanish when the view's art pixels are the larger.
        _canvas!.Fill(left, top, Math.Max(1, this.Edge(x + width) - left), Math.Max(1, this.Edge(y + height) - top), color);
    }

    private int Edge(int cell) => (int)MathF.Floor((cell * _scale) + 0.5f);
}
