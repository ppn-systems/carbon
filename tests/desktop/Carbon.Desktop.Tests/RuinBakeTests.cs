// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.World.Structures;
using Carbon.App.Rendering.World.Structures.Bakers;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the bakers make of a ruin of the underworld (prompt 480): how its walls join and what its floor costs.</summary>
public sealed class RuinBakeTests
{
    // The floor of the largest ruin, 23 tiles by 23 and the loose stones round it, as stated for the frame's budget.
    private const int GreatTempleFloorVertices = 30_000;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    [InlineData(15)]
    public void Mask_OfAWallTile_IsTheSidesAWallStandsOn(int sides)
    {
        ChunkWorld2D world = World();
        world.Buildings.ForcePlaceStructure(5, 5, StructureKind.RuinedWall);
        Neighbours expected = Neighbours.None;
        foreach ((Neighbours side, int x, int y) in new[]
        {
            (Neighbours.North, 5, 4), (Neighbours.East, 6, 5), (Neighbours.South, 5, 6), (Neighbours.West, 4, 5),
        })
        {
            if ((sides & (int)side) != 0)
            {
                world.Buildings.ForcePlaceStructure(x, y, StructureKind.RuinedWall);
                expected |= side;
            }
        }

        RuinWallBaker.Mask(world, 5, 5).Should().Be(expected);
    }

    [Theory]
    [InlineData(StructureKind.HomeHearth, true)]
    [InlineData(StructureKind.GatePillar, true)]
    [InlineData(StructureKind.RootColumn, true)]
    [InlineData(StructureKind.Rubble, false)]
    [InlineData(StructureKind.OldChest, false)]
    [InlineData(StructureKind.LeftThing, false)]
    public void Mask_BesideAPiece_RunsIntoAHearthPillarOrColumnOnly(StructureKind beside, bool runsOn)
    {
        ChunkWorld2D world = World();
        world.Buildings.ForcePlaceStructure(5, 5, StructureKind.RuinedWall);
        world.Buildings.ForcePlaceStructure(6, 5, beside);

        RuinWallBaker.Mask(world, 5, 5).Should().Be(runsOn ? Neighbours.East : Neighbours.None);
    }

    [Fact]
    public void Floor_OfAGreatTemple_KeepsWithinItsVerticesAndAllocatesNothingOnceBaked()
    {
        UnderworldWorldGenerator below = new(1337UL);
        ChunkWorld2D world = new(below);
        (RuinPlan plan, ChunkMeshBuilder builder) = (GreatTemple(below), new ChunkMeshBuilder());

        BakeFloor(builder, world, in plan);
        int vertices = builder.VertexCount;
        RuinPlan baked = plan;
        AllocationResult window = AllocationProbe.Measure(10, warmupIterations: 10, _ =>
        {
            builder.Clear();
            BakeFloor(builder, world, in baked);
        });

        vertices.Should().BeInRange(1, GreatTempleFloorVertices);
        window.Bytes.Should().Be(0L, window.ToString());
    }

    private static void BakeFloor(ChunkMeshBuilder builder, ChunkWorld2D world, in RuinPlan plan)
    {
        for (int y = plan.Top - 1; y <= plan.Top + plan.Height; y++)
        {
            for (int x = plan.Left - 1; x <= plan.Left + plan.Width; x++)
            {
                RuinFloorBaker.Bake(builder, x, y, world, 32f);
            }
        }
    }

    private static RuinPlan GreatTemple(UnderworldWorldGenerator below)
    {
        UnderworldYardSites temples = null!;
        foreach (PlaceSites sites in below.Places)
        {
            if (sites.Kind == PlaceKind.GreatTemple)
            {
                temples = (UnderworldYardSites)sites;
            }
        }

        for (int y = -3; y < 3; y++)
        {
            for (int x = -3; x < 3; x++)
            {
                PlaceSite site = temples.GetCell(x, y);
                if (site.Exists)
                {
                    return temples.PlanOf(in site);
                }
            }
        }

        throw new InvalidOperationException("The seed has a great temple near the origin.");
    }

    private static ChunkWorld2D World()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        return world;
    }
}
