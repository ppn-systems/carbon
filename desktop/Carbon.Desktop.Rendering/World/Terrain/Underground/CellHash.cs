// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>The draw of a picture: the same place always gives the same one.</summary>
internal static class CellHash
{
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

    /// <summary>Gets a draw in [0, 1).</summary>
    public static float Unit(int x, int y, uint salt) => (Of(x, y, salt) >> 8) * (1f / 16777216f);
}
