// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>The scatter that places the small life above the ground, so it stands where it always stood.</summary>
internal static class SkyHash
{
    public static uint Cell(int x, int y, uint salt)
    {
        uint h = ((uint)x * 73856093u) ^ ((uint)y * 19349663u) ^ salt;
        h ^= h >> 16;
        h *= 0x85EBCA6Bu;
        h ^= h >> 13;
        return h;
    }
}
