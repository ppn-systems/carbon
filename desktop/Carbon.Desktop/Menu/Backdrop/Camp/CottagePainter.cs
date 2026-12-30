// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Camp;

/// <summary>A village cottage on the right: stone footing, timber walls, a shingled roof, a chimney and two lit windows.</summary>
internal sealed class CottagePainter : IScenePainting
{
    private static readonly ColorRgba s_outline = new(10, 12, 22, 255);
    private static readonly ColorRgba s_plank = new(62, 44, 46, 255);
    private static readonly ColorRgba s_plankDark = new(46, 32, 40, 255);
    private static readonly ColorRgba s_beam = new(84, 58, 52, 255);
    private static readonly ColorRgba s_beamLit = new(116, 82, 64, 255);
    private static readonly ColorRgba s_stone = new(52, 58, 76, 255);
    private static readonly ColorRgba s_stoneLit = new(78, 86, 108, 255);
    private static readonly ColorRgba s_stoneDark = new(34, 38, 54, 255);
    private static readonly ColorRgba s_roof = new(50, 36, 62, 255);
    private static readonly ColorRgba s_roofDark = new(34, 25, 46, 255);
    private static readonly ColorRgba s_roofLit = new(84, 72, 112, 255);
    private static readonly ColorRgba s_glass = new(236, 160, 70, 255);
    private static readonly ColorRgba s_glassHot = new(255, 214, 128, 255);
    private static readonly ColorRgba s_frame = new(36, 22, 24, 255);
    private static readonly ColorRgba s_door = new(48, 30, 30, 255);
    private static readonly ColorRgba s_spill = new(255, 164, 70, 34);
    private static readonly ColorRgba s_halo = new(255, 170, 76, 40);

    public void Paint(ICellCanvas canvas, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int left = layout.CottageLeft;
        int ground = layout.Ground;
        const int width = 58;
        int wallTop = ground - 30;

        PaintChimney(canvas, layout.ChimneyX, layout.ChimneyY, wallTop - 10);

        // Walls.
        canvas.Fill(left - 1, wallTop, width + 2, 31, s_outline);
        canvas.Fill(left, wallTop, width, 25, s_plank);
        for (int y = wallTop + 4; y < ground - 5; y += 5)
        {
            canvas.Fill(left, y, width, 1, s_plankDark);
        }

        canvas.Fill(left, wallTop, width, 4, s_plankDark);
        foreach (int post in (ReadOnlySpan<int>)[0, 22, width - 4])
        {
            canvas.Fill(left + post, wallTop, 4, 25, s_beam);
            canvas.Fill(left + post, wallTop, 1, 25, s_beamLit);
        }

        // Footing of uneven stones.
        canvas.Fill(left - 1, ground - 5, width + 2, 6, s_stoneDark);
        for (int x = left; x < left + width - 2;)
        {
            int w = CellHash.Range(x - left, 91, 4, 8);
            w = Math.Min(w, left + width - x);
            canvas.Fill(x, ground - 4, w - 1, 4, s_stone);
            canvas.Fill(x, ground - 4, w - 1, 1, s_stoneLit);
            x += w;
        }

        PaintRoof(canvas, left - 7, left + width + 7, wallTop);
        PaintWindow(canvas, left + 7, wallTop + 7);
        PaintWindow(canvas, left + 41, wallTop + 7);

        // Door under a small lintel.
        int door = left + 27;
        canvas.Fill(door - 1, ground - 21, 12, 21, s_outline);
        canvas.Fill(door, ground - 20, 10, 20, s_door);
        canvas.Fill(door + 3, ground - 20, 1, 20, s_frame);
        canvas.Fill(door + 6, ground - 20, 1, 20, s_frame);
        canvas.Fill(door - 2, ground - 23, 14, 2, s_beam);
        canvas.Fill(door - 2, ground - 23, 14, 1, s_beamLit);
        canvas.Dot(door + 8, ground - 10, s_glassHot);
        canvas.Fill(door - 2, ground, 14, 2, s_stone);
        canvas.Fill(door - 2, ground, 14, 1, s_stoneLit);

        // Window light lying on the ground, in flat steps.
        foreach (int x in (ReadOnlySpan<int>)[left + 12, left + 46])
        {
            canvas.Ellipse(x, ground + 4, 11, 3, s_spill);
            canvas.Ellipse(x, ground + 4, 6, 2, s_spill);
        }
    }

    private static void PaintWindow(ICellCanvas canvas, int x, int y)
    {
        canvas.Fill(x - 3, y - 3, 17, 18, s_halo);
        canvas.Fill(x - 1, y - 1, 13, 14, s_frame);
        canvas.Fill(x, y, 11, 12, s_glass);
        canvas.Fill(x, y, 5, 5, s_glassHot);
        canvas.Fill(x + 5, y, 1, 12, s_frame);
        canvas.Fill(x, y + 5, 11, 1, s_frame);
        canvas.Fill(x - 2, y + 13, 15, 2, s_beam);
        canvas.Fill(x - 2, y + 13, 15, 1, s_beamLit);
    }

    private static void PaintChimney(ICellCanvas canvas, int x, int top, int bottom)
    {
        canvas.Fill(x - 5, top - 1, 11, bottom - top + 1, s_outline);
        canvas.Fill(x - 4, top, 9, bottom - top, s_stone);
        canvas.Fill(x - 4, top, 2, bottom - top, s_stoneLit);
        for (int y = top + 4; y < bottom; y += 4)
        {
            canvas.Fill(x - 4, y, 9, 1, s_stoneDark);
            canvas.Fill(x + (y % 8 == 0 ? 1 : -1), y - 3, 1, 3, s_stoneDark);
        }

        canvas.Fill(x - 6, top - 2, 13, 3, s_stoneDark);
        canvas.Fill(x - 6, top - 2, 13, 1, s_stoneLit);
    }

    // A steep roof seen from the front slope: a short ridge, slanted ends and rows of staggered shingles.
    private static void PaintRoof(ICellCanvas canvas, int left, int right, int eaves)
    {
        const int height = 25;
        for (int row = 0; row <= height; row++)
        {
            int inset = (height - row) * 4 / 5;
            int y = eaves - height + row + 2;
            int l = left + inset;
            int r = right - inset;
            canvas.Span(l - 1, r + 1, y, s_outline);
            canvas.Span(l, r, y, s_roof);
            if (row % 4 == 3)
            {
                canvas.Span(l, r, y, s_roofDark);
            }
            else
            {
                for (int x = l + (row / 4 % 2 * 3) + 2; x < r - 1; x += 6)
                {
                    canvas.Dot(x, y, s_roofDark);
                }
            }

            canvas.Span(l, l + 2, y, s_roofLit);
        }

        int ridge = left + (height * 4 / 5);
        int ridgeRight = right - (height * 4 / 5);
        canvas.Span(ridge - 1, ridgeRight + 1, eaves - height + 1, s_outline);
        canvas.Span(ridge, ridgeRight, eaves - height + 2, s_roofLit);
        canvas.Span(ridge, ridgeRight, eaves - height + 3, s_roofLit);
        canvas.Span(left - 1, right + 1, eaves + 3, s_outline);
        canvas.Span(left + 1, right - 1, eaves + 4, s_plankDark);
    }
}
