// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Defence;

/// <summary>The guard posts standing in the world, the hearts of the plots (ADR-096). Call under the world lock.</summary>
internal sealed class GuardPosts(ChunkWorld2D chunkWorld)
{
    /// <summary>Gets whether a whole guard post stands on the tile.</summary>
    public bool Stands(int tileX, int tileY) =>
        chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) &&
        tile.Type == StructureKind.GuardPost &&
        !tile.IsDestroyed;

    /// <summary>Gets what is left of the post on the tile, from 1 down to 0 when none stands.</summary>
    public float DurabilityFraction(int tileX, int tileY) =>
        this.Stands(tileX, tileY) &&
        chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile post) && post.MaxDurability > 0f
            ? post.CurrentDurability / post.MaxDurability
            : 0f;
}
