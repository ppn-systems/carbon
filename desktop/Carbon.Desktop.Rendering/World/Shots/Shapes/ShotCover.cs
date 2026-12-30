// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.World.Shots.Shapes;

/// <summary>
/// Packs the inked cells of a sprite into rectangles, ink by ink. A rectangle of one ink may run over cells that a later ink
/// paints again, which takes far fewer rectangles than meeting every edge.
/// </summary>
internal static class ShotCover
{
    /// <summary>Gets the rectangles that paint <paramref name="cells"/> when laid in order.</summary>
    public static ShotCell[] Of(Dictionary<(int X, int Y), ShotInk> cells)
    {
        List<ShotCell> cover = [];
        foreach (ShotInk ink in Enum.GetValues<ShotInk>())
        {
            HashSet<(int X, int Y)> wanted = [];
            foreach (((int X, int Y) at, ShotInk there) in cells)
            {
                if (there == ink)
                {
                    _ = wanted.Add(at);
                }
            }

            while (wanted.Count > 0)
            {
                (int left, int top, int width, int height) = Largest(cells, wanted, ink);
                cover.Add(new ShotCell((sbyte)left, (sbyte)top, (byte)width, (byte)height, ink));
                for (int y = top; y < top + height; y++)
                {
                    for (int x = left; x < left + width; x++)
                    {
                        _ = wanted.Remove((x, y));
                    }
                }
            }
        }

        return [.. cover];
    }

    // The rectangle over cells of this ink or a later one that holds the most cells still wanted.
    private static (int Left, int Top, int Width, int Height) Largest(
        Dictionary<(int X, int Y), ShotInk> cells, HashSet<(int X, int Y)> wanted, ShotInk ink)
    {
        bool Allowed(int x, int y) => cells.TryGetValue((x, y), out ShotInk there) && there >= ink;

        (int Left, int Top, int Width, int Height) best = default;
        int most = 0;
        int area = 0;
        List<(int X, int Y)> ordered = [.. wanted];
        ordered.Sort(static (a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        foreach ((int x, int y) in ordered)
        {
            for (int top = y; Allowed(x, top); top--)
            {
                int left = int.MinValue;
                int right = int.MaxValue;
                for (int bottom = top; Allowed(x, bottom); bottom++)
                {
                    int from = x;
                    while (Allowed(from - 1, bottom))
                    {
                        from--;
                    }

                    int to = x;
                    while (Allowed(to + 1, bottom))
                    {
                        to++;
                    }

                    left = Math.Max(left, from);
                    right = Math.Min(right, to);
                    if (bottom < y)
                    {
                        continue;
                    }

                    int holds = 0;
                    for (int row = top; row <= bottom; row++)
                    {
                        for (int column = left; column <= right; column++)
                        {
                            holds += wanted.Contains((column, row)) ? 1 : 0;
                        }
                    }

                    int size = (right - left + 1) * (bottom - top + 1);
                    if (holds > most || (holds == most && size > area))
                    {
                        (best, most, area) = ((left, top, right - left + 1, bottom - top + 1), holds, size);
                    }
                }
            }
        }

        return best;
    }
}
