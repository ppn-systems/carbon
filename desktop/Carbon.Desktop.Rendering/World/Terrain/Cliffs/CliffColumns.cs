// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>Rock columns lie on a grid of the world, so they run across tiles.</summary>
internal static class CliffColumns
{
    public const int Pitch = 13;

    /// <summary>Gets where column k starts, 8 to 18 units wide.</summary>
    public static float Start(int k, int line, uint salt) => (k * Pitch) + (int)(CliffHash.Of(k, line, salt) % 6u) - 2;

    /// <summary>Gets its value: neighbours differ by 6 to 10 %.</summary>
    public static float Value(int k, int line, uint salt) =>
        ((k & 1) == 0 ? 1.03f : 0.95f) + (CliffHash.Of(k, line, salt + 1u) % 3u * 0.005f);

    /// <summary>Gets whether a dark seam opens: only every second or third column.</summary>
    public static bool HasSeam(int k) => (((k % 5) + 5) % 5) is 0 or 2;
}
