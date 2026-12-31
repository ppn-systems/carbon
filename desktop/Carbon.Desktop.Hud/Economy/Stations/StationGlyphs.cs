// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Economy.Stations;

/// <summary>The pixel icons of the switch, 11 by 11: a hammer to craft, an anvil with a spark to enhance, a wrench to repair.</summary>
internal static class StationGlyphs
{
    private const int Cells = 11;

    // '.' empty, '#' body, '+' highlight.
    private static readonly string[][] s_glyphs =
    [
        [ // Craft: a hammer with a wooden handle.
            "...........",
            ".########..",
            "##########.",
            "##########.",
            ".########..",
            "....++.....",
            "....++.....",
            "....++.....",
            "....++.....",
            "....++.....",
            "...........",
        ],
        [ // Enhance: an anvil under a rising spark.
            "......+....",
            ".....+++...",
            "......+....",
            "...........",
            "##########.",
            ".########..",
            "....###....",
            "....###....",
            "..#######..",
            ".#########.",
            "...........",
        ],
        [ // Repair: a wrench.
            "......##...",
            ".....##....",
            ".....##..##",
            ".....#####.",
            ".....####..",
            "....###....",
            "...###.....",
            "..###......",
            ".###.......",
            "###........",
            ".#.........",
        ],
    ];

    /// <summary>Draws the icon of <paramref name="screen"/> centred in <paramref name="rect"/>, outlined in dark.</summary>
    public static void Draw(GeometryBatch batch, StationScreen screen, in RectangleF rect, ColorRgba color, ColorRgba highlight)
    {
        ArgumentNullException.ThrowIfNull(batch);
        string[] rows = s_glyphs[(int)screen];
        float cell = MathF.Floor(MathF.Min(rect.Width, rect.Height) / (Cells + 2));
        float x0 = MathF.Floor(rect.X + ((rect.Width - (Cells * cell)) * 0.5f));
        float y0 = MathF.Floor(rect.Y + ((rect.Height - (Cells * cell)) * 0.5f));
        for (int pass = 0; pass < 2; pass++)
        {
            float grow = pass == 0 ? MathF.Max(1f, MathF.Floor(cell * 0.5f)) : 0f;
            for (int r = 0; r < Cells; r++)
            {
                for (int c = 0; c < Cells; c++)
                {
                    char px = rows[r][c];
                    if (px == '.')
                    {
                        continue;
                    }

                    ColorRgba fill = pass == 0 ? UiPalette.TextOutline : px == '+' ? highlight : color;
                    batch.FillRectangle(new RectangleF(x0 + (c * cell) - grow, y0 + (r * cell) - grow, cell + (2f * grow), cell + (2f * grow)), fill);
                }
            }
        }
    }
}
