// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Common;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>The rock of a streaming world, loaded or not.</summary>
internal readonly struct WorldRock(ChunkWorld2D world) : IRockMap
{
    /// <inheritdoc/>
    public bool IsRock(int tileX, int tileY)
    {
        MapTile tile = world.Ground.PeekTile(tileX, tileY);
        return CavernRock.IsRock(in tile);
    }
}
