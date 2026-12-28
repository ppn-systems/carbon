// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// Turns a drawing into the blocks of a picture: a one cell outline round its outer contour and between its parts, drawn
/// first, then the colours, the widest ink underneath. Head and foot are covered apart, so that a head can lean and rise.
/// </summary>
internal static class CropCompiler
{
    /// <summary>Compiles one drawing.</summary>
    public static CropPicture Compile(CropSketch sketch)
    {
        Dictionary<(int Column, int Row), CropInk> cells = CellsOf(sketch);
        HashSet<(int Column, int Row)> outline = OutlineOf(cells);
        Dictionary<(int Column, int Row), CropInk> paint = cells.Where(cell => cell.Value != CropInk.Outline).ToDictionary();
        List<CropBlock> blocks = [];
        foreach (bool head in (bool[])[true, false])
        {
            HashSet<(int Column, int Row)> wanted = [.. outline.Where(cell => (cell.Row < sketch.Hinge) == head)];
            HashSet<(int Column, int Row)> allowed = [.. wanted, .. cells.Keys.Where(cell => (cell.Row < sketch.Hinge) == head)];
            Cover(blocks, wanted, allowed, CropInk.Outline);
        }

        foreach (bool head in (bool[])[true, false])
        {
            Dictionary<(int Column, int Row), CropInk> half = paint.Where(cell => (cell.Key.Row < sketch.Hinge) == head).ToDictionary();
            CropInk[] inks = [.. half.Values.GroupBy(ink => ink).OrderByDescending(group => group.Count()).ThenBy(group => group.Key).Select(g => g.Key)];
            for (int i = 0; i < inks.Length; i++)
            {
                // An ink may run under the inks painted after it, never over the ones before.
                HashSet<(int Column, int Row)> wanted = [.. half.Where(cell => cell.Value == inks[i]).Select(cell => cell.Key)];
                HashSet<(int Column, int Row)> allowed = [.. half.Where(cell => Array.IndexOf(inks, cell.Value) >= i).Select(cell => cell.Key)];
                Cover(blocks, wanted, allowed, inks[i]);
            }
        }

        return new CropPicture(sketch.Hinge, [.. blocks], sketch.Rise);
    }

    private static Dictionary<(int Column, int Row), CropInk> CellsOf(CropSketch sketch)
    {
        Dictionary<(int, int), CropInk> cells = [];
        for (int y = 0; y < sketch.Rows.Length; y++)
        {
            string row = sketch.Rows[y];
            for (int x = 0; x < row.Length; x++)
            {
                if (row[x] != '.')
                {
                    cells[(x - (row.Length / 2), y - sketch.Rows.Length)] = CropPalette.InkOf(row[x]);
                }
            }
        }

        return cells;
    }

    private static HashSet<(int Column, int Row)> OutlineOf(Dictionary<(int Column, int Row), CropInk> cells)
    {
        HashSet<(int, int)> outline = [.. cells.Where(cell => cell.Value == CropInk.Outline).Select(cell => cell.Key)];
        foreach ((int column, int row) in cells.Keys)
        {
            foreach ((int, int) side in (ReadOnlySpan<(int, int)>)[(column - 1, row), (column + 1, row), (column, row - 1), (column, row + 1)])
            {
                if (!cells.ContainsKey(side))
                {
                    _ = outline.Add(side);
                }
            }
        }

        return outline;
    }

    private static void Cover(List<CropBlock> blocks, HashSet<(int Column, int Row)> wanted, HashSet<(int Column, int Row)> allowed, CropInk ink)
    {
        foreach ((int column, int row, int columns, int rows) in CellCover.Of(wanted, allowed))
        {
            blocks.Add(new CropBlock(column, row, columns, rows, ink));
        }
    }
}
