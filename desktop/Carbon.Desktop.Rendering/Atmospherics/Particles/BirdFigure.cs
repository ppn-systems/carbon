// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>The figure of a bird, a few cells across, which every flock is drawn in.</summary>
internal static class BirdFigure
{
    /// <summary>The back of a bird.</summary>
    public static readonly ColorRgba Back = new(0x2A, 0x34, 0x58);

    /// <summary>The pale belly of a bird.</summary>
    public static readonly ColorRgba Belly = new(0xD8, 0xE4, 0xF4);

    // Indexed by BirdFlight's three wing pictures.
    private static readonly string[][] s_pictures =
    [
        ["#.......#", "##.....##", ".##...##.", "..#####..", "....b...."],
        [".........", ".........", "###...###", "..#####..", "...bbb..."],
        [".........", ".........", "...###...", ".##bbb##.", "##.....##"],
    ];

    /// <summary>
    /// Draws one bird around cell (x, y), nine cells across, thick at the body and thin at the tips, in one of
    /// <see cref="BirdFlight"/>'s wing pictures; 'b' is the pale belly. The flight shows the same bird.
    /// </summary>
    internal static void Draw(ICellCanvas canvas, int x, int y, int wing, ColorRgba bird, ColorRgba belly)
    {
        string[] picture = s_pictures[wing];
        for (int row = 0; row < picture.Length; row++)
        {
            string cells = picture[row];
            for (int column = 0; column < cells.Length;)
            {
                // Cells of one colour side by side are one run.
                int end = column + 1;
                while (end < cells.Length && cells[end] == cells[column])
                {
                    end++;
                }

                if (cells[column] != '.')
                {
                    canvas.Fill(x + column - 4, y + row - 2, end - column, 1, cells[column] == 'b' ? belly : bird);
                }

                column = end;
            }
        }
    }
}
