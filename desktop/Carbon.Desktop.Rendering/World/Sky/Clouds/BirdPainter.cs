// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>Draws the flocks that cross the open sky by day, as figures of a few cells.</summary>
internal static class BirdPainter
{
    private const int GridStep = 320;
    private const float Parallax = 0.72f;
    private const float DriftEast = 19f;
    private const float DriftSouth = 4f;
    private const int Birds = 5;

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

    public static void Paint(ICellCanvas canvas, in SkyView view)
    {
        float showing = Math.Clamp(1f - (view.Night * 1.8f), 0f, 1f) * Math.Clamp(1f - (view.Rain * 1.2f), 0f, 1f);
        if (showing < 0.08f)
        {
            return;
        }

        ColorRgba bird = Back.WithAlphaFactor(showing * 0.9f);
        ColorRgba belly = Belly.WithAlphaFactor(showing * 0.9f);
        Vector2 offset = (view.Camera * Parallax) + new Vector2(view.Time * DriftEast, view.Time * DriftSouth);
        (int firstX, int lastX) = CloudPlacement.Grid(view.Bounds.X, view.Bounds.X + view.Bounds.Width, offset.X, GridStep, 120f);
        (int firstY, int lastY) = CloudPlacement.Grid(view.Bounds.Y, view.Bounds.Y + view.Bounds.Height, offset.Y, GridStep, 80f);
        for (int gridY = firstY; gridY <= lastY; gridY++)
        {
            for (int gridX = firstX; gridX <= lastX; gridX++)
            {
                int flock = unchecked((gridX * 521) + (gridY * 61));
                if (CellHash.Value(flock, 423) > 0.34f)
                {
                    continue;
                }

                Vector2 middle = new Vector2(
                    (gridX * GridStep) + (CellHash.Value(flock, 424) * GridStep),
                    (gridY * GridStep) + (CellHash.Value(flock, 425) * GridStep)) + offset + BirdFlight.Turn(view.Time, CellHash.Value(flock, 426) * 6f);
                int count = 3 + CellHash.Range(flock, 427, 0, Birds - 3);
                for (int i = 0; i < count; i++)
                {
                    Vector2 at = middle + BirdFlight.Place(flock, i, view.Time);
                    Figure(canvas, view.CellOf(at.X), view.CellOf(at.Y), BirdFlight.Wing(flock, i, view.Time), bird, belly);
                }
            }
        }
    }

    /// <summary>
    /// Draws one bird around cell (x, y), nine cells across, thick at the body and thin at the tips, in one of
    /// <see cref="BirdFlight"/>'s wing pictures; 'b' is the pale belly. The flight shows the same bird.
    /// </summary>
    internal static void Figure(ICellCanvas canvas, int x, int y, int wing, ColorRgba bird, ColorRgba belly)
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
