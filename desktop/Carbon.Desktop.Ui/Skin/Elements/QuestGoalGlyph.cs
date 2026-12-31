// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Ui.Skin.Elements;

/// <summary>
/// The gold diamond that marks the accepted quest's goal: on the minimap and the world map (ADR-107 D6), and over the
/// villager who is the goal.
/// </summary>
internal static class QuestGoalGlyph
{
    /// <summary>Gets the colour of the marker.</summary>
    internal static ColorRgba Color { get; } = new(250, 204, 21, 255);

    private static readonly ColorRgba s_outline = new(17, 14, 4, 235);

    /// <summary>Draws the diamond centred on <paramref name="center"/>.</summary>
    internal static void Draw(GeometryBatch batch, Vector2 center, float radius, float alpha = 1f)
    {
        ColorRgba outline = s_outline.WithAlpha((byte)(s_outline.A * alpha));
        Diamond(batch, center, radius + 1.6f, outline);
        Diamond(batch, center, radius, Color.WithAlpha((byte)(Color.A * alpha)));
        batch.FillCircle(center, radius * 0.28f, outline, 8);
    }

    private static void Diamond(GeometryBatch batch, Vector2 c, float r, ColorRgba color)
    {
        Vector2 top = c + new Vector2(0f, -r);
        Vector2 bottom = c + new Vector2(0f, r);
        batch.FillTriangle(top, c + new Vector2(r, 0f), bottom, color);
        batch.FillTriangle(top, bottom, c + new Vector2(-r, 0f), color);
    }

    /// <summary>
    /// Draws the dashed circle of a goal that is an area and not a point, keeping only what falls inside
    /// <paramref name="plot"/>.
    /// </summary>
    internal static void DrawArea(GeometryBatch batch, Vector2 center, float radius, in RectangleF plot)
    {
        const int segments = 48;
        for (int i = 0; i < segments; i += 2)
        {
            float from = MathF.Tau * i / segments;
            float to = MathF.Tau * (i + 1) / segments;
            Vector2 a = center + (new Vector2(MathF.Cos(from), MathF.Sin(from)) * radius);
            Vector2 b = center + (new Vector2(MathF.Cos(to), MathF.Sin(to)) * radius);
            if (a.X >= plot.X && a.X <= plot.Right && a.Y >= plot.Y && a.Y <= plot.Bottom &&
                b.X >= plot.X && b.X <= plot.Right && b.Y >= plot.Y && b.Y <= plot.Bottom)
            {
                batch.DrawLine(a, b, s_outline, 4f);
                batch.DrawLine(a, b, Color, 2f);
            }
        }
    }
}
