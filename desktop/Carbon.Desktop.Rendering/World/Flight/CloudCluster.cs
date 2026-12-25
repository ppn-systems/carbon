// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>A cloud of cells: lumps on a flat base, lit from the upper left, blue-violet underneath.</summary>
internal static class CloudCluster
{
    // Where each lump stands along the base and how large it is, both in units of the cloud's size.
    private static readonly (float Along, float Radius)[] s_lumps = [(-2.5f, 0.8f), (-1.3f, 1.45f), (0.3f, 1.95f), (1.8f, 1.35f), (2.9f, 0.75f)];

    /// <summary>Returns how far a cloud of this size reaches to each side of its middle.</summary>
    public static int Reach(int size) => (int)(3.8f * size) + 1;

    /// <summary>Returns how far a cloud of this size reaches above its base.</summary>
    public static int Height(int size) => (int)(3f * size) + 1;

    /// <summary>
    /// Paints a cloud whose flat base is row <paramref name="baseRow"/> around column <paramref name="x"/>;
    /// <paramref name="turned"/> mirrors its lumps, so neighbours differ.
    /// </summary>
    public static void Paint(ICellCanvas canvas, int x, int baseRow, int size, bool turned, ColorRgba lit, ColorRgba body, ColorRgba under)
    {
        int side = turned ? -1 : 1;
        int depth = Math.Max(1, size / 3);
        foreach ((float along, float radius) in s_lumps)
        {
            Lump(canvas, x + (side * (int)(along * size)), baseRow - (int)(radius * size * 0.45f), (int)(radius * size), baseRow, under);
        }

        foreach ((float along, float radius) in s_lumps)
        {
            Lump(canvas, x + (side * (int)(along * size)), baseRow - (int)(radius * size * 0.45f) - depth, (int)(radius * size) - (depth / 2), baseRow - depth - 1, body);
        }

        foreach ((float along, float radius) in s_lumps)
        {
            int r = (int)(radius * size * 0.62f);
            int cx = x + (side * (int)(along * size)) - (int)(radius * size * 0.22f);
            Lump(canvas, cx, baseRow - (int)(radius * size * 0.45f) - (int)(radius * size * 0.34f) - depth, r, baseRow - (2 * depth), lit);
        }
    }

    // A disc cut off below a row.
    private static void Lump(ICellCanvas canvas, int cx, int cy, int r, int floor, ColorRgba color)
    {
        for (int dy = -r; dy <= r && cy + dy <= floor; dy++)
        {
            int half = CellCanvasShapes.HalfWidth(dy, r, r);
            canvas.Span(cx - half, cx + half + 1, cy + dy, color);
        }
    }
}
