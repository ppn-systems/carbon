// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>
/// The moon of the title and of the flight: a disc of three values with four craters, a rim of light on its upper left and
/// two dithered halos, cut to its phase. A full moon is the one the title always showed.
/// </summary>
internal static class MoonDisc
{
    private static readonly ColorRgba s_haloOuter = new(120, 140, 200, 20);
    private static readonly ColorRgba s_haloInner = new(132, 152, 208, 30);
    private static readonly ColorRgba s_light = new(236, 232, 214, 255);
    private static readonly ColorRgba s_mid = new(208, 208, 204, 255);
    private static readonly ColorRgba s_shade = new(166, 172, 194, 255);
    private static readonly ColorRgba s_rim = new(255, 250, 226, 255);
    private static readonly ColorRgba s_dark = new(44, 56, 96, 255);
    private static readonly ColorRgba s_crater = new(174, 178, 188, 255);
    private static readonly ColorRgba s_craterShade = new(146, 152, 176, 255);
    private static readonly (int X, int Y, int R)[] s_craters = [(-4, -4, 3), (4, 3, 4), (-5, 5, 2), (5, -6, 2)];
    private static readonly (int X, int Y)[] s_pocks = [(0, -9), (1, -8), (-9, 0), (-1, 1), (8, -1), (-2, 9), (0, 10), (2, -3)];

    /// <summary>
    /// Paints the moon around (cx, cy) with radius <paramref name="r"/>. <paramref name="warmth"/>, 0 to 1, turns it toward
    /// the gold it has low over the horizon.
    /// </summary>
    public static void Paint(ICellCanvas canvas, int cx, int cy, int r, MoonPhase phase, float warmth = 0f)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        float lit = LitShare(phase);
        PaintRing(canvas, cx, cy, r + 6, r + 13, s_haloOuter.WithAlphaFactor(lit), 0.6f);
        PaintRing(canvas, cx, cy, r, r + 6, s_haloInner.WithAlphaFactor(lit), 0.85f);

        for (int y = -r; y <= r; y++)
        {
            for (int x = -r; x <= r; x++)
            {
                if (!Inside(x, y, r))
                {
                    continue;
                }

                if (!IsLit(phase, x, y, r))
                {
                    canvas.Dot(cx + x, cy + y, s_dark);
                    continue;
                }

                // Lit from the upper left: the farther a cell is from that point, the lower its value, along curves.
                float lx = x + (r * 0.38f);
                float ly = y + (r * 0.38f);
                float far = MathF.Sqrt((lx * lx) + (ly * ly)) / r;
                ColorRgba color = far > 1.24f ? s_shade : far > 0.92f ? s_mid : s_light;
                if (x + y < -r / 2 && !Inside(x - 1, y - 1, r))
                {
                    color = s_rim;
                }

                canvas.Dot(cx + x, cy + y, Warm(color, warmth));
            }
        }

        foreach ((int x, int y, int radius) in s_craters)
        {
            if (!IsLit(phase, x, y, r))
            {
                continue;
            }

            // A crater: its near wall in shade, its floor lighter, a lit lip below.
            canvas.Ellipse(cx + x, cy + y, radius, radius - (radius / 3), Warm(s_craterShade, warmth));
            canvas.Ellipse(cx + x + 1, cy + y + 1, radius - 1, radius - 1 - (radius / 3), Warm(s_crater, warmth));
            canvas.Span(cx + x - 1, cx + x + 2, cy + y + radius - (radius / 3) + 1, Warm(s_light, warmth));
        }

        foreach ((int x, int y) in s_pocks)
        {
            if (IsLit(phase, x, y, r))
            {
                canvas.Dot(cx + x, cy + y, Warm(s_crater, warmth));
            }
        }
    }

    private static bool Inside(int x, int y, int r) => (x * x) + (y * y) <= (r * r) + (r / 2);

    // The lit side of each row ends at the terminator: a waning moon keeps its left, a waxing one its right.
    private static bool IsLit(MoonPhase phase, int x, int y, int r)
    {
        (float edge, bool right) = Terminator(phase);
        float half = MathF.Sqrt(Math.Max(0f, (r * r) + (r / 2) - (y * y)));
        return right ? x >= edge * half : -x >= edge * half;
    }

    private static (float Edge, bool Right) Terminator(MoonPhase phase) => phase switch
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

    // How much of the disc is lit, which is how much light its halo has.
    private static float LitShare(MoonPhase phase) => Math.Clamp((1f - Terminator(phase).Edge) * 0.5f, 0f, 1f);

    private static ColorRgba Warm(ColorRgba color, float warmth) => warmth <= 0f
        ? color
        : new ColorRgba(
            color.R,
            (byte)(color.G - (color.G * 0.18f * warmth)),
            (byte)(color.B - (color.B * 0.42f * warmth)),
            color.A);

    private static void PaintRing(ICellCanvas canvas, int cx, int cy, int inner, int outer, ColorRgba color, float coverage)
    {
        for (int y = -outer; y <= outer; y++)
        {
            for (int x = -outer; x <= outer; x++)
            {
                float d = MathF.Sqrt((x * x) + (y * y));
                if (d > inner - 1f && d <= outer)
                {
                    // Solid near the disc, thinning to nothing at the edge.
                    float fade = (outer - d) / (outer - inner);
                    if (CellCanvasShapes.Dither(x, y, coverage * MathF.Min(1f, fade * 1.6f)))
                    {
                        canvas.Dot(cx + x, cy + y, color);
                    }
                }
            }
        }
    }
}
