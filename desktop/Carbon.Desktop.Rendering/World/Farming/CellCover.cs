// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>Covers a set of cells with few rectangles, so that a drawing costs few quads in a frame.</summary>
internal static class CellCover
{
    /// <summary>
    /// The rectangles that together hold every cell of <paramref name="wanted"/> and no cell outside
    /// <paramref name="allowed"/>, which holds them too. They may lie over one another.
    /// </summary>
    public static List<(int Column, int Row, int Columns, int Rows)> Of(
        IReadOnlySet<(int Column, int Row)> wanted, IReadOnlySet<(int Column, int Row)> allowed)
    {
        List<(int, int, int, int)> rectangles = [];
        HashSet<(int Column, int Row)> left = [.. wanted];
        List<(int Column, int Row)> corners = [.. allowed];
        corners.Sort();
        while (left.Count > 0)
        {
            (int Column, int Row, int Columns, int Rows) best = default;
            (int Cells, int Area) score = (0, 0);
            foreach ((int column, int row) in corners)
            {
                int width = int.MaxValue;
                for (int bottom = row; allowed.Contains((column, bottom)); bottom++)
                {
                    width = Math.Min(width, RunFrom(allowed, column, bottom));
                    for (int columns = 1; columns <= width; columns++)
                    {
                        (int, int) found = (CellsIn(left, column, row, columns, bottom - row + 1), columns * (bottom - row + 1));
                        if (found.CompareTo(score) > 0)
                        {
                            score = found;
                            best = (column, row, columns, bottom - row + 1);
                        }
                    }
                }
            }

            rectangles.Add(best);
            Clear(left, best.Column, best.Row, best.Columns, best.Rows);
        }

        return rectangles;
    }

    private static int RunFrom(IReadOnlySet<(int Column, int Row)> cells, int column, int row)
    {
        int length = 0;
        while (cells.Contains((column + length, row)))
        {
            length++;
        }

        return length;
    }

    private static int CellsIn(HashSet<(int Column, int Row)> cells, int column, int row, int columns, int rows)
    {
        int count = 0;
        for (int x = column; x < column + columns; x++)
        {
            for (int y = row; y < row + rows; y++)
            {
                count += cells.Contains((x, y)) ? 1 : 0;
            }
        }

        return count;
    }

    private static void Clear(HashSet<(int Column, int Row)> cells, int column, int row, int columns, int rows)
    {
        for (int x = column; x < column + columns; x++)
        {
            for (int y = row; y < row + rows; y++)
            {
                _ = cells.Remove((x, y));
            }
        }
    }
}
