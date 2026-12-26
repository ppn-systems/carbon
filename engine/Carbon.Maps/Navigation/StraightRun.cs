// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Navigation;

/// <summary>Whether one can run straight from one point to another on foot.</summary>
public static class StraightRun
{
    /// <summary>
    /// Gets whether the straight way from <paramref name="from"/> to <paramref name="to"/> meets nothing that blocks, no
    /// ledge and no water one would have to swim.
    /// </summary>
    /// <param name="chunks">The world.</param>
    /// <param name="from">Start, in world units.</param>
    /// <param name="to">End, in world units.</param>
    public static bool IsOpen(ChunkWorld2D chunks, Vector2 from, Vector2 to)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        float tile = chunks.TileSize;
        TileWalkabilityGrid grid = chunks.NavGrid;
        int steps = (int)MathF.Ceiling(Vector2.Distance(from, to) / (tile * 0.25f));
        (int x, int y) = ((int)MathF.Floor(from.X / tile), (int)MathF.Floor(from.Y / tile));
        for (int i = 1; i <= steps; i++)
        {
            Vector2 at = Vector2.Lerp(from, to, i / (float)steps);
            (int nextX, int nextY) = ((int)MathF.Floor(at.X / tile), (int)MathF.Floor(at.Y / tile));
            if (nextX == x && nextY == y)
            {
                continue;
            }

            if (!grid.CanTraverse(x, y, nextX, nextY) ||
                chunks.Water.GetSwimStateAt(at) is not (SwimState.Walking or SwimState.Wading))
            {
                return false;
            }

            (x, y) = (nextX, nextY);
        }

        return true;
    }
}
