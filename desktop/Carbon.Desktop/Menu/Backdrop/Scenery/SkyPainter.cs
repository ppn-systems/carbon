// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Ui.Menu;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>
/// The sky in six bands joined by two rows of ordered dither, and the water under the horizon that mirrors it. At dusk
/// the lowest bands are warm toward both sides; the middle stays dim.
/// </summary>
internal sealed class SkyPainter(bool dusk) : IScenePainting
{
    private const int Bands = 6;
    private const int WarmFadeCells = 84;
    private const int WarmSteps = 7;
    private static readonly ColorRgba[] s_night =
    [
        new(10, 16, 36, 255), new(13, 20, 43, 255), new(17, 25, 51, 255),
        new(22, 31, 60, 255), new(28, 39, 70, 255), new(36, 48, 78, 255),
    ];

    private static readonly ColorRgba[] s_duskAside =
    [
        new(12, 17, 40, 255), new(18, 22, 50, 255), new(29, 29, 62, 255),
        new(55, 42, 72, 255), new(90, 63, 78, 255), new(138, 90, 72, 255),
    ];

    private static readonly ColorRgba[] s_duskCalm =
    [
        new(12, 17, 40, 255), new(17, 22, 49, 255), new(24, 28, 58, 255),
        new(33, 34, 64, 255), new(44, 42, 68, 255), new(52, 46, 66, 255),
    ];

    private static readonly float[] s_ends = [0.20f, 0.37f, 0.52f, 0.67f, 0.83f, 1f];

    public void Paint(ICellCanvas canvas, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int horizon = layout.Horizon;
        this.PaintBands(canvas, layout, 0, horizon, mirrored: false);
        this.PaintBands(canvas, layout, horizon, layout.Rows - horizon, mirrored: true);
    }

    private void PaintBands(ICellCanvas canvas, SceneLayout layout, int top, int height, bool mirrored)
    {
        int reach = mirrored ? layout.Horizon / 2 : height;
        int start = 0;
        for (int band = 0; band < Bands; band++)
        {
            int from = mirrored ? Bands - 1 - band : band;
            int end = mirrored
                ? (int)(reach * (1f - (from == 0 ? 0f : s_ends[from - 1])))
                : (int)(height * s_ends[from]);
            if (mirrored && band == Bands - 1)
            {
                end = height;
            }

            end = Math.Min(end, height);
            for (int y = start; y < end; y++)
            {
                this.PaintRow(canvas, layout, top + y, from, mirrored, 0f);
            }

            // The rows before the next band carry it in a growing share of their cells. The warm colours of dusk
            // differ more, so more rows join them.
            int next = mirrored ? from - 1 : from + 1;
            if (next is >= 0 and < Bands)
            {
                int rows = !dusk ? 2 : Math.Max(from, next) >= 4 ? 6 : 3;
                for (int k = 0; k < rows; k++)
                {
                    if (end - rows + k >= start)
                    {
                        this.PaintRow(canvas, layout, top + end - rows + k, next, mirrored, 0.5f * (k + 1) / rows);
                    }
                }
            }

            start = end;
        }
    }

    // A whole row in one colour of a band, or, with a coverage, only the dithered cells of it.
    private void PaintRow(ICellCanvas canvas, SceneLayout layout, int y, int band, bool mirrored, float coverage)
    {
        int x = layout.Left;
        while (x < layout.Right)
        {
            ColorRgba color = this.ColorAt(layout, x, y, band, mirrored);
            if (coverage > 0f)
            {
                if (CellCanvasShapes.Dither(x, y, coverage))
                {
                    canvas.Dot(x, y, color);
                }

                x++;
                continue;
            }

            int end = x + 1;
            while (end < layout.Right && this.ColorAt(layout, end, y, band, mirrored) == color)
            {
                end++;
            }

            canvas.Span(x, end, y, color);
            x = end;
        }
    }

    private ColorRgba ColorAt(SceneLayout layout, int x, int y, int band, bool mirrored)
    {
        ColorRgba color;
        if (!dusk)
        {
            color = s_night[band];
        }
        else if (mirrored)
        {
            // The water keeps the dim colours: the warm band mirrored reads as a line drawn across the lake.
            color = s_duskCalm[band];
        }
        else
        {
            // Warmth grows from the middle outward in small dithered steps, so no edge shows.
            float warmth = Math.Min(1f, layout.Aside(x) / (float)WarmFadeCells) * WarmSteps;
            int step = (int)warmth + (CellCanvasShapes.Dither(x, y, warmth - (int)warmth) ? 1 : 0);
            color = MenuPalette.MixRounded(s_duskCalm[band], s_duskAside[band], step / (float)WarmSteps);
        }

        return mirrored ? Darken(color) : color;
    }

    private static ColorRgba Darken(ColorRgba c) => new((byte)(c.R * 0.54f), (byte)(c.G * 0.62f), (byte)(c.B * 0.76f), 255);
}
