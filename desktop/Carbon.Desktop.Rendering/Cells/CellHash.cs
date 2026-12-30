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

    /// <summary>Gets 32 mixed bits of two coordinates and a salt.</summary>
    public static uint Of(int x, int y, uint salt)
    {
        uint h = ((uint)x * 0x9E3779B1u) ^ ((uint)y * 0x85EBCA77u) ^ (salt * 0xC2B2AE3Du);
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        h *= 0x297A2D39u;
        return h ^ (h >> 15);
    }

    /// <summary>Gets a draw in [0, 1) of two coordinates and a salt.</summary>
    public static float Unit(int x, int y, uint salt) => (Of(x, y, salt) >> 8) * (1f / 16777216f);
}
