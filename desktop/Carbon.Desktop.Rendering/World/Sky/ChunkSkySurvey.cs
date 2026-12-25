// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>Finds what a chunk holds of the sky: its tiles and the edge of the island in it.</summary>
internal static class ChunkSkySurvey
{
    private const int BiomeBits = 6;
    private const int BiomeMask = (1 << BiomeBits) - 1;

    public static BiomeKind BiomeOf(byte tile) => (BiomeKind)(tile & BiomeMask);

    public static RimShape ShapeOf(byte tile) => (RimShape)(tile >> BiomeBits);

    /// <summary>Fills <paramref name="sky"/> with chunk (chunkX, chunkY) of <paramref name="world"/>.</summary>
    public static void Survey(ChunkSky sky, ChunkWorld2D world, int chunkX, int chunkY)
    {
        ArgumentNullException.ThrowIfNull(sky);
        ArgumentNullException.ThrowIfNull(world);
        sky.Rim.Clear();
        sky.BakedCell = 0f;
        int baseX = chunkX * Chunk2D.Size;
        int baseY = chunkY * Chunk2D.Size;
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                RimShape shape = RimShape.Straight;
                if (SkyRim.TryAt(world, baseX + lx, baseY + ly, out RimTile rim))
                {
                    sky.Rim.Add(rim);
                    shape = rim.Shape;
                }

                BiomeKind biome = world.PeekTileAtWorld(baseX + lx, baseY + ly).Biome;
                sky.Tiles[(ly * Chunk2D.Size) + lx] = (byte)(((int)shape << BiomeBits) | ((int)biome & BiomeMask));
            }
        }
    }
}
