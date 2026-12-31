// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>The middle land of a descent: a winding river between forests.</summary>
internal sealed class RiverForestPainting : IFlightPainting
{
    private static readonly ColorRgba s_ground = new(0x4C, 0x8A, 0x56);
    private static readonly ColorRgba s_groundLight = new(0x76, 0xAC, 0x5C);
    private static readonly ColorRgba s_bank = new(0xD8, 0xC2, 0x86);
    private static readonly ColorRgba s_water = new(0x36, 0x82, 0xB4);
    private static readonly ColorRgba s_waterLight = new(0x8E, 0xD0, 0xE4);
    private static readonly ColorRgba s_shade = new(0x24, 0x4C, 0x52);
    private static readonly ColorRgba s_mid = new(0x34, 0x6E, 0x4A);
    private static readonly ColorRgba s_light = new(0x66, 0x9C, 0x4C);

    public void Paint(ICellCanvas canvas, in FlightView view)
    {
        SkyPalette palette = view.Palette;
        int top = view.Rows * 78 / 100;
        Ground(canvas, in view, top);
        River(canvas, in view, top);

        // Forests stand in clumps; rows farther down are painted later and overlap.
        for (int clump = 0; clump < 18; clump++)
        {
            int cx = (clump * view.Columns / 18) + CellHash.Range(clump, 71, -10, 10);
            int cy = top + 5 + (clump * 7 % 5 * (view.Rows - top - 8) / 5);
            int trees = CellHash.Range(clump, 72, 5, 12);
            for (int i = 0; i < trees; i++)
            {
                int x = cx + CellHash.Range((clump * 16) + i, 73, -15, 15);
                int y = cy + (i * 9 / trees) - 4;
                if (Math.Abs(x - Course(in view, top, y)) < 24)
                {
                    continue;
                }

                if ((clump % 3) == 0)
                {
                    CellTrees.Pine(canvas, x, y, CellHash.Range(i, clump, 8, 11), palette.Lit(s_shade), palette.Lit(s_mid));
                }
                else
                {
                    CellTrees.Round(canvas, x, y, CellHash.Range(i, clump, 3, 5), palette.Lit(s_shade), palette.Lit(s_mid), palette.Lit(s_light));
                }
            }
        }
    }

    private static int TopOf(int top, int x) => top - (int)(10 * CellNoise.At(x, 34, 81)) - (int)(3 * CellNoise.At(x, 9, 82)) + 5;

    private static int Course(in FlightView view, int top, int y)
    {
        float down = (y - top) / (float)Math.Max(1, view.Rows - top);
        return (int)(view.Columns * (0.42f - (0.18f * down) + (0.09f * MathF.Sin((down * 8.5f) + 0.6f))));
    }

    private static void Ground(ICellCanvas canvas, in FlightView view, int top)
    {
        SkyPalette palette = view.Palette;
        for (int x = -CellGrid.Margin; x < view.Columns + CellGrid.Margin; x++)
        {
            int edge = TopOf(top, x);
            canvas.Fill(x, edge, 1, view.Rows - edge, palette.Lit(s_ground, 0.06f));
            canvas.Fill(x, edge, 1, 2, palette.Lit(s_groundLight, 0.06f));
        }
    }

    private static void River(ICellCanvas canvas, in FlightView view, int top)
    {
        SkyPalette palette = view.Palette;
        for (int y = top - 2; y < view.Rows; y++)
        {
            float down = Math.Max(0f, (y - top) / (float)Math.Max(1, view.Rows - top));
            int half = 4 + (int)(12 * down);
            int centre = Course(in view, top, y);
            canvas.Span(centre - half - 2, centre + half + 3, y, palette.Lit(s_bank));
            canvas.Span(centre - half, centre + half + 1, y, palette.Lit(s_water));
            canvas.Span(centre - half, centre - half + 2, y, palette.Lit(s_shade));
            if (y % 5 == 0)
            {
                int glint = centre - (half / 2) + CellHash.Range(y, 83, 0, half);
                canvas.Span(glint, glint + 3, y, palette.Lit(s_waterLight));
            }
        }
    }
}
