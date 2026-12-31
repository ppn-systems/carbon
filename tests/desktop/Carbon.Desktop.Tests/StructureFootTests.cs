// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.World.Structures.Bakers;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a thing stands on: the floor under a door and the shade under its foot.</summary>
public sealed class StructureFootTests
{
    private const float Tile = 32f;

    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    [Fact]
    public void A_door_tile_has_a_floor()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        for (int y = 4; y <= 8; y++)
        {
            for (int x = 4; x <= 8; x++)
            {
                bool rim = x == 4 || x == 8 || y == 4 || y == 8;
                Place(world, rim ? y == 8 && x == 6 ? StructureKind.WoodDoor : StructureKind.WoodWall : StructureKind.WoodFloor, x, y);
            }
        }

        ChunkMeshBuilder door = new();
        StructureTileBaker.BakeFloors(door, 6, 8, 6 * Tile, 8 * Tile, world, Tile);
        ChunkMeshBuilder room = new();
        FloorBaker.Bake(room, 6, 8, 6 * Tile, 8 * Tile, StructureKind.WoodFloor, world, Tile);

        door.VertexCount.Should().Be(room.VertexCount).And.BeGreaterThan(0);

        // A gate in the open opens into no room and takes no floor.
        Place(world, StructureKind.WoodDoor, 14, 14);
        Place(world, StructureKind.WoodFloor, 14, 13);
        ChunkMeshBuilder gate = new();
        StructureTileBaker.BakeFloors(gate, 14, 14, 14 * Tile, 14 * Tile, world, Tile);

        gate.VertexCount.Should().Be(0);
    }

    [Fact]
    public void A_post_stands_on_the_floor_beside_it_on_two_sides()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        Place(world, StructureKind.RoofPillar, 6, 6);
        Place(world, StructureKind.StoneFloor, 6, 5);

        ChunkMeshBuilder oneSide = new();
        StructureTileBaker.BakeFloors(oneSide, 6, 6, 6 * Tile, 6 * Tile, world, Tile);
        oneSide.VertexCount.Should().Be(0, "a floor on one side only ends beside the post");

        Place(world, StructureKind.StoneFloor, 5, 6);
        ChunkMeshBuilder post = new();
        StructureTileBaker.BakeFloors(post, 6, 6, 6 * Tile, 6 * Tile, world, Tile);
        ChunkMeshBuilder paving = new();
        FloorBaker.Bake(paving, 6, 6, 6 * Tile, 6 * Tile, StructureKind.StoneFloor, world, Tile);

        post.VertexCount.Should().Be(paving.VertexCount).And.BeGreaterThan(0);
    }

    [Fact]
    public void A_post_that_holds_no_roof_throws_no_square()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        Place(world, StructureKind.RoofPillar, 6, 6);
        world.Buildings.Roofs.IsRoofedAt(6, 6).Should().BeTrue("who walks there counts as under it");

        Shaded(world, 6, 6).Should().BeFalse();

        for (int y = 4; y <= 8; y++)
        {
            for (int x = 7; x <= 11; x++)
            {
                bool rim = x is 7 or 11 || y is 4 or 8;
                Place(world, rim ? StructureKind.StoneWall : StructureKind.StoneFloor, x, y);
            }
        }

        Shaded(world, 6, 6).Should().BeTrue("a post with a roof beside it stands in its shade");
    }

    // Whether the square of shade of a roof is baked over the tile: the one quad as large as the tile in that colour.
    private static bool Shaded(ChunkWorld2D world, int tx, int ty)
    {
        ChunkMeshBuilder builder = new();
        StructureTileBaker.BakeStructures(builder, tx, ty, tx * Tile, ty * Tile, world, Tile, art: null);
        uint shade = new ColorRgba(20, 30, 45, 35).PackedValue;
        foreach (GroundVertex vertex in builder.Vertices)
        {
            if (vertex.Color == shade)
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void The_shade_is_no_wider_than_the_foot_of_the_art()
    {
        VectorArtLibrary art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!);
        int checkedKinds = 0;
        foreach (StructureKind kind in Enum.GetValues<StructureKind>())
        {
            if (!art.TryGetStructure((byte)kind, out CompiledStructureArt? drawn))
            {
                continue;
            }

            Vector2 min = new(float.MaxValue);
            Vector2 max = new(float.MinValue);
            foreach (CompiledVectorShape shape in drawn.Shapes)
            {
                if (shape.Color.A == byte.MaxValue)
                {
                    Vector2 low = new(float.MaxValue);
                    Vector2 high = new(float.MinValue);
                    shape.Grow(ref low, ref high);
                    Vector2 rim = new(shape.HasOutline ? shape.OutlineThickness : 0f);
                    min = Vector2.Min(min, low - rim);
                    max = Vector2.Max(max, high + rim);
                }
            }

            if (min.X > max.X)
            {
                continue;
            }

            ChunkMeshBuilder builder = new();
            ContactShadeBaker.Foot foot = ContactShadeBaker.FootOf(
                drawn.Shapes, 0f, 0f, Tile, drawn.FootprintWidth, drawn.FootprintHeight, turns: 0);
            ContactShadeBaker.Bake(builder, in foot, Tile);
            checkedKinds++;
            foreach (GroundVertex vertex in builder.Vertices)
            {
                vertex.Position.X.Should().BeInRange(min.X + 1.49f, max.X - 1.49f, $"the shade of {kind} stays under its art");
                vertex.Position.Y.Should().BeInRange(max.Y - 1.51f, max.Y + 3.01f, $"the shade of {kind} lies at its foot");
            }
        }

        checkedKinds.Should().BeGreaterThan(20);
    }

    [Fact]
    public void Single_stones_carry_the_tint_of_the_paving()
    {
        HashSet<PavingBaker.Slab> slabs = [];
        for (int cy = 0; cy < 160; cy++)
        {
            for (int cx = 2; cx < 162; cx++)
            {
                _ = slabs.Add(PavingBaker.SlabAt(cx, cy));
            }
        }

        // Most stones are plain, a warm and a cool one in six of the small ones, and no big stone is tinted.
        slabs.Where(slab => slab.Height > 1).Should().OnlyContain(slab => slab.Hue == 0);
        foreach (int tinted in new[] { 1, 2 })
        {
            (slabs.Count(slab => slab.Hue == tinted) / (float)slabs.Count).Should().BeInRange(0.10f, 0.20f);
        }

        List<IGrouping<(int, int), PavingBaker.Slab>> blocks = [.. slabs.GroupBy(slab => (slab.BlockX, slab.BlockY))];
        (blocks.Count(block => block.Count() > 3 && block.Select(slab => slab.Hue).Distinct().Count() == 1 && block.First().Hue != 0)
            / (float)blocks.Count).Should().BeLessThan(0.01f);

        // One group of worn slabs to about forty slabs.
        int worn = slabs.Count(slab => slab.Worn);
        (worn / (float)slabs.Count).Should().BeInRange(3f / 60f, 3f / 30f);
    }

    [Fact]
    public void Bake_AStraightFootAndARoundOne_DrawABarAndThreeSteps()
    {
        ChunkMeshBuilder straight = new();
        ContactShadeBaker.Bake(straight, new ContactShadeBaker.Foot(4f, 28f, 29f, Round: false), Tile);
        ChunkMeshBuilder round = new();
        ContactShadeBaker.Bake(round, new ContactShadeBaker.Foot(4f, 28f, 29f, Round: true), Tile);

        Row(straight, 0).Should().Be((5.5f, 26.5f, 27.5f, 90));
        Row(straight, 1).Should().Be((5.5f, 26.5f, 30.5f, 45));
        straight.VertexCount.Should().Be(8);
        Row(round, 0).Should().Be((5.5f, 26.5f, 27.5f, 90));
        Row(round, 1).Should().Be((8.5f, 23.5f, 29f, 90));
        Row(round, 2).Should().Be((11.5f, 20.5f, 30.5f, 45));
        round.VertexCount.Should().Be(12);
    }

    private static (float Left, float Right, float Top, int Alpha) Row(ChunkMeshBuilder builder, int row)
    {
        GroundVertex first = builder.Vertices[row * 4];
        GroundVertex second = builder.Vertices[(row * 4) + 1];
        return (first.Position.X, second.Position.X, first.Position.Y, (int)(first.Color >> 24));
    }

    private static void Place(ChunkWorld2D world, StructureKind kind, int x, int y)
    {
        s_structures.TryGet(kind, out StructureDefinition definition).Should().BeTrue();
        StructureTile tile = definition.CreateTile();
        world.Buildings.PlaceStructure(x, y, in tile);
    }
}
