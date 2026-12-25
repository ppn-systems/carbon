// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// The sky: six bands joined by dither, a sun with a ring of dither by day and at dawn and dusk, at night the moon by its
/// phase and stars in groups.
/// </summary>
internal sealed class SkyPainting : IFlightPainting
{
    private static readonly ColorRgba s_sunCore = new(0xFF, 0xF8, 0xD0);
    private static readonly ColorRgba s_sunRim = new(0xFF, 0xDA, 0x72);
    private static readonly ColorRgba s_sunLow = new(0xFF, 0x9A, 0x50);
    private static readonly ColorRgba s_moonLight = new(0xF0, 0xF4, 0xFF);
    private static readonly ColorRgba s_moonShade = new(0xA8, 0xB4, 0xDC);
    private static readonly ColorRgba s_moonDark = new(0x2C, 0x38, 0x60);
    private static readonly ColorRgba s_star = new(0xEA, 0xF0, 0xFF);
    private static readonly ColorRgba s_starFaint = new(0x8C, 0x9C, 0xD0);

    public void Paint(ICellCanvas canvas, in FlightView view)
    {
        Bands(canvas, in view);
        if (view.Palette == SkyPalette.Night)
        {
            Stars(canvas, in view);
            Moon(canvas, view.Columns * 17 / 100, view.Rows * 22 / 100, view.Moon);
        }
        else if (view.Palette != SkyPalette.Rain)
        {
            bool low = view.Palette == SkyPalette.Twilight;
            Sun(canvas, view.Columns * 17 / 100, view.Rows * (low ? 46 : 20) / 100, low);
        }
    }

    // One run of equal cells at a time.
    private static void Bands(ICellCanvas canvas, in FlightView view)
    {
        for (int y = 0; y < view.Rows; y++)
        {
            int start = -CellGrid.Margin;
            int band = SkyBands.At(start, y, view.Rows);
            for (int x = start + 1; x <= view.Columns + CellGrid.Margin; x++)
            {
                int next = x < view.Columns + CellGrid.Margin ? SkyBands.At(x, y, view.Rows) : -1;
                if (next != band)
                {
                    canvas.Span(start, x, y, view.Palette.Sky(band));
                    start = x;
                    band = next;
                }
            }
        }
    }

    private static void Sun(ICellCanvas canvas, int cx, int cy, bool low)
    {
        ColorRgba rim = low ? s_sunLow : s_sunRim;
        for (int dy = -20; dy <= 20; dy++)
        {
            for (int dx = -20; dx <= 20; dx++)
            {
                float far = MathF.Sqrt((dx * dx) + (dy * dy));
                if (far > 11.5f && far < 19.5f && CellCanvasShapes.Dither(cx + dx, cy + dy, (19.5f - far) / 13f))
                {
                    canvas.Dot(cx + dx, cy + dy, rim.WithAlpha(170));
                }
            }
        }

        canvas.Ellipse(cx, cy, 10, 10, rim);
        canvas.Ellipse(cx - 1, cy - 1, 8, 8, s_sunCore);
        canvas.Fill(cx - 5, cy - 6, 3, 2, ColorRgba.White);
    }

    private static void Moon(ICellCanvas canvas, int cx, int cy, MoonPhase phase)
    {
        const int Radius = 10;
        for (int dy = -18; dy <= 18; dy++)
        {
            for (int dx = -18; dx <= 18; dx++)
            {
                float far = MathF.Sqrt((dx * dx) + (dy * dy));
                if (far > 11.5f && far < 17.5f && CellCanvasShapes.Dither(cx + dx, cy + dy, (17.5f - far) / 16f))
                {
                    canvas.Dot(cx + dx, cy + dy, s_moonShade.WithAlpha(110));
                }
            }
        }

        for (int dy = -Radius; dy <= Radius; dy++)
        {
            int half = CellCanvasShapes.HalfWidth(dy, Radius, Radius);
            for (int dx = -half; dx <= half; dx++)
            {
                bool lit = IsLit(phase, dx, half);
                ColorRgba color = !lit ? s_moonDark : dx + dy > 6 ? s_moonShade : s_moonLight;
                canvas.Dot(cx + dx, cy + dy, color);
            }
        }

        foreach ((int x, int y, int r) in (ReadOnlySpan<(int, int, int)>)[(-4, -3, 2), (3, 2, 3), (-2, 5, 1), (4, -5, 1)])
        {
            if (IsLit(phase, x, CellCanvasShapes.HalfWidth(y, Radius, Radius)))
            {
                canvas.Ellipse(cx + x, cy + y, r, r, s_moonShade);
            }
        }
    }

    // The lit side of each row ends at the terminator: the moon wanes from the right and waxes from the right.
    private static bool IsLit(MoonPhase phase, int dx, int half)
    {
        (float edge, bool right) = phase switch
        {
            MoonPhase.WaningGibbous => (-0.5f, false),
            MoonPhase.LastQuarter => (0f, false),
            MoonPhase.WaningCrescent => (0.55f, false),
            MoonPhase.NewMoon => (1.1f, true),
            MoonPhase.WaxingCrescent => (0.55f, true),
            MoonPhase.FirstQuarter => (0f, true),
            MoonPhase.WaxingGibbous => (-0.5f, true),
            MoonPhase.FullMoon or _ => (-1.1f, true),
        };
        return right ? dx >= edge * half : -dx >= edge * half;
    }

    // Stars stand in groups, with dark sky between them.
    private static void Stars(ICellCanvas canvas, in FlightView view)
    {
        for (int group = 0; group < 16; group++)
        {
            int cx = CellHash.Range(group, 1, 0, view.Columns);
            int cy = CellHash.Range(group, 2, 4, view.Rows * 60 / 100);
            int stars = CellHash.Range(group, 3, 3, 9);
            for (int i = 0; i < stars; i++)
            {
                int x = cx + CellHash.Range((group * 16) + i, 4, -22, 22);
                int y = cy + CellHash.Range((group * 16) + i, 5, -14, 14);
                canvas.Dot(x, y, i < 2 ? s_star : s_starFaint);
                if (i == 0)
                {
                    canvas.Fill(x - 1, y, 3, 1, s_starFaint);
                    canvas.Fill(x, y - 1, 1, 3, s_starFaint);
                    canvas.Dot(x, y, s_star);
                }
            }
        }
    }
}
