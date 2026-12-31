// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>
/// The shape of the rock under a rim: boulders under the lip, crags under some of them and a point under a crag, each
/// step narrower than the one above. A pure function of the world's column, so no view can change it.
/// </summary>
internal static class RockShape
{
    /// <summary>The most art pixels the rock reaches below the lip.</summary>
    public const int MaxDepth = 60;

    public const int CragEvery = 52;
    private const int BoulderEvery = 11;

    /// <summary>Returns the rock under column <paramref name="column"/> of the world.</summary>
    public static RockColumn At(int column)
    {
        int shifted = column + (int)(6f * CellNoise.At(column, 29, 500));
        int boulder = FloorDiv(shifted, BoulderEvery);
        float across = (shifted - (boulder * BoulderEvery) + 0.5f) / BoulderEvery;
        int rounded = across < 0.1f || across > 0.9f ? 2 : across < 0.2f || across > 0.8f ? 1 : 0;
        // The boulders' feet rise and fall in long waves, so the lowest step is not a ruler's line.
        int first = 9 + CellHash.Range(boulder, 501, 0, 6) + (int)(7f * CellNoise.At(column, 61, 506)) - rounded;

        Crag(column, out float fromMiddle, out int half);
        int second = first;
        int third = first;
        float acrossSecond = 0.5f;
        float acrossThird = 0.5f;
        float reach = MathF.Abs(fromMiddle);
        if (reach < half)
        {
            float shoulder = Math.Max(0f, reach - (half * 0.55f));
            second = first + 6 + (half / 3) + CellHash.Range(boulder, 502, 0, 4) - (int)(shoulder * 0.9f);
            second = Math.Max(first, second);
            acrossSecond = (fromMiddle + half) / (2f * half);
            third = second;

            float point = half * (0.4f + (0.3f * CellHash.Value(FloorDiv(column, CragEvery), 507)));
            float lean = fromMiddle - (half * 0.12f);
            if (MathF.Abs(lean) < point)
            {
                third = second + 2 + (int)((point - MathF.Abs(lean)) * 1.5f) + CellHash.Range(FloorDiv(column, 3), 503, 0, 1);
                acrossThird = (lean + point) / (2f * point);
            }
        }

        third = Math.Min(MaxDepth, third);
        return new RockColumn(first, Math.Min(second, third), third, across, acrossSecond, acrossThird);
    }

    /// <summary>Returns where the crag nearest column <paramref name="column"/> stands and how wide it is.</summary>
    public static void Crag(int column, out float fromMiddle, out int half)
    {
        int crag = FloorDiv(column, CragEvery);
        // Some stretches have no crag and some a broad one, so no beat shows along a long rim.
        float size = CellHash.Value(crag, 504);
        half = size < 0.2f ? 0 : size > 0.82f ? 24 : 9 + (int)((size - 0.2f) * 18f);
        fromMiddle = column - (crag * CragEvery) - CellHash.Range(crag, 505, half, CragEvery - half);
    }

    /// <summary>Returns the column narrowed toward an open end of the rim, <paramref name="from"/> art pixels away.</summary>
    public static RockColumn Tapered(in RockColumn rock, int from)
    {
        float share = Math.Min(1f, (from + 4) / 16f);
        return rock with { First = (int)(rock.First * share), Second = (int)(rock.Second * share), Third = (int)(rock.Third * share) };
    }

    private static int FloorDiv(int value, int by) => (int)MathF.Floor(value / (float)by);
}
