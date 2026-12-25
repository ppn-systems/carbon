// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Cells;

/// <summary>A fixed scatter: the same place always gets the same value, so the picture never changes between frames.</summary>
internal static class CellHash
{
    /// <summary>Returns a value in [0, 1) for a pair of numbers.</summary>
    public static float Value(int a, int b = 0)
    {
        uint h = unchecked((uint)((a * 374761393) + (b * 668265263) + 1442695041));
        h = unchecked((h ^ (h >> 13)) * 1274126177u);
        h = unchecked((h ^ (h >> 16)) * 2246822519u);
        return ((h ^ (h >> 15)) & 0xFFFFFF) / 16777216f;
    }

    /// <summary>Returns an integer in [min, max] for a pair of numbers.</summary>
    public static int Range(int a, int b, int min, int max) => min + (int)(Value(a, b) * (max - min + 1));
}
