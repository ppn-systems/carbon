// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.World.Terrain.Baking;
using Carbon.App.Rendering.World.Terrain.Underground;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Lava is painted ahead over several frames, so that no frame pays for a whole lake.</summary>
public sealed class LavaPaintAheadTests
{
    [Fact]
    public void Prepare_ALakeWithNoTimeToSpare_TakesSeveralCallsAndBakesTheSamePicture()
    {
        ChunkWorld2D world = new(new UnderworldWorldGenerator(1337UL), tileSize: 32f);
        Chunk2D chunk = FindLake(world);
        ChunkGeometryBaker ahead = new();

        int calls = 1;
        while (!ahead.Prepare(chunk, world, static () => false))
        {
            calls++;
        }

        calls.Should().BeGreaterThan(10);
        Bake(ahead, chunk, world).Should().Equal(Bake(new ChunkGeometryBaker(), chunk, world));
    }

    [Fact]
    public void Prepare_ALandWithoutLava_IsReadyAtOnce()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), tileSize: 32f);

        new ChunkGeometryBaker().Prepare(world.Chunks.GetOrCreate(0, 0), world, static () => false).Should().BeTrue();
    }

    [Fact]
    public void LavaTiles_WhenFull_DropsTheOldestTileAndKeepsNoneForAnotherSignature()
    {
        LavaTiles kept = new();
        _ = kept.Keep(0L, 1u);
        kept.TryGet(0L, 1u, out _).Should().BeTrue();
        kept.TryGet(0L, 2u, out _).Should().BeFalse("the lava around it changed");

        for (long key = 1; key <= 4096; key++)
        {
            _ = kept.Keep(key, 1u);
        }

        kept.TryGet(0L, 1u, out _).Should().BeFalse();
        kept.TryGet(1L, 1u, out _).Should().BeTrue();
    }

    [Fact]
    public void LavaTiles_Cleared_KeepsNothingAndFillsAgain()
    {
        LavaTiles kept = new();
        _ = kept.Keep(0L, 1u);

        kept.Clear();

        kept.TryGet(0L, 1u, out _).Should().BeFalse();
        _ = kept.Keep(1L, 1u);
        _ = kept.Keep(0L, 1u);
        kept.TryGet(1L, 1u, out _).Should().BeTrue();
        kept.TryGet(0L, 1u, out _).Should().BeTrue();
    }

    // The first chunk east of the start of which a quarter or more is lava.
    private static Chunk2D FindLake(ChunkWorld2D world)
    {
        for (int y = -20; y < 20; y++)
        {
            for (int x = 0; x < 40; x++)
            {
                Chunk2D chunk = world.Chunks.GetOrCreate(x, y);
                int lava = 0;
                for (int i = 0; i < Chunk2D.Size * Chunk2D.Size; i++)
                {
                    lava += chunk.GetTile(i % Chunk2D.Size, i / Chunk2D.Size).IsLava ? 1 : 0;
                }

                if (lava >= Chunk2D.Size * Chunk2D.Size / 4)
                {
                    return chunk;
                }
            }
        }

        throw new Xunit.Sdk.XunitException("no lake of lava was found");
    }

    private static GroundVertex[] Bake(ChunkGeometryBaker baker, Chunk2D chunk, ChunkWorld2D world)
    {
        ChunkMeshBuilder builder = new();
        baker.Bake(builder, chunk, world, art: null);
        return builder.Vertices.ToArray();
    }
}
