// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Building.Defence;

/// <summary>Which guard post a war horn calls (ADR-096): ring by ring from the blower, row by row within a ring.</summary>
public static class PostSearch
{
    /// <summary>
    /// Finds the first post within <paramref name="reach"/> tiles. When there is none, the tile returned is the
    /// blower's own.
    /// </summary>
    public static bool TryFind(int reach, int tileX, int tileY, Func<int, int, bool> stands, out int postX, out int postY)
    {
        ArgumentNullException.ThrowIfNull(stands);
        for (int ring = 0; ring <= reach; ring++)
        {
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == ring && stands(tileX + dx, tileY + dy))
                    {
                        postX = tileX + dx;
                        postY = tileY + dy;
                        return true;
                    }
                }
            }
        }

        postX = tileX;
        postY = tileY;
        return false;
    }
}
