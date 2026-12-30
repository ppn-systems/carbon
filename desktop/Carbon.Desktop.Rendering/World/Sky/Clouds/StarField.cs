// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>Where the stars stand: thin everywhere and dense in one band across the night.</summary>
internal static class StarField
{
    public const int Step = 30;

    // The band repeats this far apart, measured down the world, and leans by the slope.
    private const float BandEvery = 760f;
    private const float Slope = 0.46f;
    private const float BandHalf = 90f;

    /// <summary>Returns how deep in the band a place lies, 0 outside to 1 in its middle.</summary>
    public static float BandAt(float x, float y)
    {
        float across = y + (x * Slope);
        float into = MathF.Abs(across - (MathF.Floor(across / BandEvery) * BandEvery) - (BandEvery / 2f));
        return Math.Max(0f, 1f - (into / BandHalf));
    }

    /// <summary>Returns the star of grid cell (gridX, gridY), if it holds one.</summary>
    public static bool TryAt(int gridX, int gridY, out Star star)
    {
        int key = unchecked((gridX * 1543) + (gridY * 97));
        float x = (gridX * Step) + (CellHash.Value(key, 401) * Step);
        float y = (gridY * Step) + (CellHash.Value(key, 402) * Step);
        float band = BandAt(x, y);
        float chance = 0.2f + (0.65f * band);
        float kind = CellHash.Value(key, 404);
        int light = kind < 0.6f ? 0 : kind < 0.9f ? 1 : 2;
        star = new Star(x, y, light, CellHash.Value(key, 405) < 0.14f);
        return CellHash.Value(key, 403) < chance;
    }
}
