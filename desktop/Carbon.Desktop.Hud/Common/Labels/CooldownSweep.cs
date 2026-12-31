// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Common.Labels;

/// <summary>
/// The clockwise veil of a wait: what is left of it lies over the slot from a hand that starts at twelve o'clock and goes
/// round as the time passes. At most <see cref="MaxTriangles"/> triangles, no allocation.
/// </summary>
internal static class CooldownSweep
{
    /// <summary>The most triangles the veil uses.</summary>
    internal const int MaxTriangles = 9;

    /// <summary>The most points <see cref="Outline"/> writes: the hand, four corners and twelve o'clock.</summary>
    internal const int MaxPoints = 6;

    private const float HandWidth = 2f;

    /// <summary>
    /// Writes the points of the veil's edge on <paramref name="rect"/>, from the hand clockwise back to twelve o'clock, and
    /// returns how many: none when nothing is left to wait.
    /// </summary>
    /// <param name="rect">The slot.</param>
    /// <param name="share">Share of the wait that is left, 0 to 1.</param>
    /// <param name="points">At least <see cref="MaxPoints"/> long.</param>
    internal static int Outline(in RectangleF rect, float share, Span<Vector2> points)
    {
        share = Math.Clamp(share, 0f, 1f);
        if (share <= 0f)
        {
            return 0;
        }

        float start = (1f - share) * MathF.Tau;
        int count = 0;
        points[count++] = OnEdge(in rect, start);
        for (int corner = 0; corner < 4; corner++)
        {
            float angle = (MathF.PI * 0.25f) + (corner * MathF.PI * 0.5f);
            if (angle > start)
            {
                points[count++] = OnEdge(in rect, angle);
            }
        }

        points[count++] = OnEdge(in rect, MathF.Tau);
        return count;
    }

    /// <summary>Draws the veil and, when <paramref name="hand"/> is visible, the hand at its leading edge.</summary>
    internal static void Draw(GeometryBatch batch, in RectangleF rect, float share, ColorRgba veil, ColorRgba hand = default)
    {
        Span<Vector2> points = stackalloc Vector2[MaxPoints];
        int count = Outline(in rect, share, points);
        Vector2 center = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
        for (int i = 1; i < count; i++)
        {
            batch.FillTriangle(center, points[i - 1], points[i], veil);
        }

        if (count > 0 && hand.A > 0 && share < 1f)
        {
            batch.DrawLine(center, points[0], hand, HandWidth);
        }
    }

    // Where a ray from the middle, clockwise from twelve o'clock, leaves the rectangle.
    private static Vector2 OnEdge(in RectangleF rect, float angle)
    {
        (float sin, float cos) = MathF.SinCos(angle);
        float reach = 1f / MathF.Max(MathF.Abs(sin), MathF.Abs(cos));
        return new Vector2(
            rect.X + (rect.Width * 0.5f * (1f + (sin * reach))),
            rect.Y + (rect.Height * 0.5f * (1f - (cos * reach))));
    }
}
