// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>
/// The small floating islands far off: a flat top with a few trees and a rock that narrows below, in two values taken far
/// into the hour's haze.
/// </summary>
internal static class DistantIslandPainter
{
    private const float Haze = 0.46f;

    private static readonly ColorRgba s_top = new(0x6E, 0xB0, 0x5E);
    private static readonly ColorRgba s_rock = new(0x66, 0x4E, 0x6E);
    private static readonly ColorRgba s_water = new(0xD8, 0xF0, 0xFF);

    // Each row of an island from its top, as the columns it reaches to the left and right of the middle: ragged, with a
    // point that stands off the middle. Pines stand at the given columns; water falls from one.
    private static readonly IslandForm[] s_forms =
    [
        new(
            [(17, 19), (20, 21), (19, 20), (17, 18), (17, 14), (13, 15), (12, 10), (11, 10), (7, 9), (8, 5), (4, 6), (2, 5), (1, 3), (-1, 3)],
            [(-12, 7), (-8, 10), (-3, 6), (10, 8), (14, 5)],
            5),
        new(
            [(10, 11), (12, 13), (11, 11), (11, 8), (7, 9), (7, 4), (3, 5), (3, 2), (0, 2)],
            [(-6, 6), (3, 8), (7, 5)],
            -4),
    ];

    public static void Paint(ICellCanvas canvas, in FlightView view, float travel, bool ascending)
    {
        for (int i = 0; i < DistantIslandPath.Count; i++)
        {
            Vector2 at = DistantIslandPath.Place(in view, i, travel, ascending);
            IslandForm form = s_forms[i];
            int x = (int)MathF.Floor(at.X);
            int y = (int)MathF.Floor(at.Y);
            ColorRgba top = SkyHaze.At(in view, view.Palette.Lit(s_top), y, Haze);
            ColorRgba rock = SkyHaze.At(in view, view.Palette.Lit(s_rock), y, Haze);
            ColorRgba water = SkyHaze.At(in view, view.Palette.Lit(s_water), y, Haze);
            foreach ((int offset, int height) in form.Pines)
            {
                for (int row = 0; row < height; row++)
                {
                    int half = (row + 1) / 3;
                    canvas.Span(x + offset - half, x + offset + half + 1, y - height + row, top);
                }
            }

            for (int row = 0; row < form.Rows.Length; row++)
            {
                (int left, int right) = form.Rows[row];
                canvas.Span(x - left, x + right + 1, y + row, row < 2 ? top : rock);
                if (row >= 2)
                {
                    // The light falls from the upper left: the left third of the rock takes the top's colour.
                    canvas.Span(x - left, x - left + Math.Max(1, (left + right) / 5), y + row, top);
                }
            }

            // A thread of water in broken lengths, ending a little below the rock's point.
            for (int drop = 2; drop < form.Rows.Length - 2; drop += 4)
            {
                canvas.Fill(x + form.Water, y + drop, 1, 3, water);
            }
        }
    }

    private readonly record struct IslandForm((int Left, int Right)[] Rows, (int Column, int Height)[] Pines, int Water);
}
