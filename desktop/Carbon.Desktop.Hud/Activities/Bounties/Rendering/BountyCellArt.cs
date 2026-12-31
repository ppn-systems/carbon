// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Activities.Bounties.Rendering;

/// <summary>A drawing in square cells from rows of text: '#' the colour, 'o' its light, '.' its shade, anything else nothing.</summary>
internal static class BountyCellArt
{
    public static void Draw(GeometryBatch batch, ReadOnlySpan<string> rows, Vector2 center, float cell, ColorRgba color, ColorRgba light, ColorRgba shade)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (rows.IsEmpty)
        {
            return;
        }

        float left = MathF.Floor(center.X - (rows[0].Length * cell * 0.5f));
        float top = MathF.Floor(center.Y - (rows.Length * cell * 0.5f));
        for (int y = 0; y < rows.Length; y++)
        {
            string row = rows[y];
            int x = 0;
            while (x < row.Length)
            {
                // A run of one tone is one rectangle.
                int end = x + 1;
                while (end < row.Length && row[end] == row[x])
                {
                    end++;
                }

                if (row[x] is '#' or 'o' or '.')
                {
                    ColorRgba tone = row[x] == '#' ? color : row[x] == 'o' ? light : shade;
                    batch.FillRectangle(new RectangleF(left + (x * cell), top + (y * cell), (end - x) * cell, cell), tone);
                }

                x = end;
            }
        }
    }
}
