// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>Shapes more than one family of marks is made of.</summary>
internal static class GlyphShapes
{
    /// <summary>Draws an outlined diamond.</summary>
    public static void Diamond(GeometryBatch batch, Vector2 center, float halfW, float halfH, ColorRgba fill, ColorRgba outline)
    {
        Vector2 top = new(center.X, center.Y - halfH);
        Vector2 bottom = new(center.X, center.Y + halfH);
        Vector2 left = new(center.X - halfW, center.Y);
        Vector2 right = new(center.X + halfW, center.Y);

        Vector2 oTop = new(center.X, center.Y - halfH - 1.3f);
        Vector2 oBottom = new(center.X, center.Y + halfH + 1.3f);
        Vector2 oLeft = new(center.X - halfW - 1.3f, center.Y);
        Vector2 oRight = new(center.X + halfW + 1.3f, center.Y);

        batch.FillTriangle(oTop, oRight, oBottom, outline);
        batch.FillTriangle(oTop, oBottom, oLeft, outline);
        batch.FillTriangle(top, right, bottom, fill);
        batch.FillTriangle(top, bottom, left, fill);
    }
}
