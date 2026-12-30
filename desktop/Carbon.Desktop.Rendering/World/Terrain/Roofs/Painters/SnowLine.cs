// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>Where the snow on a piece of a sloped roof ends: broken steps at the edges the roof shows past.</summary>
internal static class SnowLine
{
    // A short piece of roof still ends in steps a few pixels apart, as a long one does.
    private const float ShortestStep = 40f;

    private const float Px = ArtPixels.Size;

    /// <summary>
    /// The column of snow that starts at <paramref name="x"/>, the <paramref name="index"/>th of a cover that ends at
    /// <paramref name="right"/>. At an edge named in <paramref name="open"/> it stops short, or hangs over the eave; with
    /// fresh snow only <paramref name="bare"/> of what it leaves stays bare.
    /// </summary>
    public static SnowColumn ColumnAt(RectangleF roof, SnowEdge open, float x, float right, int index, float bare = 1f)
    {
        uint seed = RoofHash.Of(roof.X, roof.Y);
        float width = MathF.Min(right - x, Px * (8 + (int)((seed >> (index % 13)) % 6u)));
        if (right - x - width < 5f * Px)
        {
            width = right - x;
        }

        int kind = (int)(RoofHash.Of(x, roof.Y) % 5u);
        float from = roof.Y + ((open & SnowEdge.Top) != 0 ? Snap(roof.Height * TopGap(kind) * bare) : 0f);
        bool hangs = (open & SnowEdge.Bottom) != 0 && kind == 3;
        float to = roof.Y + roof.Height
            - ((open & SnowEdge.Bottom) == 0 ? 0f : hangs ? -2f * Px : Snap(MathF.Max(roof.Height, ShortestStep) * BottomGap(kind) * bare));
        return new SnowColumn(x, width, from, to);
    }

    /// <summary>A length on the art pixel grid.</summary>
    public static float Snap(float length) => MathF.Round(length / Px) * Px;

    // Shares of the piece left bare above a column and under it, by the kind of the column: a quarter on average.
    private static float TopGap(int kind) => kind switch { 0 => 0.05f, 1 => 0.11f, 2 => 0.04f, 3 => 0.08f, _ => 0.14f };

    private static float BottomGap(int kind) => kind switch { 0 => 0.14f, 1 => 0.24f, 2 => 0.18f, 3 => 0f, _ => 0.28f };
}
