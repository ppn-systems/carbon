// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>A smooth line of chance for ridges, shores and edges, from the fixed hash.</summary>
internal static class CellNoise
{
    /// <summary>Returns a value in [0, 1) that changes smoothly along <paramref name="x"/>, one knot every <paramref name="step"/> cells.</summary>
    public static float At(int x, int step, int seed)
    {
        float place = x / (float)step;
        int knot = (int)MathF.Floor(place);
        float t = place - knot;
        t = t * t * (3f - (2f * t));
        float from = CellHash.Value(knot, seed);
        return from + ((CellHash.Value(knot + 1, seed) - from) * t);
    }
}
