// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;

namespace Carbon.Maps.Streaming;

/// <summary>
/// What hides (ADR-144): rock and the void, a building, a solid prop and a step in height. Water never does, nor the
/// ground under a deck, and beside a deck a step counts as little as it does for the movement.
/// </summary>
internal readonly struct SightBarrier(ChunkWorld2D world) : IRayBarrier
{
    public bool Closes(int fromX, int fromY, int x, int y)
    {
        if (world.Buildings.IsSolidAt(x, y))
        {
            return true;
        }

        bool deck = world.IsBridgeAtWorld(x, y);
        MapTile tile = world.PeekTileAtWorld(x, y);
        if (!deck && tile.IsSolid && !WaterWading.IsWater(tile.Biome))
        {
            return true;
        }

        if (x == fromX && y == fromY)
        {
            return false;
        }

        return world.HasSolidPropAt(x, y) ||
            (!deck && tile.HeightLevel != world.PeekTileAtWorld(fromX, fromY).HeightLevel && !world.IsBridgeAtWorld(fromX, fromY));
    }
}
