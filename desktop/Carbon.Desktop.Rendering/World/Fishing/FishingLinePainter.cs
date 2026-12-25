// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>The line from the rod's tip: one art pixel wide, in steps, hanging in a curve unless it is taut.</summary>
internal static class FishingLinePainter
{
    private const float Sag = 14f;
    private static readonly ColorRgba s_line = new(236, 240, 245, 160);

    /// <summary>Draws the line; <paramref name="slack"/> is 1 for the full curve and 0 for a straight line.</summary>
    public static void Draw(GeometryBatch batch, Vector2 from, Vector2 to, float slack)
    {
        float px = PixelGround.Pixel(batch);
        Vector2 bend = Vector2.Lerp(from, to, 0.6f) + new Vector2(0f, Sag * 2f * slack);
        // The curve runs fastest along its longer leg, at twice that leg per unit of t; a step must not pass a cell.
        int steps = Math.Max(1, (int)MathF.Ceiling(2f * MathF.Max(Vector2.Distance(from, bend), Vector2.Distance(bend, to)) / px));
        int lastX = int.MinValue;
        int lastY = int.MinValue;
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            Vector2 at = Vector2.Lerp(Vector2.Lerp(from, bend, t), Vector2.Lerp(bend, to, t), t);
            int x = (int)MathF.Floor(at.X / px);
            int y = (int)MathF.Floor(at.Y / px);
            if (x == lastX && y == lastY)
            {
                continue;
            }

            (lastX, lastY) = (x, y);
            PixelGround.Block(batch, px, x, y, 1, 1, s_line);
        }
    }
}
