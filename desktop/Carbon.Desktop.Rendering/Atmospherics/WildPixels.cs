// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The art pixel grid the wild things are drawn on: every mark is a rectangle snapped to it.</summary>
internal static class WildPixels
{
    // About one art pixel at 900p, for a preset with no low-resolution target.
    private const float FallbackPixel = 1.5f;

    /// <summary>Gets the size of one art pixel in world units.</summary>
    public static float Of(GeometryBatch batch) => batch.MinLineThickness > 0f ? batch.MinLineThickness : FallbackPixel;

    /// <summary>Snaps a length to whole art pixels, at least one.</summary>
    public static float Length(float length, float pixel) => MathF.Max(1f, MathF.Round(length / pixel)) * pixel;

    /// <summary>Snaps a point to the grid.</summary>
    public static Vector2 Snap(Vector2 point, float pixel) =>
        new(MathF.Round(point.X / pixel) * pixel, MathF.Round(point.Y / pixel) * pixel);

    /// <summary>Fills a block of art pixels counted from a snapped origin.</summary>
    public static void Block(GeometryBatch batch, Vector2 origin, int column, int row, int columns, int rows, ColorRgba color, float pixel) =>
        batch.FillRectangle(new RectangleF(origin.X + (column * pixel), origin.Y + (row * pixel), columns * pixel, rows * pixel), color);

    /// <summary>Fills a box of about <paramref name="width"/> by <paramref name="height"/> units centred on a point, on the grid.</summary>
    public static void Box(GeometryBatch batch, Vector2 centre, float width, float height, ColorRgba color, float pixel)
    {
        float w = Length(width, pixel);
        float h = Length(height, pixel);
        float x = MathF.Round((centre.X - (w * 0.5f)) / pixel) * pixel;
        float y = MathF.Round((centre.Y - (h * 0.5f)) / pixel) * pixel;
        batch.FillRectangle(new RectangleF(x, y, w, h), color);
    }
}
