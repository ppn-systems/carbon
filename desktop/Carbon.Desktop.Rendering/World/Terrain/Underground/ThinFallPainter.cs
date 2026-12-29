// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>
/// Water pouring through a notch of broken rock: threads of uneven width that spread as they drop, a mound of foam where they
/// land and a shallow pool on the floor below. In cells of the landmark; the pool reaches into the floor under the wall.
/// </summary>
internal static class ThinFallPainter
{
    private static readonly ColorRgba s_wet = new(0x2A, 0x22, 0x30);
    private static readonly ColorRgba s_edge = new(0x34, 0x2C, 0x38);
    private static readonly ColorRgba s_edgeLit = new(0x6E, 0x50, 0x46);
    private static readonly ColorRgba s_water = new(0x4C, 0x86, 0xB8);
    private static readonly ColorRgba s_waterDeep = new(0x33, 0x5C, 0x86);
    private static readonly ColorRgba s_waterLit = new(0xA8, 0xD2, 0xEE);
    private static readonly ColorRgba s_white = new(0xEE, 0xF8, 0xFF);

    // How deep the lip is broken in each column from LipLeft on.
    private const int LipLeft = 31;
    private static readonly int[] s_lip = [1, 2, 2, 3, 3, 4, 4, 4, 3, 3, 3, 4, 4, 5, 5, 4, 4, 3, 3, 3, 2, 2, 1, 1];

    // The lumps of the foam, the one behind first: centre and half sizes.
    private static readonly (int X, int Y, int Rx, int Ry)[] s_foam = [(43, 23, 8, 4), (33, 24, 6, 3), (53, 24, 5, 3)];

    private const int FoamFoot = 25;

    private const int PoolX = 43;
    private const int PoolY = 27;
    private const int PoolRx = 23;
    private const int PoolRy = 4;
    private const int PoolTop = 25;

    /// <summary>Paints the picture.</summary>
    public static void Paint<TCells>(in TCells cells)
        where TCells : ICellCanvas
    {
        Rock(in cells);
        Threads(in cells);
        Pool(in cells);
        Foam(in cells);
    }

    // The wet rock behind the water, wider towards the foot, and the notch the water has worn in the lip.
    private static void Rock<TCells>(in TCells cells)
        where TCells : ICellCanvas
    {
        const int rows = ThinFallShape.Foot + 1;
        Span<int> left = stackalloc int[rows];
        Span<int> right = stackalloc int[rows];
        RaggedEdge.Fill(left, 401, -2, 1);
        RaggedEdge.Fill(right, 402, -1, 2);
        for (int y = 0; y < rows; y++)
        {
            int spread = 5 * y / ThinFallShape.Foot;
            int from = 34 - spread + left[y];
            int to = 51 + spread + right[y];
            cells.Fill(from, y, to - from + 1, 1, s_wet);
            cells.Fill(from - 1, y, 1, 1, s_edge);
            cells.Fill(to + 1, y, 1, 1, s_edgeLit);
        }

        for (int i = 0; i < s_lip.Length; i++)
        {
            cells.Fill(LipLeft + i, 0, 1, s_lip[i], s_wet);
        }
    }

    private static void Threads<TCells>(in TCells cells)
        where TCells : ICellCanvas
    {
        for (int thread = 0; thread < ThinFallShape.Threads; thread++)
        {
            int top = ThinFallShape.Top(thread);
            for (int y = top; y <= ThinFallShape.Foot; y++)
            {
                (int left, int width) = ThinFallShape.Span(thread, y);
                cells.Fill(left, y, width, 1, s_water);
                if (width > 1)
                {
                    cells.Fill(left + width - 1, y, 1, 1, s_waterDeep);
                }
            }

            Dashes(in cells, thread);
        }

        // The water breaks white over the edge.
        cells.Fill(36, 3, 3, 1, s_white);
        cells.Fill(41, 4, 5, 1, s_white);
        cells.Fill(48, 3, 2, 1, s_waterLit);
    }

    // Broken white streaks down a thread, no two the same length or the same distance apart.
    private static void Dashes<TCells>(in TCells cells, int thread)
        where TCells : ICellCanvas
    {
        int y = ThinFallShape.Top(thread) + RaggedEdge.Draw(thread, 421, 1, 3);
        while (y < ThinFallShape.Foot - 2)
        {
            int length = RaggedEdge.Draw((thread * 37) + y, 422, 2, 4);
            (_, int width) = ThinFallShape.Span(thread, y);
            int aside = RaggedEdge.Draw((thread * 37) + y, 423, 0, Math.Max(0, width - 3));
            for (int i = 0; i < length; i++)
            {
                (int left, _) = ThinFallShape.Span(thread, y + i);
                cells.Fill(left + aside, y + i, 1, 1, i < length - 1 ? s_white : s_waterLit);
            }

            y += length + RaggedEdge.Draw((thread * 37) + y, 424, 2, 4);
        }
    }

    private static void Pool<TCells>(in TCells cells)
        where TCells : ICellCanvas
    {
        for (int y = PoolTop; y <= PoolY + PoolRy; y++)
        {
            int dy = y - PoolY;
            int half = CellCanvasShapes.HalfWidth(dy, PoolRx, PoolRy);
            int within = dy == PoolRy ? 0 : CellCanvasShapes.HalfWidth(Math.Abs(dy) + 1, PoolRx, PoolRy) - 1;
            cells.Fill(PoolX - half, y, (half * 2) + 1, 1, s_waterDeep);
            if (within > 0)
            {
                cells.Fill(PoolX - within, y, (within * 2) + 1, 1, s_water);
            }
        }

        // Light on the near rim and on the ripples running out from the foam.
        cells.Fill(27, 29, 7, 1, s_waterLit);
        cells.Fill(46, 31, 8, 1, s_waterLit);
        cells.Fill(61, 28, 3, 1, s_waterLit);
        cells.Fill(31, 27, 8, 1, s_waterLit);
        cells.Fill(50, 28, 5, 1, s_waterLit);
        cells.Fill(40, 29, 7, 1, s_waterDeep);
    }

    // Three rounded lumps lit from the upper left, and spray thrown clear of them.
    private static void Foam<TCells>(in TCells cells)
        where TCells : ICellCanvas
    {
        foreach ((int x, int y, int rx, int ry) in s_foam)
        {
            for (int dy = -ry; dy <= ry && y + dy <= FoamFoot; dy++)
            {
                int half = CellCanvasShapes.HalfWidth(dy, rx, ry);
                for (int dx = -half; dx <= half; dx++)
                {
                    ColorRgba color = dx + (dy * 1.6f) < -1f ? s_white
                        : dy >= ry - 1 || ((dx / (float)rx) + (dy / (float)ry)) > 0.8f ? s_water
                        : s_waterLit;
                    cells.Fill(x + dx, y + dy, 1, 1, color);
                }
            }
        }

        cells.Fill(27, 19, 1, 1, s_waterLit);
        cells.Fill(31, 17, 1, 1, s_white);
        cells.Fill(55, 18, 1, 1, s_white);
        cells.Fill(59, 21, 1, 1, s_waterLit);
    }
}
