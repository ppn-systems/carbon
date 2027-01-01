// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.Rendering.World.Terrain.Baking;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Biomes;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class TerrainBakeTests
{
    private const ulong Seed = 1337UL;

    [Fact]
    public void BakeChunkGeometry_SameChunkTwice_ProducesIdenticalGeometry()
    {
        VectorArtLibrary art = LoadArt();
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        Chunk2D chunk = StreamAround(world, world.SpawnTile);
        ChunkMeshBuilder builder = new();
        ChunkGeometryBaker baker = new();

        baker.Bake(builder, chunk, world, art);
        int first = builder.VertexCount;
        builder.Clear();
        baker.Bake(builder, chunk, world, art);

        first.Should().BeGreaterThan(Chunk2D.Size * Chunk2D.Size * 5, "every tile bakes at least its 5-vertex gradient quad");
        builder.VertexCount.Should().Be(first);
    }

    [Fact]
    public void Bake_TwoBakersInterleaved_KeepTheirOwnWaterFeatures()
    {
        // Audit TS-11: the scratch used to be static, so a second renderer's bake overwrote the first one's results.
        VectorArtLibrary art = LoadArt();
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator);
        (int sx, int sy) = generator.SpawnTile;
        BiomeLocator.TryFind(generator, BiomeKind.ShallowWater, sx, sy, 2400, out int wx, out int wy).Should().BeTrue();
        Chunk2D water = StreamAround(world, (wx, wy));
        Chunk2D land = StreamAround(world, world.SpawnTile);
        ChunkGeometryBaker waterBaker = new();
        ChunkGeometryBaker landBaker = new();

        waterBaker.Bake(new ChunkMeshBuilder(), water, world, art);
        SpotList before = new(waterBaker.ShoreSpots);
        landBaker.Bake(new ChunkMeshBuilder(), land, world, art);

        before.Items.Should().NotBeEmpty("a chunk with a coast has spots for its foam");
        waterBaker.ShoreSpots.Should().Equal(before.Items, "another baker's bake must not touch this baker's results");
    }

    [Fact]
    public void BiomeBlueprints_EveryBiome_DefinesSurfaceAndDecalLayers()
    {
        VectorArtLibrary art = LoadArt();
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt).Should().BeTrue();
            biomeArt!.Ground.Surface.Colors.Should().NotBeEmpty();
            biomeArt.Ground.DecalLayers.Should().NotBeEmpty($"{biome} should scatter ground decals");
            foreach (BiomeDecalLayer layer in biomeArt.Ground.DecalLayers)
            {
                foreach (BiomeDecalVariant variant in layer.Variants)
                {
                    (variant.Max.X - variant.Min.X).Should().BeLessThan(30f, $"{biome}/{layer.Id} decals must fit inside a tile");
                    (variant.Max.Y - variant.Min.Y).Should().BeLessThan(30f, $"{biome}/{layer.Id} decals must fit inside a tile");
                }
            }
        }
    }

    private sealed record SpotList(IReadOnlyList<ChunkTerrainRenderer.ShoreSpot> Source)
    {
        public List<ChunkTerrainRenderer.ShoreSpot> Items { get; } = [.. Source];
    }

    private static VectorArtLibrary LoadArt() =>
        VectorArtLibrary.LoadOrDefault(TestMachine.Resources) ?? throw new InvalidOperationException("resources/art must be available to the tests");

    private static Chunk2D StreamAround(ChunkWorld2D world, (int X, int Y) tile)
    {
        Vector2 pos = new((tile.X + 0.5f) * world.TileSize, (tile.Y + 0.5f) * world.TileSize);
        world.UpdateAroundPosition(pos, chunkRadius: 1, evictionRadius: 400);
        world.Chunks.TryGet(Chunk2D.ToChunkCoord(tile.X), Chunk2D.ToChunkCoord(tile.Y), out Chunk2D? chunk).Should().BeTrue();
        return chunk!;
    }
}
