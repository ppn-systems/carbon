// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Water;

/// <summary>Paints the marks a body makes on the water, in whole art pixels.</summary>
internal static class BodyWaterPainter
{
    /// <summary>Paints the foam row along <paramref name="curve"/>, open in its wandering gap.</summary>
    public static void Line(GeometryBatch batch, in WaterLine line, ReadOnlySpan<Vector2> curve)
    {
        float px = PixelGround.Pixel(batch);
        ColorRgba colour = WaterInk.Foam.WithAlpha(WaterLine.Alpha);
        for (int column = line.From; column < line.To; column++)
        {
            if (column >= line.Gap && column < line.GapEnd)
            {
                continue;
            }

            int row = (int)MathF.Floor(SurfaceCurve.At(curve, (column + 0.5f) * px) / px);
            PixelGround.Block(batch, px, column, row, 1, 1, colour);
        }
    }

    /// <summary>Paints the far or the near arcs of the rings around a body.</summary>
    public static void Rings(GeometryBatch batch, Vector2 foot, float halfWidth, ReadOnlySpan<BodyRing> rings, bool near)
    {
        for (int i = 0; i < rings.Length; i++)
        {
            Vector2 radii = BodyRings.Radii(halfWidth, rings[i].Spread);
            ColorRgba colour = WaterInk.Foam.WithAlpha((byte)(255f * rings[i].Alpha));
            for (int arc = near ? 0 : BodyRings.Arcs / 2; arc < (near ? BodyRings.Arcs / 2 : BodyRings.Arcs); arc++)
            {
                (float from, float sweep) = BodyRings.Arc(arc);
                PixelGround.Arc(batch, foot, radii.X, radii.Y, from, sweep, colour);
            }
        }
    }

    /// <summary>Paints the bubbles of a breath: a small one is a cell, a larger one is lit from the upper left.</summary>
    public static void Bubbles(GeometryBatch batch, Vector2 mouth, ReadOnlySpan<Bubble> bubbles)
    {
        float px = PixelGround.Pixel(batch);
        for (int i = 0; i < bubbles.Length; i++)
        {
            Vector2 at = mouth + bubbles[i].Offset;
            int column = (int)MathF.Round(at.X / px);
            int row = (int)MathF.Round(at.Y / px);
            byte alpha = (byte)(230f * bubbles[i].Alpha);
            if (bubbles[i].Cells == 1)
            {
                PixelGround.Block(batch, px, column, row, 1, 1, WaterInk.Foam.WithAlpha(alpha));
                continue;
            }

            PixelGround.Block(batch, px, column, row, 1, 1, new ColorRgba(255, 255, 255, alpha));
            PixelGround.Block(batch, px, column + 1, row, 1, 1, WaterInk.Foam.WithAlpha(alpha));
            PixelGround.Block(batch, px, column, row + 1, 1, 1, WaterInk.Foam.WithAlpha(alpha));
            PixelGround.Block(batch, px, column + 1, row + 1, 1, 1, WaterInk.Foam.WithAlpha((byte)(alpha / 2)));
        }
    }
}
