// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Sky.Islands;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>Finds what a chunk holds of the sky: its tiles and the edge of the island in it.</summary>
internal static class ChunkSkySurvey
{
    private const int BiomeBits = 6;
    private const int BiomeMask = (1 << BiomeBits) - 1;

    // A rim shape is a land tile's, so on a tile of the abyss the same bits say that a floor lies there.
    private const int Floored = 1 << BiomeBits;

    public static BiomeKind BiomeOf(byte tile) => (BiomeKind)(tile & BiomeMask);

    public static RimShape ShapeOf(byte tile) => (RimShape)(tile >> BiomeBits);

    /// <summary>Returns whether a tile's byte says open sky: nothing of the island and no floor on it.</summary>
    public static bool IsOpen(byte tile) => tile == (byte)BiomeKind.SkyAbyss;

    /// <summary>Returns whether tile (x, y) of <paramref name="world"/> is open sky.</summary>
    public static bool IsOpen(ChunkWorld2D world, int x, int y) =>
        world.Ground.PeekTile(x, y).Biome == BiomeKind.SkyAbyss && !StructureNeighbours.HasBridgeOrFloor(world, x, y);

    /// <summary>Fills <paramref name="sky"/> with chunk (chunkX, chunkY) of <paramref name="world"/>.</summary>
    public static void Survey(ChunkSky sky, ChunkWorld2D world, int chunkX, int chunkY)
    {
        ArgumentNullException.ThrowIfNull(sky);
        ArgumentNullException.ThrowIfNull(world);
        sky.Rim.Clear();
        sky.BakedUnit = 0f;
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

                BiomeKind biome = world.Ground.PeekTile(baseX + lx, baseY + ly).Biome;
                int packed = ((int)shape << BiomeBits) | ((int)biome & BiomeMask);
                if (biome == BiomeKind.SkyAbyss && StructureNeighbours.HasBridgeOrFloor(world, baseX + lx, baseY + ly))
                {
                    packed |= Floored;
                }

                sky.Tiles[(ly * Chunk2D.Size) + lx] = (byte)packed;
            }
        }
    }
}
