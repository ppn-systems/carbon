// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The marks work leaves on the ground round what it is done at.</summary>
public sealed class TraceBakeTests
{
    private const float Tile = 32f;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!);

    [Theory]
    [InlineData(StructureKind.ForgeAnvil)]
    [InlineData(StructureKind.Workbench)]
    [InlineData(StructureKind.Campfire)]
    [InlineData(StructureKind.MarketStall)]
    [InlineData(StructureKind.Stove)]
    [InlineData(StructureKind.Furnace)]
    [InlineData(StructureKind.BountyBoard)]
    public void Work_leaves_its_marks_round_it_and_no_further_than_one_tile(StructureKind kind)
    {
        ChunkWorld2D world = World();
        world.Buildings.ForcePlaceStructure(8, 8, kind);
        if (kind == StructureKind.MarketStall)
        {
            world.Buildings.ForcePlaceStructure(9, 8, kind);
        }

        int beside = 0;
        for (int dy = -3; dy <= 3; dy++)
        {
            for (int dx = -3; dx <= 3; dx++)
            {
                // A stall is two tiles wide, from column 8 to 9.
                int off = System.Math.Max(System.Math.Abs(dy), dx < 0 ? -dx : dx - (kind == StructureKind.MarketStall ? 1 : 0));
                int marks = VertexCountAt(world, 8 + dx, 8 + dy);
                if (off > 1)
                {
                    marks.Should().Be(0, "nothing reaches two tiles off");
                }
                else if (off == 1)
                {
                    beside += marks;
                }
            }
        }

        beside.Should().BeGreaterThan(0, "the ground beside it is marked");
    }

    [Fact]
    public void Traces_are_the_same_whichever_chunk_is_baked_first()
    {
        // An anvil on the last column of one chunk leaves marks in the next.
        int border = Chunk2D.Size;
        ChunkGeometryBaker first = new();
        ChunkGeometryBaker second = new();
        ChunkWorld2D world = World();
        world.Buildings.ForcePlaceStructure(border - 1, 8, StructureKind.ForgeAnvil);
        Chunk2D west = world.Chunks.GetOrCreate(0, 0);
        Chunk2D east = world.Chunks.GetOrCreate(1, 0);

        ChunkMeshBuilder westFirst = Bake(first, west, world);
        ChunkMeshBuilder eastSecond = Bake(first, east, world);
        ChunkMeshBuilder eastFirst = Bake(second, east, world);
        ChunkMeshBuilder westSecond = Bake(second, west, world);

        eastFirst.Vertices.ToArray().Should().Equal(eastSecond.Vertices.ToArray());
        westFirst.Vertices.ToArray().Should().Equal(westSecond.Vertices.ToArray());
        VertexCountAt(world, border, 8).Should().BeGreaterThan(0, "the mark crosses the border");
    }

    [Fact]
    public void The_low_preset_and_a_wrecked_piece_leave_none()
    {
        ChunkWorld2D world = World();
        Chunk2D chunk = world.Chunks.GetOrCreate(0, 0);
        int bare = Bake(new ChunkGeometryBaker { DrawsSeamDetail = false }, chunk, world).VertexCount;
        world.Buildings.ForcePlaceStructure(8, 8, StructureKind.ForgeAnvil);
        int plain = Bake(new ChunkGeometryBaker { DrawsSeamDetail = false }, chunk, world).VertexCount;
        ChunkGeometryBaker rich = new();
        int traced = Bake(rich, chunk, world).VertexCount;
        int anvil = plain - bare;

        traced.Should().BeGreaterThan(Bake(rich, chunk, World()).VertexCount + anvil);
    }

    [Fact]
    public void Nothing_is_left_under_a_roof_by_a_piece_in_the_open()
    {
        ChunkWorld2D world = World();
        for (int y = 9; y <= 12; y++)
        {
            for (int x = 6; x <= 10; x++)
            {
                bool rim = x is 6 or 10 || y is 9 or 12;
                world.Buildings.ForcePlaceStructure(x, y, rim ? StructureKind.StoneWall : StructureKind.StoneFloor);
            }
        }

        world.Buildings.ForcePlaceStructure(8, 8, StructureKind.ForgeAnvil);

        world.Buildings.Roofs.IsRoofedAt(8, 9).Should().BeTrue();
        VertexCountAt(world, 8, 9).Should().Be(0);
    }

    private static int VertexCountAt(ChunkWorld2D world, int tx, int ty)
    {
        ChunkMeshBuilder builder = new();
        TraceBaker.Bake(builder, tx, ty, tx * Tile, ty * Tile, world, Tile, s_art);
        return builder.VertexCount;
    }

    private static ChunkMeshBuilder Bake(ChunkGeometryBaker baker, Chunk2D chunk, ChunkWorld2D world)
    {
        ChunkMeshBuilder builder = new();
        baker.Bake(builder, chunk, world, s_art);
        return builder;
    }

    // Grass with no structure of the generator's own.
    private static ChunkWorld2D World()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        return world;
    }
}
