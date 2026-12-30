// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.World.Structures.Bakers;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled;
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
    public void The_low_preset_bakes_an_anvil_without_its_traces()
    {
        ChunkWorld2D world = World();
        world.Buildings.ForcePlaceStructure(8, 8, StructureKind.ForgeAnvil);
        Chunk2D chunk = world.Chunks.GetOrCreate(0, 0);
        s_art.TryGetStructure((byte)StructureKind.ForgeAnvil, out CompiledStructureArt? anvil).Should().BeTrue();
        uint[] marks = [.. anvil!.Traces.Select(mark => mark.Color.PackedValue).Except(anvil.Shapes.Select(shape => shape.Color.PackedValue))];

        ChunkMeshBuilder rich = Bake(new ChunkGeometryBaker(), chunk, world);
        ChunkMeshBuilder low = Bake(new ChunkGeometryBaker { DrawsSeamDetail = false }, chunk, world);

        rich.Vertices.ToArray().Should().Contain(vertex => marks.Contains(vertex.Color));
        low.Vertices.ToArray().Should().NotContain(vertex => marks.Contains(vertex.Color));
    }

    [Fact]
    public void A_wrecked_piece_leaves_none()
    {
        ChunkWorld2D world = World();
        world.Buildings.ForcePlaceStructure(8, 8, StructureKind.ForgeAnvil);
        VertexCountAt(world, 7, 8).Should().BeGreaterThan(0);
        world.Buildings.TryGetStructure(8, 8, out StructureTile anvil).Should().BeTrue();

        world.Buildings.PlaceStructure(8, 8, anvil.ApplyDamage(anvil.MaxDurability));

        for (int y = 7; y <= 9; y++)
        {
            for (int x = 7; x <= 9; x++)
            {
                VertexCountAt(world, x, y).Should().Be(0, "what does not stand leaves nothing");
            }
        }
    }

    // North looks south, East west, South north, West east.
    [Theory]
    [InlineData(StructureRotation.North, 2, 1, 0, 1)]
    [InlineData(StructureRotation.East, 1, 2, -1, 0)]
    [InlineData(StructureRotation.South, 2, 1, 0, -1)]
    [InlineData(StructureRotation.West, 1, 2, 1, 0)]
    public void A_stall_leaves_its_marks_before_its_front_whichever_way_it_looks(
        StructureRotation rotation, int wide, int high, int frontX, int frontY)
    {
        ChunkWorld2D world = World();
        for (int y = 0; y < high; y++)
        {
            for (int x = 0; x < wide; x++)
            {
                world.Buildings.ForcePlaceStructure(8 + x, 8 + y, StructureKind.MarketStall);
                world.Records.SetRecord(8 + x, 8 + y, new StructureRecord(1UL, (byte)x, (byte)y, rotation, StructureKind.None));
            }
        }

        int before = 0;
        int behind = 0;
        for (int y = 5; y <= 12; y++)
        {
            for (int x = 5; x <= 12; x++)
            {
                int marks = VertexCountAt(world, x, y);
                int outX = x < 8 ? x - 8 : Math.Max(0, x - (8 + wide - 1));
                int outY = y < 8 ? y - 8 : Math.Max(0, y - (8 + high - 1));
                if (Math.Abs(outX) > 1 || Math.Abs(outY) > 1)
                {
                    marks.Should().Be(0, "nothing reaches two tiles off");
                }

                if ((frontX != 0 && outX == frontX && outY == 0) || (frontY != 0 && outY == frontY && outX == 0))
                {
                    before += marks;
                }

                if ((frontX != 0 && outX == -frontX) || (frontY != 0 && outY == -frontY))
                {
                    behind += marks;
                }
            }
        }

        before.Should().BeGreaterThan(0, "the litter lies before the counter");
        behind.Should().Be(0, "and none behind it");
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
