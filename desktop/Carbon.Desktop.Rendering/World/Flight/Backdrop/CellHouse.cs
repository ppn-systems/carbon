// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>A house seen from the air: a gabled roof, a wall with windows that are lit at night, and a chimney.</summary>
internal static class CellHouse
{
    private static readonly ColorRgba s_outline = new(0x1A, 0x1C, 0x2C);
    private static readonly ColorRgba s_lit = new(0xFF, 0xD2, 0x6A);
    private static readonly ColorRgba s_glass = new(0x3C, 0x54, 0x7C);
    private static readonly ColorRgba s_door = new(0x6E, 0x43, 0x30);
    private static readonly ColorRgba s_wall = new(0xEA, 0xD8, 0xB4);
    private static readonly ColorRgba s_wallShade = new(0xB4, 0x98, 0x8C);
    private static readonly ColorRgba s_stone = new(0x9A, 0x8C, 0x90);

    /// <summary>
    /// Paints a house <paramref name="width"/> cells wide whose wall stands on row <paramref name="baseRow"/> and starts at
    /// column <paramref name="x"/>.
    /// </summary>
    public static void Paint(ICellCanvas canvas, in FlightView view, int x, int baseRow, int width, int wall, RoofColors roof)
    {
        SkyPalette palette = view.Palette;
        int top = baseRow - wall;
        int rise = (width / 3) + 1;
        ColorRgba outline = palette.Lit(s_outline);

        // The chimney stands on the right slope, behind the roof's edge.
        int chimney = x + (width * 3 / 4) - 1;
        canvas.Fill(chimney - 1, top - rise - 1, 5, rise, outline);
        canvas.Fill(chimney, top - rise, 3, rise - 1, palette.Lit(s_stone));
        canvas.Fill(chimney, top - rise, 1, rise - 1, palette.Lit(s_wall));

        canvas.Fill(x - 1, top, width + 2, wall + 1, outline);
        canvas.Fill(x, top, width, wall, palette.Lit(s_wall));
        canvas.Fill(x + (width * 3 / 5), top, width - (width * 3 / 5), wall, palette.Lit(s_wallShade));

        int middle = x + (width / 2);
        for (int row = 0; row <= rise; row++)
        {
            int half = 1 + (((width / 2) + 1) * row / rise);
            int y = top - rise + row;
            canvas.Span(middle - half - 1, middle + half + 2, y, outline);
            canvas.Span(middle - half, middle, y, palette.Lit(row % 3 == 2 ? roof.Mid : roof.Light));
            canvas.Span(middle, middle + half + 1, y, palette.Lit(row % 3 == 2 ? roof.Shade : roof.Mid));
        }

        canvas.Span(x - 2, x + width + 2, top + 1, outline);

        bool night = view.LampsLit;
        ColorRgba window = night ? s_lit : palette.Lit(s_glass);
        int door = x + (width / 2) - 1;
        canvas.Fill(door, baseRow - 5, 3, 5, palette.Lit(s_door));
        canvas.Fill(x + 2, top + 3, 3, 3, window);
        if (width > 13)
        {
            canvas.Fill(x + width - 5, top + 3, 3, 3, window);
        }
    }
}
