// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Carbon.App.Hud.Minimap.Land;
using Carbon.App.Rendering.World.Terrain.Baking;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// ADR-228 D11: while a cracked wall stands, the map and the ground show what they would show had nothing been carved
/// behind it.
/// </summary>
public sealed class HiddenChamberPictureTests
{
    private const float TileSize = 32f;
    private const ulong Seed = 1337UL;
    private const int SearchCells = 40;

    [Fact]
    public void Map_BehindAStandingWall_IsTheMapOfSolidRock()
    {
        ChunkWorld2D closed = World(out HiddenChamberSite chamber);
        ChunkWorld2D rock = World(out _);
        MakeRock(rock, chamber);
        ChunkWorld2D open = World(out _);
        BreakWall(open, chamber);

        foreach ((int x, int y) in ChunksOf(chamber))
        {
            byte[] hidden = Map(closed, x, y);

            hidden.Should().Equal(Map(rock, x, y), $"the map of chunk {x},{y} shows nothing behind the wall");
            Map(open, x, y).Should().NotEqual(hidden, $"the map of chunk {x},{y} shows the chamber once the wall is down");
        }
    }

    [Fact]
    public void Ground_BehindAStandingWall_IsTheGroundOfSolidRock()
    {
        ChunkWorld2D closed = World(out HiddenChamberSite chamber);
        ChunkWorld2D rock = World(out _);
        MakeRock(rock, chamber);
        ChunkWorld2D open = World(out _);
        BreakWall(open, chamber);

        foreach ((int x, int y) in ChunksOf(chamber))
        {
            byte[] hidden = Ground(closed, x, y);

            hidden.Should().Equal(Ground(rock, x, y), $"the ground of chunk {x},{y} shows nothing behind the wall");
            Ground(open, x, y).Should().NotEqual(hidden, $"the ground of chunk {x},{y} shows the chamber once the wall is down");
        }
    }

    private static byte[] Map(ChunkWorld2D world, int chunkX, int chunkY)
    {
        byte[] pixels = new byte[Chunk2D.Size * Chunk2D.Size * 4];
        ChunkBaker.Bake(world.Chunks.GetOrCreate(chunkX, chunkY), world, null, pixels);
        return pixels;
    }

    private static byte[] Ground(ChunkWorld2D world, int chunkX, int chunkY)
    {
        ChunkMeshBuilder builder = new();
        new ChunkGeometryBaker().Bake(builder, world.Chunks.GetOrCreate(chunkX, chunkY), world, art: null);
        return MemoryMarshal.AsBytes(builder.Vertices).ToArray();
    }

    // The chunks that hold floor of the chamber.
    private static IEnumerable<(int X, int Y)> ChunksOf(HiddenChamberSite chamber) =>
        chamber.Floor.Select(t => (Chunk2D.ToChunkCoord(t.TileX), Chunk2D.ToChunkCoord(t.TileY))).Distinct();

    // The first chamber of the seed, with its chunks and those around them streamed in.
    internal static ChunkWorld2D World(out HiddenChamberSite chamber, Func<HiddenChamberSite, bool>? wanted = null)
    {
        ChunkWorld2D world = new(new CavernWorldGenerator(Seed, 0.0008f, TileSize), tileSize: TileSize);
        ICavernPocketSites sites = (ICavernPocketSites)world.Generator;
        chamber = Enumerable.Range(0, SearchCells * SearchCells)
            .Select(i => sites.HiddenChamberOf(i % SearchCells, i / SearchCells))
            .First(site => site is not null && (wanted is null || wanted(site)))!;
        foreach ((int x, int y) in ChunksOf(chamber))
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    _ = world.Chunks.GetOrCreate(x + dx, y + dy);
                }
            }
        }

        return world;
    }

    internal static void BreakWall(ChunkWorld2D world, HiddenChamberSite chamber)
    {
        (int x, int y) = chamber.Wall[0];
        world.PropEdits.Strikes.TryDamagePropAt(x, y, 100_000f, toolHarvestTier: 3, respawnAtTick: 0UL, out _).Should().BeTrue();
    }

    // The same world with the chamber never carved: its wall down, so that nothing is hidden, and its floor rock again.
    private static void MakeRock(ChunkWorld2D world, HiddenChamberSite chamber)
    {
        BreakWall(world, chamber);
        foreach ((int x, int y) in chamber.Floor)
        {
            Chunk2D chunk = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
            int localX = x - (chunk.ChunkX * Chunk2D.Size);
            int localY = y - (chunk.ChunkY * Chunk2D.Size);
            chunk.SetTile(localX, localY, chunk.GetTile(localX, localY) with { IsSolid = true, Elevation = 0.85f, HeightLevel = 2 });
        }
    }
}
