// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>The numbers the cliff classes draw from.</summary>
internal static class CliffHash
{
    public static uint Of(int x, int y, uint salt)
    {
        unchecked
        {
            uint h = ((uint)x * 0x9E3779B1u) ^ ((uint)y * 0x85EBCA77u) ^ (salt * 0x27D4EB2Fu);
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            return h ^ (h >> 13);
        }
    }
}
