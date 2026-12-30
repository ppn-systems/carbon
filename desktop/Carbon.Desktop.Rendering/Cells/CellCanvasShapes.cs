// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Cells;

/// <summary>Hard-edged shapes built from cells: single cells, spans, ellipses and ordered dither.</summary>
internal static class CellCanvasShapes
{
    public static void Dot(this ICellCanvas canvas, int x, int y, ColorRgba color) => canvas.Fill(x, y, 1, 1, color);

    /// <summary>Fills the cells of one row from <paramref name="left"/> up to but not including <paramref name="right"/>.</summary>
    public static void Span(this ICellCanvas canvas, int left, int right, int y, ColorRgba color) =>
        canvas.Fill(left, y, right - left, 1, color);

    /// <summary>Fills an ellipse with a hard edge, one span a row.</summary>
    public static void Ellipse(this ICellCanvas canvas, int cx, int cy, int rx, int ry, ColorRgba color)
    {
        for (int dy = -ry; dy <= ry; dy++)
        {
            int half = HalfWidth(dy, rx, ry);
            canvas.Span(cx - half, cx + half + 1, cy + dy, color);
        }
    }

    /// <summary>Returns the half width of an ellipse at <paramref name="dy"/> rows from its centre.</summary>
    public static int HalfWidth(int dy, int rx, int ry)
    {
        float t = dy / (ry + 0.5f);
        return (int)MathF.Round(rx * MathF.Sqrt(MathF.Max(0f, 1f - (t * t))));
    }

    /// <summary>Gets the thresholds of the 4 by 4 ordered dither, row by row; the terrain shader is built from them too.</summary>
    public static ReadOnlySpan<byte> DitherOrder => [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    /// <summary>Returns whether cell (x, y) is set at <paramref name="coverage"/> (0..1) of a 4 by 4 ordered dither.</summary>
    public static bool Dither(int x, int y, float coverage) =>
        DitherOrder[(Math.Abs(y % 4) * 4) + Math.Abs(x % 4)] < coverage * 16f;
}
