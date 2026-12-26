// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Fonts.Atlases;

/// <summary>
/// Places cells on shelves in an atlas whose height is a power of two, with empty texels between them so that linear
/// filtering never reaches a neighbour.
/// </summary>
internal static class GlyphAtlasPacker
{
    private const int CellGap = 2;
    private const int NarrowWidth = 256;
    private const int WideWidth = 1024;

    // A narrow atlas that would grow past this many rows is made wide instead.
    private const int NarrowRows = 1024;
    private const int SmallestHeight = 64;

    /// <summary>
    /// Gives each cell its place, in the order given. A cell without a width or a height takes no room and is placed at the
    /// origin.
    /// </summary>
    /// <param name="cells">The size of each cell.</param>
    /// <param name="places">Receives the top left corner of each cell.</param>
    /// <returns>The size of the atlas that holds them.</returns>
    public static (int Width, int Height) Pack(ReadOnlySpan<(int Width, int Height)> cells, Span<(int X, int Y)> places)
    {
        int width = NarrowWidth;
        int rows = Place(cells, places, width);
        if (rows > NarrowRows)
        {
            width = WideWidth;
            rows = Place(cells, places, width);
        }

        int height = SmallestHeight;
        while (height < rows)
        {
            height *= 2;
        }

        return (width, height);
    }

    // The one walk over the cells: it gives the places and the rows they need, or more than any narrow atlas has when a
    // cell is wider than the atlas.
    private static int Place(ReadOnlySpan<(int Width, int Height)> cells, Span<(int X, int Y)> places, int atlasWidth)
    {
        int x = CellGap;
        int y = CellGap;
        int shelf = 0;
        for (int i = 0; i < cells.Length; i++)
        {
            (int width, int height) = cells[i];
            if (width <= 0 || height <= 0)
            {
                places[i] = default;
                continue;
            }

            if (width + (CellGap * 2) > atlasWidth)
            {
                return int.MaxValue;
            }

            if (x + width + CellGap > atlasWidth)
            {
                x = CellGap;
                y += shelf + CellGap;
                shelf = 0;
            }

            places[i] = (x, y);
            x += width + CellGap;
            shelf = Math.Max(shelf, height);
        }

        return y + shelf + CellGap;
    }
}
