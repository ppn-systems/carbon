// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>
/// The ring of dust a landing raises: a few clumps of one to four squares of uneven size round the place, with gaps
/// between them.
/// </summary>
internal static class DustClumps
{
    private const int Most = 4;

    /// <summary>Adds <paramref name="clumps"/> clumps about <paramref name="distance"/> out from the place.</summary>
    public static void Add(
        ulong seed,
        int clumps,
        float distance,
        float size,
        ColorRgba light,
        float alpha,
        ref ArrivalCells cells)
    {
        ColorRgba shade = ArrivalCurves.Darken(light, 0.28f);
        for (int c = 0; c < clumps; c++)
        {
            float angle = (c + ((CellNoise.At(seed, c, 11) - 0.5f) * 0.7f)) / clumps * MathF.Tau;
            float reach = distance * (0.85f + (0.3f * CellNoise.At(seed, c, 12)));
            int squares = 1 + (int)(CellNoise.At(seed, c, 13) * (Most - 0.01f));
            for (int i = 0; i < squares; i++)
            {
                int n = (c * Most) + i;
                float side = size * (0.5f + (0.9f * CellNoise.At(seed, n, 14)));
                Vector2 at = ArrivalCurves.Ring(angle, reach) +
                    new Vector2((CellNoise.At(seed, n, 15) - 0.5f) * size * 2.6f, (CellNoise.At(seed, n, 16) - 0.7f) * size * 1.3f);
                cells.Add(at, side, i % 3 == 2 ? shade : light, alpha, at.Y > 0f ? ArrivalLayer.Front : ArrivalLayer.Behind);
            }
        }
    }
}
