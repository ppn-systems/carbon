// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Economy.Smelting;

/// <summary>The pixel flame of the furnace: lit rows rise with the fuel left, over an ember bed.</summary>
internal static class FurnaceFlame
{
    // 10 x 10 (rows top to bottom): '.' empty, 'o' outer, 'm' middle, 'c' core, 'e' the ember bed.
    private static readonly string[] s_cells =
    [
        "....o.....",
        "....oo....",
        "...oomo.o.",
        "..oommo.oo",
        "..ommmoomo",
        ".oommcmmo.",
        ".omccccmo.",
        ".omccccmo.",
        "..ommmmo..",
        ".eeeeeeee.",
    ];

    private static readonly ColorRgba s_outer = new(234, 88, 12, 255);
    private static readonly ColorRgba s_middle = new(251, 146, 60, 255);
    private static readonly ColorRgba s_core = new(254, 240, 138, 255);
    private static readonly ColorRgba s_cold = new(58, 50, 46, 255);
    private static readonly ColorRgba s_ember = new(185, 28, 28, 255);
    private static readonly ColorRgba s_emberHot = new(249, 115, 22, 255);
    private static readonly ColorRgba s_ash = new(82, 76, 72, 255);

    /// <summary>
    /// Draws the flame in <paramref name="box"/>, lit up to <paramref name="share"/> of its height. The ember bed glows while
    /// <paramref name="embers"/> and is ash when the furnace is cold and empty.
    /// </summary>
    public static void Draw(GeometryBatch batch, in RectangleF box, float share, bool embers)
    {
        ArgumentNullException.ThrowIfNull(batch);
        int flameRows = s_cells.Length - 1;
        float side = MathF.Floor(box.Width / s_cells[0].Length);
        int litRows = (int)MathF.Ceiling(Math.Clamp(share, 0f, 1f) * flameRows);
        for (int row = 0; row < s_cells.Length; row++)
        {
            bool lit = flameRows - row <= litRows;
            string line = s_cells[row];
            for (int column = 0; column < line.Length; column++)
            {
                char cell = line[column];
                if (cell == '.')
                {
                    continue;
                }

                ColorRgba color = cell == 'e'
                    ? (embers ? ((column & 1) == 0 ? s_ember : s_emberHot) : s_ash)
                    : !lit ? s_cold : cell switch
                    {
                        'c' => s_core,
                        'm' => s_middle,
                        _ => s_outer,
                    };
                batch.FillRectangle(new RectangleF(box.X + (column * side), box.Y + (row * side), side, side), color);
            }
        }
    }
}
