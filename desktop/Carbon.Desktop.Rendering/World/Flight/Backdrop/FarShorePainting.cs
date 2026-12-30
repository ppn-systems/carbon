// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>The farthest land of a descent: two ranges of mountains and a coast with the sea beside it.</summary>
internal sealed class FarShorePainting : IFlightPainting
{
    private static readonly ColorRgba s_peak = new(0x6A, 0x72, 0xA8);
    private static readonly ColorRgba s_peakLight = new(0x9C, 0x96, 0xB8);
    private static readonly ColorRgba s_snow = new(0xF2, 0xF0, 0xF4);
    private static readonly ColorRgba s_snowShade = new(0xA8, 0xB4, 0xDA);
    private static readonly ColorRgba s_hill = new(0x3E, 0x6E, 0x78);
    private static readonly ColorRgba s_hillLight = new(0x54, 0x8A, 0x7C);
    private static readonly ColorRgba s_plain = new(0x5E, 0x9A, 0x6E);
    private static readonly ColorRgba s_plainLight = new(0x86, 0xB8, 0x70);
    private static readonly ColorRgba s_sand = new(0xE8, 0xD2, 0x9A);
    private static readonly ColorRgba s_sea = new(0x2E, 0x76, 0xAA);
    private static readonly ColorRgba s_seaFar = new(0x58, 0x9E, 0xC0);
    private static readonly ColorRgba s_glint = new(0xC8, 0xEC, 0xF0);

    public void Paint(ICellCanvas canvas, in FlightView view)
    {
        int horizon = view.Rows * 70 / 100;
        Peaks(canvas, in view, horizon);
        Hills(canvas, in view, horizon);
        Shore(canvas, in view, horizon);
    }

    private static void Peaks(ICellCanvas canvas, in FlightView view, int horizon)
    {
        SkyPalette palette = view.Palette;
        int tall = view.Rows * 17 / 100;
        for (int x = -CellGrid.Margin; x < view.Columns + CellGrid.Margin; x++)
        {
            int top = horizon - PeakAt(x, tall);
            bool facing = PeakAt(x + 3, tall) > PeakAt(x - 3, tall); // a slope that climbs to the right faces the light
            canvas.Fill(x, top, 1, horizon - top, palette.Lit(facing ? s_peakLight : s_peak, 0.34f));
            int snow = horizon - (tall * 68 / 100) - top + (int)(5 * CellNoise.At(x, 6, 13)) - 2;
            if (snow > 0)
            {
                canvas.Fill(x, top, 1, snow, palette.Lit(facing ? s_snow : s_snowShade, 0.14f));
            }
        }
    }

    private static int PeakAt(int x, int tall)
    {
        float coarse = CellNoise.At(x, 46, 11);
        return (int)(tall * ((coarse * coarse) + (0.22f * CellNoise.At(x, 15, 12))));
    }

    private static void Hills(ICellCanvas canvas, in FlightView view, int horizon)
    {
        SkyPalette palette = view.Palette;
        int before = horizon;
        for (int x = -CellGrid.Margin; x < view.Columns + CellGrid.Margin; x++)
        {
            int top = horizon - 4 - (int)(view.Rows * 0.05f * CellNoise.At(x, 30, 21)) - (int)(3 * CellNoise.At(x, 7, 22));
            canvas.Fill(x, top, 1, view.Rows - top, palette.Lit(s_hill, 0.24f));
            if (top <= before)
            {
                canvas.Fill(x, top, 1, 3, palette.Lit(s_hillLight, 0.2f));
            }

            before = top;
        }
    }

    // The plain runs down from the hills; the sea takes its right side behind a beach.
    private static void Shore(ICellCanvas canvas, in FlightView view, int horizon)
    {
        SkyPalette palette = view.Palette;
        int right = view.Columns + CellGrid.Margin;
        for (int y = horizon; y < view.Rows; y++)
        {
            float down = (y - horizon) / (float)(view.Rows - horizon);
            int coast = (int)(view.Columns * (0.70f - (0.12f * down))) + (int)(20 * CellNoise.At(y, 9, 31)) - 10;
            canvas.Span(-CellGrid.Margin, coast, y, palette.Lit(s_plain, 0.14f * (1f - down)));
            canvas.Span(coast, coast + 4, y, palette.Lit(s_sand, 0.1f));
            canvas.Span(coast + 4, right, y, palette.Lit(down < 0.25f ? s_seaFar : s_sea, 0.1f));
            canvas.Span(coast + 4, coast + 6, y, palette.Lit(s_glint));
            if (y % 4 == 1)
            {
                for (int i = 0; i < 4; i++)
                {
                    int x = coast + 8 + CellHash.Range(y, i + 40, 0, Math.Max(1, right - coast - 12));
                    canvas.Span(x, x + 2 + CellHash.Range(y, i + 50, 0, 4), y, palette.Lit(s_glint, 0.3f));
                }
            }
        }

        // Fields lie on the plain in long patches.
        for (int i = 0; i < 26; i++)
        {
            int x = CellHash.Range(i, 61, 0, view.Columns * 55 / 100);
            int y = horizon + 2 + CellHash.Range(i, 62, 0, Math.Max(1, view.Rows - horizon - 4));
            int width = CellHash.Range(i, 63, 8, 24);
            canvas.Fill(x, y, width, 2, palette.Lit(s_plainLight, 0.12f));
            canvas.Fill(x + 3, y + 2, width, 1, palette.Lit(s_hill, 0.12f));
        }
    }
}
