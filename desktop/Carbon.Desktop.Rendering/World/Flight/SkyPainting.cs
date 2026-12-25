// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// The sky: six bands joined by dither, and where the clock puts them (<see cref="CelestialPath"/>) a sun with a ring of
/// dither by day and at dawn and dusk, or at night the moon by its phase (<see cref="MoonDisc"/>) among stars in groups.
/// </summary>
internal sealed class SkyPainting : IFlightPainting
{
    private static readonly ColorRgba s_sunCore = new(0xFF, 0xF8, 0xD0);
    private static readonly ColorRgba s_sunRim = new(0xFF, 0xDA, 0x72);
    private static readonly ColorRgba s_sunLow = new(0xFF, 0x8C, 0x48);
    private static readonly ColorRgba s_sunWarm = new(0xFF, 0xD0, 0x86);
    private const int MoonRadius = 13;
    public void Paint(ICellCanvas canvas, in FlightView view)
    {
        Bands(canvas, in view);
        if (view.Palette == SkyPalette.Night)
        {
            Stars(canvas, in view);
            Vector2 place = CelestialPath.Moon(view.Hour);
            MoonDisc.Paint(canvas, Column(in view, place), Row(in view, place), MoonRadius, view.Moon, CelestialPath.Lowness(place));
        }
        else if (view.Palette != SkyPalette.Rain)
        {
            Vector2 place = CelestialPath.Sun(view.Hour);
            Sun(canvas, Column(in view, place), Row(in view, place), CelestialPath.Lowness(place));
        }
    }

    private static int Column(in FlightView view, Vector2 place) => (int)MathF.Round(place.X * view.Columns);

    private static int Row(in FlightView view, Vector2 place) => (int)MathF.Round(place.Y * view.Rows);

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

    // The nearer the horizon, the deeper its gold and the wider its glow.
    private static void Sun(ICellCanvas canvas, int cx, int cy, float low)
    {
        ColorRgba rim = Blend(s_sunRim, s_sunLow, low);
        ColorRgba core = Blend(s_sunCore, s_sunWarm, low);
        float reach = 19.5f + (8f * low);
        int spread = (int)reach;
        for (int dy = -spread; dy <= spread; dy++)
        {
            for (int dx = -spread; dx <= spread; dx++)
            {
                float far = MathF.Sqrt((dx * dx) + (dy * dy));
                if (far > 11.5f && far < reach && CellCanvasShapes.Dither(cx + dx, cy + dy, (reach - far) / (reach - 6.5f)))
                {
                    canvas.Dot(cx + dx, cy + dy, rim.WithAlpha(160));
                }
            }
        }

        canvas.Ellipse(cx, cy, 10, 10, rim);
        canvas.Ellipse(cx - 1, cy - 1, 8, 8, core);
        canvas.Fill(cx - 5, cy - 6, 3, 2, ColorRgba.White);
    }

    private static ColorRgba Blend(ColorRgba from, ColorRgba to, float share) => new(
        (byte)(from.R + ((to.R - from.R) * share)),
        (byte)(from.G + ((to.G - from.G) * share)),
        (byte)(from.B + ((to.B - from.B) * share)),
        from.A);

    private static void Stars(ICellCanvas canvas, in FlightView view)
    {
        for (int i = 0; i < FlightStarField.Count; i++)
        {
            if (FlightStarField.TryPlace(in view, i, out FlightStar star) && !star.Twinkles)
            {
                StarCells.Draw(canvas, star.X, star.Y, star.Size, i % 4 == 0, 1f);
            }
        }
    }
}
