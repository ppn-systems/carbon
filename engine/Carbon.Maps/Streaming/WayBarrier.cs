// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using Carbon.Physics.Obstacles;

namespace Carbon.Maps.Streaming;

/// <summary>
/// What stops a body with one terrain mask as it moves (ADR-144): a building, ground closed to it and a step it cannot
/// take. A deck is ground to all but a water creature.
/// </summary>
internal readonly struct WayBarrier(ChunkWorld2D world, uint terrainMask) : IRayBarrier
{
    public bool Closes(int fromX, int fromY, int x, int y)
    {
        if (world.Buildings.IsSolidAt(x, y))
        {
            return true;
        }

        MapTile tile = world.PeekTileAtWorld(x, y);
        // Only solid ground has anything for a deck to carry a body over.
        bool deck = tile.IsSolid && !TerrainMask.IsWaterBound(terrainMask) && world.IsBridgeAtWorld(x, y);
        return ClosedGround.Closes(tile, deck, terrainMask) ||
            ((x != fromX || y != fromY) && !world.NavGrid.CanTraverse(fromX, fromY, x, y, terrainMask));
    }
}
