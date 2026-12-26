// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>A world by hand: level, bare ground round the origin, where nothing stands between a hand and a thing.</summary>
internal static class OpenGround
{
    private const int Span = 24;

    public static ChunkWorld2D World()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(42UL), tileSize: 32f);
        for (int y = -Span; y <= Span; y++)
        {
            for (int x = -Span; x <= Span; x++)
            {
                _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)).Props.RemoveAll(static _ => true);
                world.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0, 0));
            }
        }

        return world;
    }
}
