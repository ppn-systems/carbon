// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using Carbon.Physics.Obstacles;

namespace Carbon.Maps.Streaming;

/// <summary>
/// What stops a body with one terrain mask as it moves (ADR-144): a building, ground closed to it and a step it cannot
/// take. A deck is ground to all but a water creature.
/// </summary>
internal readonly struct WayBarrier(RayTerrain terrain, uint terrainMask) : IRayBarrier
{
    public static bool PassesCorners => false;

    public bool Closes(int fromX, int fromY, int x, int y)
    {
        if (terrain.Pieces.IsSolidAt(x, y))
        {
            return true;
        }

        MapTile tile = terrain.Ground.PeekTile(x, y);
        // Only solid ground has anything for a deck to carry a body over.
        bool deck = tile.IsSolid && !TerrainMask.IsWaterBound(terrainMask) && terrain.Decks.IsBridgeAt(x, y);
        return ClosedGround.Closes(tile, deck, terrainMask) ||
            ((x != fromX || y != fromY) && !terrain.Walkability.CanTraverse(
                fromX, fromY, terrain.Ground.PeekTile(fromX, fromY), x, y, in tile, terrainMask));
    }
}
