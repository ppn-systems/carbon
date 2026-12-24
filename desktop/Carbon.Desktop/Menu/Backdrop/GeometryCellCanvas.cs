// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>Paints cells as quads of a geometry batch whose projection maps one unit to one cell.</summary>
internal sealed class GeometryCellCanvas(GeometryBatch batch) : ICellCanvas
{
    private readonly GeometryBatch _batch = batch ?? throw new ArgumentNullException(nameof(batch));

    /// <inheritdoc/>
    public void Fill(int x, int y, int width, int height, ColorRgba color)
    {
        if (width > 0 && height > 0 && color.A > 0)
        {
            _batch.FillRectangle(new RectangleF(x, y, width, height), color);
        }
    }
}
