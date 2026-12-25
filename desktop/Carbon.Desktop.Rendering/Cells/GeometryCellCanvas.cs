// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Cells;

/// <summary>
/// Paints cells as quads of a geometry batch. A projection that maps one unit to one cell needs nothing more; to paint
/// into a world, <see cref="CellSize"/> and <see cref="Origin"/> say how large a cell is and where cell (0, 0) stands.
/// </summary>
internal sealed class GeometryCellCanvas(GeometryBatch batch) : ICellCanvas
{
    private readonly GeometryBatch _batch = batch ?? throw new ArgumentNullException(nameof(batch));

    /// <summary>Gets or sets how much of each colour's alpha is painted, 1 for all of it.</summary>
    public float Opacity { get; set; } = 1f;

    /// <summary>Gets or sets how many cells everything painted is shifted sideways.</summary>
    public int Offset { get; set; }

    /// <summary>Gets or sets the side of one cell in batch units.</summary>
    public float CellSize { get; set; } = 1f;

    /// <summary>Gets or sets where the upper left corner of cell (0, 0) stands, in batch units.</summary>
    public Vector2 Origin { get; set; }

    /// <inheritdoc/>
    public void Fill(int x, int y, int width, int height, ColorRgba color)
    {
        if (width > 0 && height > 0 && color.A > 0)
        {
            float size = this.CellSize;
            _batch.FillRectangle(
                new RectangleF(this.Origin.X + ((x + this.Offset) * size), this.Origin.Y + (y * size), width * size, height * size),
                this.Opacity >= 1f ? color : color.WithAlpha((byte)(color.A * this.Opacity)));
        }
    }
}
