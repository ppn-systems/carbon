// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Underground;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>The rock of a streaming world, loaded or not.</summary>
internal readonly struct WorldRock(ChunkWorld2D world) : IRockMap
{
    /// <inheritdoc/>
    public bool IsRock(int tileX, int tileY)
    {
        MapTile tile = world.PeekTileAtWorld(tileX, tileY);
        return RockNeighbourhood.IsRock(in tile);
    }
}
