// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Activities.Treasure;

/// <summary>Draws the search circle of a treasure hunt on a map, clipped to the map's plot.</summary>
internal static class TreasureCircle
{
    private const int Segments = 72;

    public static readonly ColorRgba Color = new(250, 204, 21, 255);

    private static readonly ColorRgba s_shadow = new(20, 14, 4, 200);

    /// <summary>Draws the circle and its centre cross, keeping only what falls inside <paramref name="plot"/>.</summary>
    public static void Draw(GeometryBatch batch, Vector2 centre, float radius, in RectangleF plot)
    {
        ArgumentNullException.ThrowIfNull(batch);
        Vector2 previous = centre + new Vector2(radius, 0f);
        for (int i = 1; i <= Segments; i++)
        {
            float angle = MathF.Tau * i / Segments;
            Vector2 next = centre + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius);
            if (Contains(in plot, previous) && Contains(in plot, next))
            {
                batch.DrawLine(previous, next, s_shadow, 4f);
                batch.DrawLine(previous, next, Color, 2f);
            }

            previous = next;
        }

        if (Contains(in plot, centre))
        {
            batch.DrawLine(centre - new Vector2(5f, 5f), centre + new Vector2(5f, 5f), Color, 2f);
            batch.DrawLine(centre - new Vector2(5f, -5f), centre + new Vector2(5f, -5f), Color, 2f);
        }
    }

    private static bool Contains(in RectangleF plot, Vector2 point) =>
        point.X >= plot.X && point.X <= plot.Right && point.Y >= plot.Y && point.Y <= plot.Bottom;
}
