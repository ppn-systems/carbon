// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A minimap chunk baked before its neighbours had come is baked again when they do (prompt 307 D4).</summary>
public sealed class MinimapShoreMendingTests
{
    private const ulong Seed = 1337UL;
    private const float TileSize = 32f;

    // A chunk whose border has water or a ledge that only its neighbour can tell of.
    private static readonly (int X, int Y) s_shore = FindBorderChunk();

    [Fact]
    public void A_neighbour_that_arrives_mends_the_minimaps_shore()
    {
        (int x, int y) = s_shore;
        ChunkWorld2D world = World();
        _ = world.Chunks.GetOrCreate(x, y);
        MinimapTerrainCache cache = new();
        Sink sink = new();
        _ = Prepare(cache, world, sink, x, y);

        LoadSides(world, x, y);
        _ = Prepare(cache, world, sink, x, y);

        sink.Last.Should().Equal(BakedWithEverySide(x, y));
    }

    [Fact]
    public void A_chunk_with_all_its_neighbours_is_baked_once()
    {
        (int x, int y) = s_shore;
        ChunkWorld2D world = World();
        _ = world.Chunks.GetOrCreate(x, y);
        LoadSides(world, x, y);
        MinimapTerrainCache cache = new();
        Sink sink = new();

        for (int frame = 0; frame < 3; frame++)
        {
            _ = Prepare(cache, world, sink, x, y);
        }

        // The eastern neighbour leaves and comes back.
        float chunk = Chunk2D.Size * TileSize;
        world.UpdateAroundPosition(new Vector2((x - 1 + 0.5f) * chunk, (y + 0.5f) * chunk), chunkRadius: 0, evictionRadius: 1);
        world.Chunks.TryGet(x + 1, y, out _).Should().BeFalse("the case needs the neighbour gone");
        _ = Prepare(cache, world, sink, x, y);
        LoadSides(world, x, y);
        _ = Prepare(cache, world, sink, x, y);

        cache.BakeCount.Should().Be(1);
    }

    [Fact]
    public void A_missing_chunk_is_baked_before_one_is_mended()
    {
        (int x, int y) = s_shore;
        ChunkWorld2D world = World();
        _ = world.Chunks.GetOrCreate(x, y);
        MinimapTerrainCache cache = new();
        Sink sink = new();
        _ = Prepare(cache, world, sink, x, y);
        LoadSides(world, x, y);
        sink.Slots.Clear();

        _ = cache.Prepare(world, null, (x, y, x + 1, y), sink, maxBakes: 1);
        _ = cache.Prepare(world, null, (x, y, x + 1, y), sink, maxBakes: 1);

        sink.Slots.Should().Equal(Slot(x + 1), Slot(x));
    }

    private static int Slot(int chunk) => chunk & (MinimapTerrainCache.RingSize - 1);

    private static ChunkWorld2D World() => new(new ProceduralWorldGenerator(Seed), TileSize);

    private static int Prepare(MinimapTerrainCache cache, ChunkWorld2D world, Sink sink, int x, int y) =>
        cache.Prepare(world, null, (x, y, x, y), sink, maxBakes: 3);

    private static void LoadSides(ChunkWorld2D world, int x, int y)
    {
        _ = world.Chunks.GetOrCreate(x - 1, y);
        _ = world.Chunks.GetOrCreate(x + 1, y);
        _ = world.Chunks.GetOrCreate(x, y - 1);
        _ = world.Chunks.GetOrCreate(x, y + 1);
    }

    private static byte[] BakedWithEverySide(int x, int y)
    {
        ChunkWorld2D world = World();
        _ = world.Chunks.GetOrCreate(x, y);
        LoadSides(world, x, y);
        Sink sink = new();
        _ = Prepare(new MinimapTerrainCache(), world, sink, x, y);
        return sink.Last;
    }

    private static (int X, int Y) FindBorderChunk()
    {
        for (int y = 0; y < 12; y++)
        {
            for (int x = 0; x < 12; x++)
            {
                ChunkWorld2D lone = World();
                _ = lone.Chunks.GetOrCreate(x, y);
                Sink alone = new();
                _ = Prepare(new MinimapTerrainCache(), lone, alone, x, y);
                if (!alone.Last.AsSpan().SequenceEqual(BakedWithEverySide(x, y)))
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("no chunk of the search area depends on its neighbours");
    }

    private sealed class Sink : IMinimapTextureSink
    {
        public byte[] Last { get; } = new byte[Chunk2D.Size * Chunk2D.Size * 4];

        public List<int> Slots { get; } = [];

        public void UploadChunk(int slotX, int slotY, ReadOnlySpan<byte> rgba)
        {
            this.Slots.Add(slotX);
            rgba.CopyTo(this.Last);
        }
    }
}
