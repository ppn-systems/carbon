// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>Trees seen from the air: a crown of three values lit from the upper left, or a pine of stacked rows.</summary>
internal static class CellTrees
{
    private static readonly ColorRgba s_outline = new(0x1C, 0x2C, 0x34);
    private static readonly ColorRgba s_trunk = new(0x6E, 0x43, 0x30);

    /// <summary>Paints a round crown of radius <paramref name="r"/> standing on row <paramref name="baseRow"/>.</summary>
    public static void Round(ICellCanvas canvas, int x, int baseRow, int r, ColorRgba shade, ColorRgba mid, ColorRgba light)
    {
        int cy = baseRow - r - 1;
        canvas.Fill(x, baseRow - 1, 1, 2, s_trunk);
        canvas.Ellipse(x, cy, r + 1, r + 1, s_outline.WithAlpha(170));
        canvas.Ellipse(x, cy, r, r, shade);
        canvas.Ellipse(x - 1, cy - 1, r - 1, r - 1, mid);
        canvas.Ellipse(x - (r / 2), cy - (r / 2), r / 2, r / 2, light);
    }

    /// <summary>Paints a pine <paramref name="height"/> cells high standing on row <paramref name="baseRow"/>.</summary>
    public static void Pine(ICellCanvas canvas, int x, int baseRow, int height, ColorRgba shade, ColorRgba light)
    {
        canvas.Fill(x, baseRow - 1, 1, 2, s_trunk);
        for (int i = 0; i < height; i++)
        {
            int half = ((i % 3) + (i / 2)) / 2;
            int y = baseRow - height + i - 1;
            canvas.Span(x - half - 1, x + half + 2, y, s_outline.WithAlpha(140));
            canvas.Span(x - half, x + 1, y, light);
            canvas.Span(x + 1, x + half + 1, y, shade);
        }
    }
}
