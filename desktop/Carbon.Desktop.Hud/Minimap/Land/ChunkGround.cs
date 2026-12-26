// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>What a map picture of one chunk is made from.</summary>
/// <param name="Pixels">The baked ground, RGBA, row-major, north first.</param>
/// <param name="Biomes">The biome of each tile.</param>
/// <param name="ChunkX">Chunk column in the world.</param>
/// <param name="ChunkY">Chunk row in the world.</param>
/// <param name="Explored">Which neighbours are explored; the paper comes in from the others.</param>
/// <param name="Places">The marked places near the chunk, which hold the paper back.</param>
internal readonly ref struct ChunkGround(
    ReadOnlySpan<byte> Pixels, ReadOnlySpan<byte> Biomes, int ChunkX, int ChunkY, ExploredNeighbours Explored, ReadOnlySpan<MapLandmark> Places = default)
{
    public ReadOnlySpan<byte> Pixels { get; } = Pixels;

    public ReadOnlySpan<byte> Biomes { get; } = Biomes;

    public int ChunkX { get; } = ChunkX;

    public int ChunkY { get; } = ChunkY;

    public ExploredNeighbours Explored { get; } = Explored;

    public ReadOnlySpan<MapLandmark> Places { get; } = Places;
}
