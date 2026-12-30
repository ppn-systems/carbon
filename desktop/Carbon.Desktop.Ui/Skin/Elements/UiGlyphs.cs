// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Ui.Skin.Elements;

/// <summary>
/// Vector button glyphs (close cross, plus, chevrons, padlock) drawn in the geometry pass, sized from the button so they stay
/// crisp and centred at any UI scale instead of relying on ASCII characters of the text font.
/// </summary>
public static class UiGlyphs
{
    /// <summary>Draws a close cross centred in <paramref name="button"/>.</summary>
    public static void DrawClose(GeometryBatch batch, in RectangleF button, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float half = MathF.Round(MathF.Min(button.Width, button.Height) * 0.2f);
        float thickness = MathF.Max(2f, MathF.Round(half * 0.45f));
        Vector2 c = Center(in button);
        batch.DrawLine(c + new Vector2(-half, -half), c + new Vector2(half, half), color, thickness);
        batch.DrawLine(c + new Vector2(-half, half), c + new Vector2(half, -half), color, thickness);
    }

    /// <summary>
    /// Draws a small cross in a dark box: the mark of something that is missing or cannot be paid, so that the state is
    /// not told by colour alone.
    /// </summary>
    public static void DrawLacking(GeometryBatch batch, in RectangleF box)
    {
        ArgumentNullException.ThrowIfNull(batch);
        batch.FillRectangle(in box, UiPalette.TextOutline);
        float inset = MathF.Max(2f, MathF.Round(box.Width * 0.22f));
        Vector2 min = new(box.X + inset, box.Y + inset);
        Vector2 max = new(box.Right - inset, box.Bottom - inset);
        batch.DrawLine(min, max, UiPalette.DangerText, 2f);
        batch.DrawLine(new Vector2(min.X, max.Y), new Vector2(max.X, min.Y), UiPalette.DangerText, 2f);
    }

    /// <summary>Draws a brass padlock in a dark box, built from whole-pixel blocks: the mark of something not learned yet.</summary>
    public static void DrawLocked(GeometryBatch batch, in RectangleF box)
    {
        ArgumentNullException.ThrowIfNull(batch);
        batch.FillRectangle(in box, UiPalette.TextOutline);
        float unit = MathF.Max(1f, MathF.Round(box.Width / 9f));
        float x = MathF.Round(box.X + ((box.Width - (7f * unit)) * 0.5f));
        float y = MathF.Round(box.Y + ((box.Height - (8f * unit)) * 0.5f));
        ColorRgba brass = UiPalette.TextWarm;
        batch.FillRectangle(new RectangleF(x + (2f * unit), y, 3f * unit, unit), brass);
        batch.FillRectangle(new RectangleF(x + unit, y + unit, unit, 2f * unit), brass);
        batch.FillRectangle(new RectangleF(x + (5f * unit), y + unit, unit, 2f * unit), brass);
        batch.FillRectangle(new RectangleF(x, y + (3f * unit), 7f * unit, 5f * unit), brass);
        batch.FillRectangle(new RectangleF(x + (3f * unit), y + (4f * unit), unit, 2f * unit), UiPalette.TextOutline);
    }

    /// <summary>Draws a plus centred in <paramref name="button"/>.</summary>
    public static void DrawPlus(GeometryBatch batch, in RectangleF button, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float arm = MathF.Round(MathF.Min(button.Width, button.Height) * 0.28f);
        float thickness = MathF.Max(2f, MathF.Round(arm * 0.4f));
        Vector2 c = Center(in button);
        float x = MathF.Round(c.X - (thickness * 0.5f));
        float y = MathF.Round(c.Y - (thickness * 0.5f));
        batch.FillRectangle(new RectangleF(MathF.Round(c.X - arm), y, arm * 2f, thickness), color);
        batch.FillRectangle(new RectangleF(x, MathF.Round(c.Y - arm), thickness, arm * 2f), color);
    }

    /// <summary>Draws a filled five-pointed star, the favourite mark.</summary>
    public static void DrawStar(GeometryBatch batch, Vector2 center, float radius, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(batch);
        Span<Vector2> points = stackalloc Vector2[10];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = (MathF.PI * i / 5f) - (MathF.PI * 0.5f);
            float length = (i & 1) == 0 ? radius : radius * 0.45f;
            points[i] = center + new Vector2(MathF.Cos(angle) * length, MathF.Sin(angle) * length);
        }

        // A star is not convex: each edge makes its own triangle with the centre.
        for (int i = 0; i < points.Length; i++)
        {
            batch.FillTriangle(center, points[i], points[(i + 1) % points.Length], color);
        }
    }

    /// <summary>Draws a chevron of height <paramref name="size"/> centred on <paramref name="center"/>.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="center">Glyph centre.</param>
    /// <param name="size">Glyph height.</param>
    /// <param name="pointsLeft"><see langword="true"/> for a back chevron, <see langword="false"/> for a forward one.</param>
    /// <param name="color">Glyph colour.</param>
    public static void DrawChevron(GeometryBatch batch, Vector2 center, float size, bool pointsLeft, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float half = size * 0.5f;
        float depth = half * 0.6f;
        float dir = pointsLeft ? -1f : 1f;
        float thickness = MathF.Max(2f, MathF.Round(size * 0.18f));
        Vector2 tip = center + new Vector2(dir * depth * 0.5f, 0f);
        batch.DrawLine(tip, tip + new Vector2(-dir * depth, -half), color, thickness);
        batch.DrawLine(tip, tip + new Vector2(-dir * depth, half), color, thickness);
    }

    private static Vector2 Center(in RectangleF r) => new(r.X + (r.Width * 0.5f), r.Y + (r.Height * 0.5f));
}
