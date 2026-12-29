// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>
/// The skeleton of a great beast lying in a ragged hollow of the wall: its skull to the left, a back bone with a knuckle
/// at every pair of ribs, and the ribs bowing out to both sides of it, smaller towards the tail. In cells, 84 by 26.
/// </summary>
internal static class GiantRibsPainter
{
    private const int Columns = 84;
    private const int Rows = 26;

    // The back bone starts behind the skull and ends in the tail.
    private const int Neck = 19;
    private const int TailEnd = 81;

    private static readonly ColorRgba s_hollow = new(0x12, 0x11, 0x20);
    private static readonly ColorRgba s_hollowRim = new(0x34, 0x2C, 0x38);
    private static readonly ColorRgba s_boneLit = new(0xEE, 0xE8, 0xD2);
    private static readonly ColorRgba s_bone = new(0xD8, 0xD2, 0xBE);
    private static readonly ColorRgba s_boneShade = new(0x8E, 0x88, 0x8C);

    // Each pair of ribs: where it leaves the back bone, and how far out each of its rows reaches.
    private static readonly (int Column, int[] Reach)[] s_ribs =
    [
        (28, [1, 3, 4, 5, 6, 6, 7, 7, 7, 7, 7, 6, 6, 5]),
        (46, [1, 2, 4, 5, 5, 6, 6, 6, 6, 5, 5, 4]),
        (62, [1, 2, 3, 4, 4, 5, 5, 4, 4, 3]),
        (74, [1, 2, 3, 3, 3, 2]),
    ];

    // The skull, seen from the side: L lit bone, B bone, S shade, K the hollow of the eye.
    private static readonly string[] s_skull =
    [
        "......BLLLLB..",
        "....BLLLLLLLB.",
        "...LLLLLLLLLLB",
        "..LLLLKKKLLLLB",
        ".LLLLLKKKLLBBS",
        "LLLLLBBKKBBBSS",
        "LKLBBBBBBBBSS.",
        "BBBBBSSSSSSS..",
        ".L.B.B.BSS....",
        "SBBBBBBBS.....",
    ];

    private const int SkullLeft = 5;
    private const int SkullTop = 3;

    /// <summary>Paints the picture.</summary>
    public static void Paint<TCells>(in TCells cells)
        where TCells : ICellCanvas
    {
        Hollow(in cells);
        BackBone(in cells);
        foreach ((int column, int[] reach) in s_ribs)
        {
            Rib(in cells, column, -1, reach);
            Rib(in cells, column, 1, reach);
            Knuckle(in cells, column);
        }

        Skull(in cells);
    }

    // The dark the bones lie in: broken stone on all four sides, in steps of a few cells, with a lighter lip where it turns
    // to the light.
    private static void Hollow<TCells>(in TCells cells)
        where TCells : ICellCanvas
    {
        Span<int> top = stackalloc int[Columns];
        Span<int> bottom = stackalloc int[Columns];
        Span<int> left = stackalloc int[Rows];
        Span<int> right = stackalloc int[Rows];
        RaggedEdge.Fill(top, 301, 1, 3);
        RaggedEdge.Fill(bottom, 302, 22, 24);
        RaggedEdge.Fill(left, 303, 1, 4);
        RaggedEdge.Fill(right, 304, 79, 82);
        for (int y = 0; y < Rows; y++)
        {
            int from = 0;
            int run = 0;
            for (int x = 0; x <= Columns; x++)
            {
                int tone = x == Columns || !Inside(x, y, top, bottom, left, right) ? 0
                    : !Inside(x, y + 1, top, bottom, left, right) || !Inside(x + 1, y, top, bottom, left, right) ? 1
                    : 2;
                if (tone != run)
                {
                    if (run != 0)
                    {
                        cells.Fill(from, y, x - from, 1, run == 1 ? s_hollowRim : s_hollow);
                    }

                    from = x;
                    run = tone;
                }
            }
        }
    }

    private static bool Inside(int x, int y, ReadOnlySpan<int> top, ReadOnlySpan<int> bottom, ReadOnlySpan<int> left, ReadOnlySpan<int> right) =>
        x < Columns && y < Rows && top[x] <= y && y <= bottom[x] && left[y] <= x && x <= right[y];

    // Where the back bone lies in a column, and how thick it is there: it sags and thins towards the tail.
    private static int BoneRow(int column) => column < 50 ? 6 : column < 66 ? 7 : column < 75 ? 8 : 9;

    private static int BoneThickness(int column) => column < 76 ? 3 : column < 79 ? 2 : 1;

    private static void BackBone<TCells>(in TCells cells)
        where TCells : ICellCanvas
    {
        for (int x = Neck; x < TailEnd; x++)
        {
            int y = BoneRow(x);
            int thick = BoneThickness(x);
            cells.Fill(x, y, 1, 1, s_boneLit);
            if (thick > 2)
            {
                cells.Fill(x, y + 1, 1, thick - 2, s_bone);
            }

            if (thick > 1)
            {
                cells.Fill(x, y + thick - 1, 1, 1, s_boneShade);
            }

            // A joint every few cells.
            if (x % 4 == 1 && x < 76)
            {
                cells.Fill(x, y, 1, 1, s_boneShade);
                cells.Fill(x, y + thick - 1, 1, 1, s_hollow);
            }
        }
    }

    private static void Knuckle<TCells>(in TCells cells, int column)
        where TCells : ICellCanvas
    {
        int y = BoneRow(column);
        cells.Fill(column - 1, y - 1, 2, 1, s_boneLit);
        cells.Fill(column + 1, y - 1, 1, 1, s_bone);
        cells.Fill(column - 1, y - 2, 1, 1, s_boneLit);
        cells.Fill(column, y - 3, 1, 2, s_bone);
    }

    // One rib to one side: three cells thick where it leaves the bone and one at its point, lit on its left.
    private static void Rib<TCells>(in TCells cells, int column, int side, ReadOnlySpan<int> reach)
        where TCells : ICellCanvas
    {
        int top = BoneRow(column) + BoneThickness(column);
        for (int i = 0; i < reach.Length; i++)
        {
            float along = i / (float)(reach.Length - 1);
            int thick = along < 0.4f ? 3 : along < 0.8f ? 2 : 1;
            int x = side < 0 ? column - reach[i] - thick + 1 : column + reach[i];
            cells.Fill(x, top + i, thick, 1, s_bone);
            if (thick > 1)
            {
                cells.Fill(x, top + i, 1, 1, s_boneLit);
                cells.Fill(x + thick - 1, top + i, 1, 1, s_boneShade);
            }
        }
    }

    private static void Skull<TCells>(in TCells cells)
        where TCells : ICellCanvas
    {
        for (int row = 0; row < s_skull.Length; row++)
        {
            string line = s_skull[row];
            for (int column = 0; column < line.Length; column++)
            {
                if (line[column] != '.')
                {
                    ColorRgba color = line[column] switch { 'L' => s_boneLit, 'B' => s_bone, 'S' => s_boneShade, _ => s_hollow };
                    cells.Fill(SkullLeft + column, SkullTop + row, 1, 1, color);
                }
            }
        }
    }
}
