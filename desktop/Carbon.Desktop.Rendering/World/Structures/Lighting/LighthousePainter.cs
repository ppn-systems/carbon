// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>
/// Paints the tower of a lighthouse (ADR-210) in cells: a stone footing, a whitewashed shaft with two red bands that
/// narrows as it rises, the gallery, the lamp room and its cap. Cell (0, 0) is the middle of the foot's south edge.
/// </summary>
internal static class LighthousePainter
{
    /// <summary>The row of the middle of the lamp, in cells.</summary>
    public const int LampRow = -(ShaftTop + 9);

    /// <summary>The row of the highest cell, and how far the tower reaches to each side.</summary>
    public const int TopRow = -(ShaftTop + 27);

    public const int HalfWidth = 23;

    private const int ShaftFoot = 8;
    private const int ShaftTop = 70;
    private const int FootHalf = 15;
    private const int TopHalf = 10;

    private static readonly ColorRgba s_ink = new(0x1A, 0x1C, 0x2A);
    private static readonly ColorRgba s_shadow = new(0x12, 0x16, 0x28, 80);
    private static readonly ColorRgba s_stoneLit = new(0xA9, 0xAE, 0xBA);
    private static readonly ColorRgba s_stone = new(0x83, 0x88, 0x98);
    private static readonly ColorRgba s_stoneDark = new(0x5B, 0x60, 0x72);
    private static readonly ColorRgba s_whiteLit = new(0xF6, 0xF1, 0xE2);
    private static readonly ColorRgba s_white = new(0xE2, 0xDB, 0xC8);
    private static readonly ColorRgba s_whiteDark = new(0xB4, 0xAD, 0xA6);
    private static readonly ColorRgba s_whiteDeep = new(0x92, 0x8C, 0x8E);
    private static readonly ColorRgba s_redLit = new(0xD0, 0x5A, 0x44);
    private static readonly ColorRgba s_red = new(0xB0, 0x40, 0x34);
    private static readonly ColorRgba s_redDark = new(0x80, 0x2C, 0x2C);
    private static readonly ColorRgba s_redDeep = new(0x62, 0x22, 0x28);
    private static readonly ColorRgba s_wood = new(0x8A, 0x5A, 0x2E);
    private static readonly ColorRgba s_woodDark = new(0x5A, 0x3B, 0x24);
    private static readonly ColorRgba s_iron = new(0x3E, 0x44, 0x50);
    private static readonly ColorRgba s_ironLit = new(0x6B, 0x73, 0x84);
    private static readonly ColorRgba s_glass = new(0x7F, 0xB4, 0xC8);
    private static readonly ColorRgba s_glassLit = new(0xC8, 0xE4, 0xEC);
    private static readonly ColorRgba s_fire = new(0xFF, 0xE0, 0x8A);
    private static readonly ColorRgba s_flame = new(0xFF, 0xF8, 0xD8);
    private static readonly ColorRgba s_window = new(0x2C, 0x34, 0x4C);

    /// <summary>Paints the tower; <paramref name="lit"/> lights its lamp and windows.</summary>
    public static void Paint(ICellCanvas canvas, bool lit)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        Footing(canvas);
        Shaft(canvas);
        Door(canvas, lit);
        Window(canvas, -3, -36, lit);
        Window(canvas, 2, -57, lit);
        Gallery(canvas);
        LampRoom(canvas, lit);
        Cap(canvas);
    }

    // Rough stones the shaft stands on.
    private static void Footing(ICellCanvas canvas)
    {
        canvas.Fill(-19, -2, 44, 4, s_shadow);
        canvas.Fill(-20, -9, 40, 9, s_ink);
        canvas.Fill(-22, -6, 44, 6, s_ink);
        canvas.Fill(-19, -8, 38, 7, s_stone);
        canvas.Fill(-21, -5, 42, 4, s_stone);
        canvas.Fill(-19, -8, 38, 2, s_stoneLit);
        canvas.Fill(-21, -2, 42, 1, s_stoneDark);
        for (int x = -17; x < 19; x += 7)
        {
            canvas.Fill(x, -6, 1, 3, s_stoneDark);
            canvas.Fill(x + 3, -3, 1, 2, s_stoneDark);
        }
    }

    // Row by row, each row lit from the west and turning dark to the east, as a round wall does.
    private static void Shaft(ICellCanvas canvas)
    {
        for (int row = ShaftFoot; row < ShaftTop; row++)
        {
            int half = FootHalf - ((FootHalf - TopHalf) * (row - ShaftFoot) / (ShaftTop - ShaftFoot));
            bool band = row is (>= 27 and < 38) or (>= 49 and < 59);
            bool course = !band && row % 6 == 1;
            int y = -row - 1;
            int width = half * 2;
            int lit = width * 3 / 10;
            int shade = width * 7 / 20;
            canvas.Fill(-half - 1, y, width + 2, 1, s_ink);
            canvas.Fill(-half, y, width, 1, band ? s_red : course ? s_whiteDark : s_white);
            canvas.Fill(-half + 1, y, lit, 1, band ? s_redLit : course ? s_white : s_whiteLit);
            canvas.Fill(half - shade, y, shade, 1, band ? s_redDark : course ? s_whiteDeep : s_whiteDark);
            canvas.Fill(half - 2, y, 2, 1, band ? s_redDeep : s_whiteDeep);
        }
    }

    private static void Door(ICellCanvas canvas, bool lit)
    {
        canvas.Fill(-6, -21, 11, 14, s_ink);
        canvas.Fill(-5, -23, 9, 2, s_ink);
        canvas.Fill(-5, -20, 9, 13, s_stoneDark);
        canvas.Fill(-4, -22, 7, 2, s_stoneLit);
        canvas.Fill(-4, -20, 7, 13, s_wood);
        canvas.Fill(-2, -20, 1, 13, s_woodDark);
        canvas.Fill(0, -20, 1, 13, s_woodDark);
        canvas.Fill(1, -14, 1, 2, s_fire);
        canvas.Fill(-8, -8, 15, 2, s_stoneLit);

        // The lantern beside the door.
        canvas.Fill(7, -20, 4, 6, s_ink);
        canvas.Fill(8, -19, 2, 4, lit ? s_fire : s_glass);
    }

    private static void Window(ICellCanvas canvas, int x, int y, bool lit)
    {
        canvas.Fill(x - 3, y - 4, 7, 9, s_ink);
        canvas.Fill(x - 2, y - 3, 5, 7, lit ? s_fire : s_window);
        canvas.Fill(x, y - 3, 1, 7, s_ink);
        canvas.Fill(x - 4, y + 5, 9, 2, s_stoneLit);
    }

    // The walk round the lamp, its rail in front of the glass.
    private static void Gallery(ICellCanvas canvas)
    {
        const int Floor = -ShaftTop;
        canvas.Fill(-TopHalf - 2, Floor + 1, (TopHalf * 2) + 4, 3, s_ink);
        canvas.Fill(-TopHalf - 1, Floor + 1, (TopHalf * 2) + 2, 2, s_stoneDark);
        canvas.Fill(-16, Floor - 3, 32, 5, s_ink);
        canvas.Fill(-15, Floor - 2, 30, 3, s_stone);
        canvas.Fill(-15, Floor - 2, 30, 1, s_stoneLit);
    }

    private static void LampRoom(ICellCanvas canvas, bool lit)
    {
        const int Floor = -ShaftTop - 3;
        canvas.Fill(-10, Floor - 13, 20, 13, s_ink);
        canvas.Fill(-9, Floor - 12, 18, 12, lit ? s_fire : s_glass);
        if (lit)
        {
            canvas.Fill(-4, Floor - 10, 8, 8, s_flame);
        }
        else
        {
            canvas.Fill(-8, Floor - 11, 3, 10, s_glassLit);
            canvas.Fill(-2, Floor - 8, 4, 6, s_iron);
        }

        for (int x = -10; x <= 8; x += 6)
        {
            canvas.Fill(x, Floor - 12, 2, 12, s_iron);
        }

        // The rail of the gallery.
        canvas.Fill(-15, Floor - 5, 30, 1, s_ink);
        canvas.Fill(-15, Floor - 4, 30, 1, s_ironLit);
        for (int x = -15; x <= 14; x += 4)
        {
            canvas.Fill(x, Floor - 4, 1, 5, s_ink);
        }
    }

    private static void Cap(ICellCanvas canvas)
    {
        const int Eaves = -ShaftTop - 16;
        canvas.Fill(-13, Eaves - 1, 26, 3, s_ink);
        canvas.Fill(-12, Eaves, 24, 1, s_redDark);
        for (int row = 0; row < 7; row++)
        {
            int half = 11 - (row * row / 5) - (row / 3);
            canvas.Fill(-half - 1, Eaves - 2 - row, (half * 2) + 2, 1, s_ink);
            canvas.Fill(-half, Eaves - 2 - row, half * 2, 1, s_red);
            canvas.Fill(-half + 1, Eaves - 2 - row, half / 2, 1, s_redLit);
            canvas.Fill(half / 3, Eaves - 2 - row, half - (half / 3), 1, s_redDark);
        }

        canvas.Fill(-2, Eaves - 10, 4, 2, s_ink);
        canvas.Fill(-1, Eaves - 12, 2, 3, s_iron);
        canvas.Fill(-2, Eaves - 13, 4, 2, s_ink);
    }
}
