// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>The moon: a disc of three values with four craters, a rim of light on its upper left and two dithered halos.</summary>
internal sealed class MoonPainter : IScenePainting
{
    private static readonly ColorRgba s_haloOuter = new(120, 140, 200, 20);
    private static readonly ColorRgba s_haloInner = new(132, 152, 208, 30);
    private static readonly ColorRgba s_light = new(236, 232, 214, 255);
    private static readonly ColorRgba s_mid = new(208, 208, 204, 255);
    private static readonly ColorRgba s_shade = new(166, 172, 194, 255);
    private static readonly ColorRgba s_rim = new(255, 250, 226, 255);
    private static readonly ColorRgba s_crater = new(174, 178, 188, 255);
    private static readonly ColorRgba s_craterShade = new(146, 152, 176, 255);
    private static readonly (int X, int Y, int R)[] s_craters = [(-4, -4, 3), (4, 3, 4), (-5, 5, 2), (5, -6, 2)];
    private static readonly (int X, int Y)[] s_pocks = [(0, -9), (1, -8), (-9, 0), (-1, 1), (8, -1), (-2, 9), (0, 10), (2, -3)];

    public void Paint(ICellCanvas canvas, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int cx = layout.MoonX;
        int cy = layout.MoonY;
        int r = layout.MoonRadius;
        PaintRing(canvas, cx, cy, r + 6, r + 13, s_haloOuter, 0.6f);
        PaintRing(canvas, cx, cy, r, r + 6, s_haloInner, 0.85f);

        for (int y = -r; y <= r; y++)
        {
            for (int x = -r; x <= r; x++)
            {
                if (!Inside(x, y, r))
                {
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

                canvas.Dot(cx + x, cy + y, color);
            }
        }

        foreach ((int x, int y, int radius) in s_craters)
        {
            // A crater: its near wall in shade, its floor lighter, a lit lip below.
            canvas.Ellipse(cx + x, cy + y, radius, radius - (radius / 3), s_craterShade);
            canvas.Ellipse(cx + x + 1, cy + y + 1, radius - 1, radius - 1 - (radius / 3), s_crater);
            canvas.Span(cx + x - 1, cx + x + 2, cy + y + radius - (radius / 3) + 1, s_light);
        }

        foreach ((int x, int y) in s_pocks)
        {
            canvas.Dot(cx + x, cy + y, s_crater);
        }
    }

    private static bool Inside(int x, int y, int r) => (x * x) + (y * y) <= (r * r) + (r / 2);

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
