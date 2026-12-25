// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// Skyhaven seen from below: a green rim, a cliff with roots and hanging rock, a thin waterfall that ends in mist, and
/// roofs, blossom trees and a tower on top.
/// </summary>
internal sealed class FloatingIslandPainting : IFlightPainting
{
    private static readonly ColorRgba s_outline = new(0x1C, 0x1A, 0x32);
    private static readonly ColorRgba s_grass = new(0x5E, 0xA8, 0x52);
    private static readonly ColorRgba s_grassLight = new(0xA0, 0xD2, 0x62);
    private static readonly ColorRgba s_grassShade = new(0x34, 0x72, 0x58);
    private static readonly ColorRgba s_rockLight = new(0xB4, 0x94, 0x86);
    private static readonly ColorRgba s_rock = new(0x82, 0x68, 0x78);
    private static readonly ColorRgba s_rockShade = new(0x50, 0x3E, 0x62);
    private static readonly ColorRgba s_root = new(0x6E, 0x43, 0x30);
    private static readonly ColorRgba s_stone = new(0xD8, 0xD0, 0xC4);
    private static readonly ColorRgba s_stoneShade = new(0x94, 0x8C, 0xA4);
    private static readonly ColorRgba s_blossomShade = new(0xA8, 0x4E, 0x82);
    private static readonly ColorRgba s_blossom = new(0xE8, 0x84, 0xAC);
    private static readonly ColorRgba s_blossomLight = new(0xFF, 0xC0, 0xD4);
    private static readonly ColorRgba s_water = new(0x8C, 0xD2, 0xF0);
    private static readonly ColorRgba s_foam = new(0xEC, 0xFA, 0xFF);
    private static readonly ColorRgba s_window = new(0xFF, 0xD2, 0x6A);

    public void Paint(ICellCanvas canvas, in FlightView view)
    {
        int cx = view.Columns * 74 / 100;
        int top = view.Rows * 27 / 100;
        int half = view.Columns * 17 / 100;
        int depth = view.Rows * 24 / 100;
        Cliff(canvas, in view, cx, top, half, depth);
        Roots(canvas, in view, cx, top, half);
        Meadow(canvas, in view, cx, top, half);
        Town(canvas, in view, cx, top, half);
        Waterfall(canvas, in view, cx - (half * 58 / 100), top + 5, depth + (view.Rows * 8 / 100));
    }

    // Under the rim the rock narrows to a point, lit on the left; small rocks hang beside it.
    private static void Cliff(ICellCanvas canvas, in FlightView view, int cx, int top, int half, int depth)
    {
        FlightPalette palette = view.Palette;
        for (int d = 0; d < depth; d++)
        {
            float down = d / (float)depth;
            int width = (int)(half * (1f - MathF.Pow(down, 0.85f))) + (int)(9 * CellNoise.At(d, 6, 101)) - 4;
            if (width < 1)
            {
                continue;
            }

            int skew = (int)(14 * down * down) + (int)(5 * CellNoise.At(d, 8, 102)) - 2;
            int left = cx - width + skew;
            int right = cx + width + skew;
            canvas.Span(left - 1, right + 2, top + d, palette.Lit(s_outline));
            canvas.Span(left, right + 1, top + d, palette.Lit(s_rock, 0.06f));
            canvas.Span(left, left + (width * 2 / 5) + (int)(5 * CellNoise.At(d, 4, 103)) - 2, top + d, palette.Lit(s_rockLight, 0.06f));
            canvas.Span(cx + (width / 3) + skew + (int)(7 * CellNoise.At(d, 5, 104)) - 3, right + 1, top + d, palette.Lit(s_rockShade, 0.06f));
            if (d % 9 == 6)
            {
                canvas.Span(left + 2 + CellHash.Range(d, 105, 0, width), left + 10 + CellHash.Range(d, 105, 0, width), top + d, palette.Lit(s_rockShade));
            }
        }

        foreach ((float at, int size, int from) in (ReadOnlySpan<(float, int, int)>)[(-0.62f, 7, 14), (0.48f, 9, 16), (0.12f, 5, depth - 6), (0.86f, 4, 9)])
        {
            int x = cx + (int)(half * at);
            for (int row = 0; row < size * 2; row++)
            {
                int width = size - (row / 2);
                int y = top + from + row;
                canvas.Span(x - width - 1, x + width + 2, y, palette.Lit(s_outline));
                canvas.Span(x - width, x, y, palette.Lit(s_rockLight, 0.06f));
                canvas.Span(x, x + width + 1, y, palette.Lit(s_rockShade, 0.06f));
            }
        }
    }

    private static void Roots(ICellCanvas canvas, in FlightView view, int cx, int top, int half)
    {
        ColorRgba root = view.Palette.Lit(s_root);
        ColorRgba leaf = view.Palette.Lit(s_grassShade);
        for (int i = 0; i < 9; i++)
        {
            int x = cx - half + 6 + (i * ((2 * half) - 12) / 8);
            int length = CellHash.Range(i, 106, 10, 24);
            for (int d = 4; d < length; d++)
            {
                canvas.Dot(x + (int)MathF.Round(2f * MathF.Sin((d * 0.42f) + i)), top + d, root);
            }

            canvas.Fill(x - 1 + (int)MathF.Round(2f * MathF.Sin((length * 0.42f) + i)), top + length - 1, 3, 2, leaf);
        }
    }

    private static void Meadow(ICellCanvas canvas, in FlightView view, int cx, int top, int half)
    {
        FlightPalette palette = view.Palette;
        canvas.Ellipse(cx, top, half + 3, 9, palette.Lit(s_outline));
        canvas.Ellipse(cx, top, half + 2, 8, palette.Lit(s_grassShade));
        canvas.Ellipse(cx - 1, top - 2, half, 6, palette.Lit(s_grass));
        canvas.Ellipse(cx - (half / 3), top - 4, half / 2, 3, palette.Lit(s_grassLight));
        for (int x = cx - half; x < cx + half; x += 3)
        {
            int edge = top + CellCanvasShapes.HalfWidth(Math.Abs(x - cx), 8, half + 2);
            canvas.Fill(x, edge - 1, 2, 2 + CellHash.Range(x, 107, 0, 4), palette.Lit(x < cx ? s_grass : s_grassShade));
        }
    }

    private static void Town(ICellCanvas canvas, in FlightView view, int cx, int top, int half)
    {
        Tower(canvas, in view, cx + (half / 8), top - 1);
        Blossom(canvas, in view, cx - (half * 82 / 100), top - 1, 7);
        CellHouse.Paint(canvas, in view, cx - (half * 66 / 100), top + 1, 19, 10, RoofColors.Tile);
        Blossom(canvas, in view, cx - (half * 24 / 100), top - 2, 6);
        CellHouse.Paint(canvas, in view, cx + (half * 30 / 100), top, 17, 9, RoofColors.Thatch);
        CellHouse.Paint(canvas, in view, cx - (half * 16 / 100), top + 4, 14, 8, RoofColors.Slate);
        Blossom(canvas, in view, cx + (half * 70 / 100), top + 1, 8);
        Blossom(canvas, in view, cx + (half * 90 / 100), top, 5);
    }

    private static void Blossom(ICellCanvas canvas, in FlightView view, int x, int baseRow, int r)
    {
        FlightPalette palette = view.Palette;
        CellTrees.Round(canvas, x, baseRow, r, palette.Lit(s_blossomShade), palette.Lit(s_blossom), palette.Lit(s_blossomLight));
        CellTrees.Round(canvas, x + r, baseRow + 2, (r / 2) + 1, palette.Lit(s_blossomShade), palette.Lit(s_blossom), palette.Lit(s_blossomLight));
    }

    private static void Tower(ICellCanvas canvas, in FlightView view, int x, int baseRow)
    {
        FlightPalette palette = view.Palette;
        const int Height = 34;
        int top = baseRow - Height;
        canvas.Fill(x - 7, top, 15, Height + 1, palette.Lit(s_outline));
        canvas.Fill(x - 6, top + 1, 13, Height - 1, palette.Lit(s_stone));
        canvas.Fill(x + 2, top + 1, 5, Height - 1, palette.Lit(s_stoneShade));
        for (int y = top + 6; y < baseRow; y += 7)
        {
            canvas.Span(x - 6, x + 7, y, palette.Lit(s_stoneShade));
        }

        canvas.Fill(x - 8, top - 1, 17, 3, palette.Lit(s_outline));
        canvas.Fill(x - 7, top, 15, 1, palette.Lit(s_stone));
        for (int row = 0; row < 14; row++)
        {
            int width = 1 + (row * 8 / 13);
            int y = top - 15 + row;
            canvas.Span(x - width - 1, x + width + 2, y, palette.Lit(s_outline));
            canvas.Span(x - width, x + 1, y, palette.Lit(row % 4 == 3 ? RoofColors.Slate.Mid : RoofColors.Slate.Light));
            canvas.Span(x + 1, x + width + 1, y, palette.Lit(row % 4 == 3 ? RoofColors.Slate.Shade : RoofColors.Slate.Mid));
        }

        canvas.Fill(x, top - 22, 1, 7, palette.Lit(s_outline));
        canvas.Fill(x + 1, top - 22, 7, 2, palette.Lit(RoofColors.Tile.Light));
        canvas.Fill(x + 1, top - 20, 4, 2, palette.Lit(RoofColors.Tile.Mid));

        ColorRgba window = view.Palette == FlightPalette.Night ? s_window : palette.Lit(s_outline);
        canvas.Fill(x - 2, top + 8, 3, 5, window);
        canvas.Fill(x - 2, top + 22, 3, 5, window);
    }

    private static void Waterfall(ICellCanvas canvas, in FlightView view, int x, int from, int length)
    {
        FlightPalette palette = view.Palette;
        ColorRgba water = palette.Lit(s_water);
        ColorRgba foam = palette.Lit(s_foam);
        canvas.Fill(x - 2, from - 3, 8, 3, foam);
        for (int d = 0; d < length; d++)
        {
            int width = d > length * 2 / 3 ? 3 : 4;
            for (int column = 0; column < width; column++)
            {
                bool bright = ((d + (column * 5)) % 11) < 4;
                if (d < length * 3 / 4 || CellCanvasShapes.Dither(x + column, from + d, (length - d) / (length / 4f)))
                {
                    canvas.Dot(x + column, from + d, bright ? foam : water);
                }
            }
        }

        int foot = from + length;
        for (int dy = -9; dy <= 7; dy++)
        {
            for (int dx = -18; dx <= 20; dx++)
            {
                float far = MathF.Sqrt((dx * dx / 324f) + (dy * dy / 64f));
                if (far < 1f && CellCanvasShapes.Dither(x + dx, foot + dy, (1f - far) * 1.3f))
                {
                    canvas.Dot(x + dx, foot + dy, foam.WithAlpha(210));
                }
            }
        }
    }
}
