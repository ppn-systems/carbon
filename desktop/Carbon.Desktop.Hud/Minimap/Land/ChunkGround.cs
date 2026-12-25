// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>What a map picture of one chunk is made from.</summary>
/// <param name="Pixels">The baked ground, RGBA, row-major, north first.</param>
/// <param name="Biomes">The biome of each tile.</param>
/// <param name="ChunkX">Chunk column in the world.</param>
/// <param name="ChunkY">Chunk row in the world.</param>
/// <param name="Explored">Which neighbours are explored; the fog comes in from the others.</param>
internal readonly ref struct ChunkGround(ReadOnlySpan<byte> Pixels, ReadOnlySpan<byte> Biomes, int ChunkX, int ChunkY, ExploredNeighbours Explored)
{
    public ReadOnlySpan<byte> Pixels { get; } = Pixels;

    public ReadOnlySpan<byte> Biomes { get; } = Biomes;

    public int ChunkX { get; } = ChunkX;

    public int ChunkY { get; } = ChunkY;

    public ExploredNeighbours Explored { get; } = Explored;
}
