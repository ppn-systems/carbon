// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>
/// Where one effect is painted: rectangles of whole art pixels on the world grid, at most <see cref="MaxQuads"/> of them.
/// One art pixel is the batch's minimum stroke (ADR-051). Without a minimum (Low, or pixel art off) the effect is painted
/// lighter, on a grid of <see cref="LowCell"/>.
/// </summary>
internal struct PixelSurface
{
    /// <summary>Most rectangles one cast or swing may paint.</summary>
    public const int MaxQuads = 150;

    /// <summary>Art pixel in world units when the batch sets none.</summary>
    public const float LowCell = 1.5f;

    private readonly GeometryBatch? _batch;
    private readonly PixelQuad[]? _record;

    /// <summary>Paints into <paramref name="batch"/>.</summary>
    public PixelSurface(GeometryBatch batch)
    {
        _batch = batch;
        _record = null;
        this.IsLow = batch.MinLineThickness <= 0f;
        this.Cell = this.IsLow ? LowCell : batch.MinLineThickness;
    }

    /// <summary>Records the rectangles instead of drawing them; <paramref name="artPixel"/> 0 is Low.</summary>
    public PixelSurface(PixelQuad[] record, float artPixel)
    {
        _batch = null;
        _record = record;
        this.IsLow = artPixel <= 0f;
        this.Cell = this.IsLow ? LowCell : artPixel;
    }

    /// <summary>Gets one art pixel in world units.</summary>
    public float Cell { get; }

    /// <summary>Gets whether the effect is painted with fewer motes, samples and bands.</summary>
    public bool IsLow { get; }

    /// <summary>Gets the rectangles painted so far.</summary>
    public int Quads { get; private set; }

    /// <summary>Gets the rectangles asked for, with those the limit dropped.</summary>
    public int Asked { get; private set; }

    /// <summary>Paints a rectangle given in art pixels.</summary>
    public void Fill(int x, int y, int width, int height, ColorRgba colour)
    {
        if (colour.A == 0)
        {
            return;
        }

        this.Asked++;
        if (this.Quads >= MaxQuads)
        {
            return;
        }

        if (this.Quads < _record?.Length)
        {
            _record[this.Quads] = new PixelQuad(x, y, width, height, colour);
        }

        this.Quads++;
        _batch?.FillRectangle(new RectangleF(x * this.Cell, y * this.Cell, width * this.Cell, height * this.Cell), colour);
    }
}
