// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// The line where a hull meets the water: the near half of its footprint, one column of art pixels at a time, a dark row
/// with a row of foam under it, both broken. A pure function of the footprint, the column and the time.
/// </summary>
internal static class HullWaterline
{
    private const float DriftCells = 5f;

    /// <summary>Gets the height of the line at <paramref name="x"/>, from the middle of the hull, in world units.</summary>
    public static float Height(float x, float across, float along)
    {
        float t = x / across;
        return along * MathF.Sqrt(MathF.Max(0f, 1f - (t * t * t * t)));
    }

    /// <summary>Gets whether the dark row has a cell in this column.</summary>
    public static bool Shaded(int column) => Scramble(column / 6) % 7 != 0;

    /// <summary>Gets whether the foam row has a cell in this column; its gaps creep along the hull.</summary>
    public static bool Foams(int column, float time, bool still) =>
        Scramble((column + (still ? 0 : (int)(time * DriftCells))) / 3) % 5 < 3;

    private static uint Scramble(int value) => ((uint)value * 2654435761u) >> 24;
}
