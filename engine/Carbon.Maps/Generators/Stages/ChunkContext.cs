// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Generators.Stages;

/// <summary>What a chunk stage gets: the chunk and the samples of its tiles in row-major order.</summary>
/// <param name="ChunkX">Chunk X.</param>
/// <param name="ChunkY">Chunk Y.</param>
/// <param name="TileSize">World units per tile.</param>
/// <param name="Tiles">The tile samples, <c>Tiles[(localY * Chunk2D.Size) + localX]</c>.</param>
public readonly ref struct ChunkContext(int ChunkX, int ChunkY, float TileSize, ReadOnlySpan<TileSample> Tiles)
{
    /// <summary>Gets the chunk X.</summary>
    public int ChunkX { get; } = ChunkX;

    /// <summary>Gets the chunk Y.</summary>
    public int ChunkY { get; } = ChunkY;

    /// <summary>Gets the world units per tile.</summary>
    public float TileSize { get; } = TileSize;

    /// <summary>Gets the tile samples in row-major order.</summary>
    public ReadOnlySpan<TileSample> Tiles { get; } = Tiles;
}
