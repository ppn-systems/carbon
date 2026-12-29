// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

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
        List<CropBlock> blocks = [];
        foreach (bool head in (bool[])[true, false])
        {
            CoverOutline(blocks, outline, cells, sketch.Hinge, head);
        }

        foreach (bool head in (bool[])[true, false])
        {
            CoverPaint(blocks, cells, sketch.Hinge, head);
        }

        return new CropPicture(sketch.Hinge, [.. blocks], sketch.Rise);
    }

    // The outline of one half may run under any colour of that half.
    private static void CoverOutline(
        List<CropBlock> blocks, HashSet<(int Column, int Row)> outline, Dictionary<(int Column, int Row), CropInk> cells, int hinge, bool head)
    {
        HashSet<(int Column, int Row)> wanted = [];
        foreach ((int Column, int Row) cell in outline)
        {
            if ((cell.Row < hinge) == head)
            {
                _ = wanted.Add(cell);
            }
        }

        HashSet<(int Column, int Row)> allowed = [.. wanted];
        foreach ((int Column, int Row) cell in cells.Keys)
        {
            if ((cell.Row < hinge) == head)
            {
                _ = allowed.Add(cell);
            }
        }

        Cover(blocks, wanted, allowed, CropInk.Outline);
    }

    // The widest ink first, so that it may run under the inks painted after it, never over the ones before.
    private static void CoverPaint(List<CropBlock> blocks, Dictionary<(int Column, int Row), CropInk> cells, int hinge, bool head)
    {
        SortedDictionary<CropInk, HashSet<(int Column, int Row)>> byInk = [];
        foreach (((int Column, int Row) cell, CropInk ink) in cells)
        {
            if (ink == CropInk.Outline || (cell.Row < hinge) != head)
            {
                continue;
            }

            if (!byInk.TryGetValue(ink, out HashSet<(int Column, int Row)>? held))
            {
                byInk[ink] = held = [];
            }

            _ = held.Add(cell);
        }

        List<CropInk> inks = [.. byInk.Keys];
        inks.Sort((a, b) => byInk[a].Count == byInk[b].Count ? a.CompareTo(b) : byInk[b].Count.CompareTo(byInk[a].Count));
        for (int i = 0; i < inks.Count; i++)
        {
            HashSet<(int Column, int Row)> allowed = [];
            for (int j = i; j < inks.Count; j++)
            {
                allowed.UnionWith(byInk[inks[j]]);
            }

            Cover(blocks, byInk[inks[i]], allowed, inks[i]);
        }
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
        HashSet<(int, int)> outline = [];
        foreach (((int column, int row), CropInk ink) in cells)
        {
            if (ink == CropInk.Outline)
            {
                _ = outline.Add((column, row));
            }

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
