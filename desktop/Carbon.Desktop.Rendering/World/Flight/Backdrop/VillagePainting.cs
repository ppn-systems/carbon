// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>The nearest land of a descent: a village of roofs one can tell apart, with its paths and trees.</summary>
internal sealed class VillagePainting : IFlightPainting
{
    private static readonly ColorRgba s_ground = new(0x6A, 0xA2, 0x54);
    private static readonly ColorRgba s_groundLight = new(0x98, 0xC2, 0x5E);
    private static readonly ColorRgba s_groundShade = new(0x4E, 0x84, 0x52);
    private static readonly ColorRgba s_path = new(0xD2, 0xB0, 0x7C);
    private static readonly ColorRgba s_pathShade = new(0xA4, 0x80, 0x68);
    private static readonly ColorRgba s_shade = new(0x2A, 0x58, 0x4E);
    private static readonly ColorRgba s_mid = new(0x44, 0x82, 0x48);
    private static readonly ColorRgba s_light = new(0x86, 0xB4, 0x4C);
    private static readonly ColorRgba s_fence = new(0x8A, 0x62, 0x44);

    // Column as a share of the width, rows above the lower edge, width, wall height and roof of each house.
    private static readonly (float Column, int Up, int Width, int Wall, int Roof)[] s_houses =
    [
        (0.08f, 18, 17, 9, 2), (0.19f, 8, 21, 11, 0), (0.33f, 22, 15, 8, 1), (0.47f, 9, 19, 10, 2),
        (0.60f, 20, 23, 12, 0), (0.71f, 7, 17, 9, 1), (0.82f, 19, 19, 10, 0), (0.93f, 9, 15, 8, 2),
    ];

    public void Paint(ICellCanvas canvas, in FlightView view)
    {
        SkyPalette palette = view.Palette;
        int top = view.Rows - 34;
        Ground(canvas, in view, top);
        Paths(canvas, in view);
        for (int i = 0; i < 22; i++)
        {
            int x = (i * view.Columns / 22) + CellHash.Range(i, 91, -6, 6);
            CellTrees.Round(canvas, x, top + CellHash.Range(i, 92, 4, 14), CellHash.Range(i, 93, 3, 4), palette.Lit(s_shade), palette.Lit(s_mid), palette.Lit(s_light));
        }

        // The back row first, so the front roofs overlap it.
        for (int pass = 0; pass < 2; pass++)
        {
            foreach ((float column, int up, int width, int wall, int roof) in s_houses)
            {
                if ((up > 14) == (pass == 0))
                {
                    RoofColors colors = roof == 0 ? RoofColors.Tile : roof == 1 ? RoofColors.Slate : RoofColors.Thatch;
                    CellHouse.Paint(canvas, in view, (int)(view.Columns * column) - (width / 2), view.Rows - up, width, wall, colors);
                }
            }
        }

        Fence(canvas, in view);
    }

    private static void Ground(ICellCanvas canvas, in FlightView view, int top)
    {
        SkyPalette palette = view.Palette;
        for (int x = -CellGrid.Margin; x < view.Columns + CellGrid.Margin; x++)
        {
            int edge = top - (int)(8 * CellNoise.At(x, 28, 94)) + 4;
            canvas.Fill(x, edge, 1, view.Rows - edge, palette.Lit(s_ground));
            canvas.Fill(x, edge, 1, 2, palette.Lit(s_groundLight));
        }

        for (int i = 0; i < 30; i++)
        {
            int x = CellHash.Range(i, 95, 0, view.Columns);
            int y = view.Rows - CellHash.Range(i, 96, 2, 28);
            canvas.Fill(x, y, CellHash.Range(i, 97, 3, 9), 1, palette.Lit(i % 2 == 0 ? s_groundLight : s_groundShade));
        }
    }

    // A road along the village and a lane that leads down to it from between the houses.
    private static void Paths(ICellCanvas canvas, in FlightView view)
    {
        SkyPalette palette = view.Palette;
        for (int x = -CellGrid.Margin; x < view.Columns + CellGrid.Margin; x++)
        {
            int y = view.Rows - 6 + (int)(4 * MathF.Sin(x * 0.028f));
            canvas.Fill(x, y, 1, 4, palette.Lit(s_path));
            canvas.Fill(x, y + 3, 1, 1, palette.Lit(s_pathShade));
        }

        for (int step = 0; step < 34; step++)
        {
            int x = (view.Columns * 40 / 100) + (int)(10 * MathF.Sin(step * 0.16f)) + (step / 4);
            int y = view.Rows - 4 - step;
            canvas.Fill(x, y, 4 - (step / 14), 1, palette.Lit(s_path));
        }
    }

    private static void Fence(ICellCanvas canvas, in FlightView view)
    {
        ColorRgba wood = view.Palette.Lit(s_fence);
        for (int x = view.Columns * 24 / 100; x < view.Columns * 38 / 100; x++)
        {
            canvas.Fill(x, view.Rows - 9, 1, 1, wood);
            if (x % 4 == 0)
            {
                canvas.Fill(x, view.Rows - 11, 1, 4, wood);
            }
        }
    }
}
