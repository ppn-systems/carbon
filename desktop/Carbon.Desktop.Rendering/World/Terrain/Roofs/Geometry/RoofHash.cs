// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>The choice a piece of roof makes by where it stands, the same in every frame.</summary>
internal static class RoofHash
{
    public static uint Of(float x, float y)
    {
        unchecked
        {
            uint h = ((uint)(int)x * 374761393u) ^ ((uint)(int)y * 668265263u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }
}
