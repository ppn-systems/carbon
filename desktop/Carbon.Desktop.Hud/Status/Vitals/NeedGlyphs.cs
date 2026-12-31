// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Status.Vitals;

/// <summary>The 16 by 16 pixel marks of the need tiles: a drumstick for food, a crescent moon for rest.</summary>
internal static class NeedGlyphs
{
    /// <summary>Edge of a glyph in pixels; one bit of a row is one pixel, the highest bit leftmost.</summary>
    internal const int Size = 16;

    internal static ReadOnlySpan<ushort> Drumstick =>
    [
        0b0000000000000000,
        0b0000000001111000,
        0b0000000111111110,
        0b0000001111111110,
        0b0000011111111111,
        0b0000011111111111,
        0b0000011111111111,
        0b0000011111111110,
        0b0000001111111110,
        0b0000001111111100,
        0b0000011101110000,
        0b0000111000000000,
        0b0111110000000000,
        0b0111110000000000,
        0b0001100000000000,
        0b0001100000000000,
    ];

    internal static ReadOnlySpan<ushort> Moon =>
    [
        0b0000011110000000,
        0b0001111000000000,
        0b0011110000000000,
        0b0111100000000000,
        0b0111000000000000,
        0b1111000000000000,
        0b1111000000000000,
        0b1111000000000000,
        0b1111000000000000,
        0b1111100000000000,
        0b0111110000000010,
        0b0111111000000110,
        0b0011111111001110,
        0b0001111111111100,
        0b0000111111111000,
        0b0000001111100000,
    ];

    /// <summary>Draws <paramref name="rows"/> with its top-left corner at (<paramref name="x"/>, <paramref name="y"/>), run by run.</summary>
    internal static void Draw(GeometryBatch batch, ReadOnlySpan<ushort> rows, float x, float y, ColorRgba color)
    {
        for (int row = 0; row < rows.Length; row++)
        {
            int bits = rows[row];
            int column = 0;
            while (column < Size)
            {
                if ((bits & (0x8000 >> column)) == 0)
                {
                    column++;
                    continue;
                }

                int from = column;
                while (column < Size && (bits & (0x8000 >> column)) != 0)
                {
                    column++;
                }

                batch.FillRectangle(new RectangleF(x + from, y + row, column - from, 1f), color);
            }
        }
    }
}
