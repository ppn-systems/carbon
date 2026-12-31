// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>Draws a sign given as rows of square cells: <c>O</c> outline, <c>L</c> lit, <c>B</c> body, <c>S</c> shade.</summary>
internal static class CellArt
{
    /// <summary>The near-black outline of every mark.</summary>
    public static readonly ColorRgba Outline = new(15, 23, 42, 255);

    /// <summary>Draws <paramref name="rows"/> centred on <paramref name="centre"/>, on whole pixels.</summary>
    public static void Draw(GeometryBatch batch, ReadOnlySpan<string> rows, Vector2 centre, float cell, in CellColors colors)
    {
        float left = MathF.Round(centre.X - (rows[0].Length * cell * 0.5f));
        float top = MathF.Round(centre.Y - (rows.Length * cell * 0.5f));
        for (int row = 0; row < rows.Length; row++)
        {
            string line = rows[row];
            int start = 0;
            for (int column = 1; column <= line.Length; column++)
            {
                if (column < line.Length && line[column] == line[start])
                {
                    continue;
                }

                if (line[start] != '.')
                {
                    batch.FillRectangle(new RectangleF(left + (start * cell), top + (row * cell), (column - start) * cell, cell), colors.Of(line[start]));
                }

                start = column;
            }
        }
    }
}
