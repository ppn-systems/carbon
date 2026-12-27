// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Maps.Data;

/// <summary>The measure of "within so many tiles of a tile", from the middle of that tile.</summary>
public static class TileCircle
{
    /// <summary>Gets whether <paramref name="position"/> lies within <paramref name="radius"/> tiles of the tile.</summary>
    public static bool Holds(Vector2 position, int tileX, int tileY, int radius, float tileSize)
    {
        float reach = (radius + 0.5f) * tileSize;
        Vector2 center = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        return Vector2.DistanceSquared(position, center) <= reach * reach;
    }
}
