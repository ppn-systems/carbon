// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Navigation;

namespace Carbon.AI.Navigation;

/// <summary>
/// The sight rule of a water creature. Deep water is solid to the terrain raycast, so it looks along the grids
/// instead: only what blocks both it and a walker (cliffs, props, structures) hides a target. Its water and the shore
/// do not. Zero-allocation.
/// </summary>
public static class WaterSight
{
    /// <summary>Whether nothing hides <paramref name="to"/> from a water creature at <paramref name="from"/>.</summary>
    /// <param name="own">The grid of the creature's water.</param>
    /// <param name="land">The grid of a walker.</param>
    /// <param name="from">Where it looks from.</param>
    /// <param name="to">What it looks at.</param>
    /// <param name="tileSize">World units per tile.</param>
    public static bool IsClear(ITileWalkabilityGrid own, ITileWalkabilityGrid land, Vector2 from, Vector2 to, float tileSize)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(land);

        int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(from, to) / (tileSize * 0.5f)));
        for (int step = 1; step <= steps; step++)
        {
            Vector2 at = Vector2.Lerp(from, to, step / (float)steps);
            int tx = (int)MathF.Floor(at.X / tileSize);
            int ty = (int)MathF.Floor(at.Y / tileSize);
            if (!own.IsWalkable(tx, ty) && !land.IsWalkable(tx, ty))
            {
                return false;
            }
        }

        return true;
    }
}
