// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Rift;
using Carbon.Maps.Streaming;
using Carbon.Maps.Tower;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The baked ground of the places under the ground.</summary>
public sealed class UndergroundGroundTests
{
    private const float TileSize = 32f;
    private const ulong Seed = 1337UL;

    [Fact]
    public void At_EveryKindOfPlace_IsTheOneTheGeneratorSays()
    {
        CavernWorldGenerator caves = Caves();
        (int chestX, int chestY) = FirstChest(caves);

        UndergroundPlaces.At(caves, chestX, chestY).Place.Should().Be(UndergroundPlace.Crypt);
        UndergroundPlaces.At(caves, chestX + 40, chestY + 40).Place.Should().Be(UndergroundPlace.Cave);
        for (int room = 0; room < RiftArenaLayout.RoomsPerZone; room++)
        {
            (int x, int y) = RiftArenaLayout.GetOrigin(2, room);
            UndergroundPlaces.At(Arenas(rift: true), x + 5, y + 5).Should().Be(new UndergroundSpot(UndergroundPlace.RiftRoom, room + 1));
        }

        (int tx, int ty) = TowerArenaLayout.GetOrigin(3);
        UndergroundPlaces.At(Arenas(rift: false), tx + 5, ty + 5).Place.Should().Be(UndergroundPlace.TowerArena);
        UndergroundPlaces.At(new ProceduralWorldGenerator(Seed), 0, 0).Place.Should().Be(UndergroundPlace.None);
    }

    [Fact]
    public void A_wall_is_the_same_across_chunks_and_in_any_order_of_baking()
    {
        (int chestX, int chestY) = FirstChest(Caves());
        int chunkX = Chunk2D.ToChunkCoord(chestX);
        int chunkY = Chunk2D.ToChunkCoord(chestY);
        (int X, int Y)[] chunks = [(chunkX, chunkY), (chunkX + 1, chunkY), (chunkX, chunkY - 1), (chunkX + 1, chunkY - 1)];

        List<Vector2>[] forward = BakeAll(chunks);
        (int X, int Y)[] turned = [.. Enumerable.Reverse(chunks)];
        List<Vector2>[] backward = BakeAll(turned);

        for (int i = 0; i < chunks.Length; i++)
        {
            backward[chunks.Length - 1 - i].Should().Equal(forward[i]);
        }
    }

    [Fact]
    public void Every_tile_draws_only_its_own_square()
    {
        ChunkWorld2D world = new(Arenas(rift: false), tileSize: TileSize);
        ChunkMeshBuilder builder = new();
        Chunk2D chunk = world.Chunks.GetOrCreate(0, 0);

        new ChunkGeometryBaker().Bake(builder, chunk, world, art: null);

        float span = Chunk2D.Size * TileSize;
        builder.Vertices.ToArray().Should().OnlyContain(v =>
            v.Position.X >= 0f && v.Position.X <= span && v.Position.Y >= 0f && v.Position.Y <= span);
    }

    [Fact]
    public void A_landmark_stands_on_no_walkable_tile()
    {
        ChunkWorld2D world = new(Caves(), tileSize: TileSize);
        WorldRock rock = new(world);
        HashSet<CaveLandmarkKind> kinds = new();
        for (int sy = 0; sy < 30; sy++)
        {
            for (int sx = 0; sx < 30; sx++)
            {
                if (!CaveLandmarks.TryFind(sx, sy, in rock, out CaveLandmark landmark))
                {
                    continue;
                }

                kinds.Add(landmark.Kind);
                for (int x = landmark.TileX; x < landmark.TileX + landmark.Width; x++)
                {
                    world.Ground.PeekTile(x, landmark.TileY).IsSolid.Should().BeTrue();
                    world.Ground.PeekTile(x, landmark.TileY - 1).IsSolid.Should().BeTrue();
                }
            }
        }

        kinds.Should().HaveCount(4);
    }

    private static List<Vector2>[] BakeAll((int X, int Y)[] chunks)
    {
        ChunkWorld2D world = new(Caves(), tileSize: TileSize);
        ChunkGeometryBaker baker = new();
        List<Vector2>[] baked = new List<Vector2>[chunks.Length];
        for (int i = 0; i < chunks.Length; i++)
        {
            ChunkMeshBuilder builder = new();
            baker.Bake(builder, world.Chunks.GetOrCreate(chunks[i].X, chunks[i].Y), world, art: null);
            baked[i] = [.. builder.Vertices.ToArray().Select(v => v.Position)];
        }

        return baked;
    }

    private static (int X, int Y) FirstChest(ICavernPocketSites caves)
    {
        for (int cellX = 0; cellX < 64; cellX++)
        {
            if (caves.TryGetPocketGrandHall(cellX, 0, out _, out (int TileX, int TileY) chest))
            {
                return chest;
            }
        }

        throw new InvalidOperationException("No great hall east of the origin.");
    }

    private static CavernWorldGenerator Caves() => new(Seed, 0.0008f, TileSize);

    private static TowerGenerator Arenas(bool rift) => new(Seed, 0.0008f, TileSize, StructureCatalog.LoadEmbedded(), rift);
}
