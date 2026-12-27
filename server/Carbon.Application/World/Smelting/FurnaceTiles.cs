// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Smelting;

/// <summary>The furnace standing on a tile: its structure, the chunk delta of the tile and what it holds (ADR-053).</summary>
internal sealed class FurnaceTiles(ChunkWorld2D chunkWorld)
{
    private readonly ChunkWorld2D _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));

    /// <summary>Gets whether a furnace stands on the tile.</summary>
    public bool Stands(int tileX, int tileY) =>
        _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) &&
        structure.Type == StructureKind.Furnace &&
        !structure.IsDestroyed;

    /// <summary>Gets the furnace standing on the tile and the delta that holds its contents.</summary>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <param name="delta">The delta of the tile's chunk.</param>
    /// <param name="furnace">What it holds; the default when it holds nothing.</param>
    /// <returns><see langword="true"/> when a furnace stands there.</returns>
    public bool TryGet(int tileX, int tileY, [NotNullWhen(true)] out ChunkDelta? delta, out FurnaceState furnace)
    {
        furnace = default;
        if (this.Stands(tileX, tileY) &&
            _chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out delta) &&
            delta is not null)
        {
            _ = delta.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out furnace);
            return true;
        }

        delta = null;
        return false;
    }
}
