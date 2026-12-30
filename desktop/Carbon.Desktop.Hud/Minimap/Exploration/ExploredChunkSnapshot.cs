// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.Exploration;

/// <summary>
/// Compact terrain snapshot (<c>Chunk2D.Size * Chunk2D.Size</c> RGBA pixels + biome IDs) retained after a chunk leaves
/// active streaming memory so the World Map continues showing everywhere the player has explored. Immutable: a re-bake
/// makes a new snapshot, so a save in flight can read the old one while the frame goes on.
/// </summary>
internal sealed class ExploredChunkSnapshot
{
    public const int PixelByteCount = Chunk2D.Size * Chunk2D.Size * 4;
    public const int BiomeByteCount = Chunk2D.Size * Chunk2D.Size;

    public ExploredChunkSnapshot(int chunkX, int chunkY, byte[] rgbaPixels, byte[] biomes)
    {
        ArgumentNullException.ThrowIfNull(rgbaPixels);
        ArgumentNullException.ThrowIfNull(biomes);
        if (rgbaPixels.Length != PixelByteCount)
        {
            throw new ArgumentException($"Expected {PixelByteCount} pixel bytes.", nameof(rgbaPixels));
        }

        if (biomes.Length != BiomeByteCount)
        {
            throw new ArgumentException($"Expected {BiomeByteCount} biome bytes.", nameof(biomes));
        }

        this.ChunkX = chunkX;
        this.ChunkY = chunkY;
        this.RgbaPixels = rgbaPixels;
        this.Biomes = biomes;
    }

    public int ChunkX { get; }

    public int ChunkY { get; }

    public byte[] RgbaPixels { get; }

    public byte[] Biomes { get; }

    /// <summary>One more than the snapshot this one re-baked, so the GPU atlas detects updates.</summary>
    public int BakeVersion { get; init; } = 1;
}
