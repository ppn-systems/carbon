// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>
/// One pine built from tiers of uneven branches. Six shapes differ in their tiers, spread and lean, so a row of them does
/// not repeat.
/// </summary>
internal static class PineShape
{
    private static readonly (int Tiers, float Spread, float Droop, int Lean)[] s_shapes =
    [
        (5, 0.30f, 0.45f, 0), (4, 0.40f, 0.60f, 1), (6, 0.25f, 0.35f, -1), (3, 0.46f, 0.55f, 0), (7, 0.22f, 0.50f, 1),
        (5, 0.36f, 0.30f, -1),
    ];

    public static int Shapes => s_shapes.Length;

    /// <summary>Draws a pine whose foot is at (<paramref name="x"/>, <paramref name="foot"/>).</summary>
    public static void Draw(ICellCanvas canvas, int x, int foot, int height, int shape, int seed, ColorRgba body, ColorRgba lit)
    {
        (int tiers, float spread, float droop, int lean) = s_shapes[shape % s_shapes.Length];
        int top = foot - height;
        int crown = Math.Max(3, height - 3);
        canvas.Fill(x - 1, foot - 5, 2, 5, body);
        canvas.Fill(x, top - 2, 1, 3, body);
        for (int row = 0; row < crown; row++)
        {
            float down = row / (float)crown;
            float inTier = down * tiers % 1f;
            int tier = (int)(down * tiers);
            float reach = (height * spread * (0.16f + (0.84f * down))) + 1f;

            // A tier widens downward and then steps back under its lowest branches.
            float width = reach * (1f - (droop * (1f - inTier)));
            int left = (int)MathF.Round(width * (0.85f + (0.3f * CellHash.Value(seed + tier, 1))));
            int right = (int)MathF.Round(width * (0.85f + (0.3f * CellHash.Value(seed + tier, 2))));
            if (row % 2 == 1)
            {
                left += CellHash.Range(seed + row, 3, -1, 1);
                right += CellHash.Range(seed + row, 4, -1, 1);
            }

            int centre = x + (int)MathF.Round(lean * (1f - down) * (1f - down) * 3f);
            int y = top + row;
            canvas.Span(centre - left, centre + right + 1, y, body);
            if (right > 1 && inTier > 0.45f)
            {
                canvas.Span(centre + right + 1 - Math.Max(1, right / 3), centre + right + 1, y, lit);
            }
        }
    }
}
