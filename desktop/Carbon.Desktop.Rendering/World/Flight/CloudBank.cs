// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// The full bank of clouds every flight begins behind: opaque from edge to edge while closed, then parting from the middle,
/// each half drifting out with its own lumps.
/// </summary>
internal static class CloudBank
{
    // How far the right half reaches under the left one, so no gap shows between them while closed.
    private const int Overlap = 26;

    /// <summary>Paints the bank <paramref name="part"/> of the way open at <paramref name="opacity"/>.</summary>
    public static void Paint(ICellCanvas canvas, in FlightView view, float part, float opacity)
    {
        int shift = (int)MathF.Ceiling(part * ((view.Columns / 2) + 70));
        byte alpha = (byte)(255f * Math.Clamp(opacity, 0f, 1f));
        if (alpha == 0 || part >= 1f)
        {
            return;
        }

        Half(canvas, in view, left: false, shift, alpha);
        Half(canvas, in view, left: true, shift, alpha);
    }

    private static void Half(ICellCanvas canvas, in FlightView view, bool left, int shift, byte alpha)
    {
        FlightPalette palette = view.Palette;
        ColorRgba body = palette.CloudBody.WithAlpha(alpha);
        ColorRgba lit = palette.CloudLit.WithAlpha(alpha);
        ColorRgba under = palette.CloudUnder.WithAlpha(alpha);
        int middle = view.Columns / 2;
        for (int y = 0; y < view.Rows; y++)
        {
            int end = middle + Edge(y, left: true) - shift;
            int start = middle - Overlap + Edge(y, left: false) + shift;

            // Where the halves still touch there is no rim: a shaded or lit edge there would draw a seam down the bank.
            bool parted = start > end;
            if (left)
            {
                canvas.Span(0, end - 3, y, body);
                canvas.Span(end - 3, end, y, parted ? under : body);
            }
            else
            {
                canvas.Span(start + 3, view.Columns, y, body);
                canvas.Span(start, start + 3, y, parted ? lit : body);
            }
        }

        // Clusters lie on each half, row over row and uneven, so the bank reads as heaped clouds; the rows lower down
        // are shaded, which gives it depth.
        int across = (view.Columns / 66) + 2;
        for (int row = 0; row * 30 < view.Rows + 40; row++)
        {
            for (int i = 0; i < across; i++)
            {
                int key = (row * 16) + i;
                int x = (i * 66) + ((row & 1) * 33) + CellHash.Range(key, 121, -20, 20);
                if ((x < middle) != left)
                {
                    continue;
                }

                bool deep = CellHash.Value(key, 124) < (row * 30f / view.Rows) - 0.25f;
                CloudCluster.Paint(
                    canvas,
                    x + (left ? -shift : shift),
                    (row * 30) + 18 + CellHash.Range(key, 122, -9, 9),
                    CellHash.Range(key, 123, 7, 16),
                    (key & 1) != 0,
                    deep ? body : lit,
                    deep ? under : body,
                    under);
            }
        }
    }

    // Lumps of uneven size bulge out of the middle, each half its own.
    private static int Edge(int y, bool left)
    {
        int seed = left ? 125 : 126;
        int lump = (int)(12f * CellNoise.At(y, 17, seed));
        int into = ((y + (left ? 7 : 19)) % 22) - 11;
        return lump + (int)(7f * MathF.Sqrt(Math.Max(0f, 1f - (into * into / 130f))));
    }
}
