// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Caverns.Motherlodes;

/// <summary>
/// The tiles a motherlode covers: the one it is anchored on and the eight round it, so that a swing at any of them meets it.
/// </summary>
public static class MotherlodeFootprint
{
    /// <summary>
    /// Finds the standing motherlode that covers a tile. <see langword="false"/> when none does.
    /// </summary>
    public static bool TryFindAnchor(ChunkWorld2D world, int tileX, int tileY, out (int X, int Y) anchor)
    {
        ArgumentNullException.ThrowIfNull(world);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (world.Props.TryGetPropAt(tileX + dx, tileY + dy, out MapProp prop) &&
                    prop.Type == MapPropKind.Motherlode &&
                    !prop.Destructibility.IsDestroyed)
                {
                    anchor = (tileX + dx, tileY + dy);
                    return true;
                }
            }
        }

        anchor = default;
        return false;
    }
}
