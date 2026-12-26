// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Testing;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-144: the two rules of the one walk, on a row of ground with one thing in the middle.</summary>
public sealed class SightAndWayRayTests
{
    private const int Row = 8;
    private const uint Walker = uint.MaxValue;
    private const uint Swimmer = uint.MaxValue & ~TerrainMask.DeepWater;
    private const uint Jumper = uint.MaxValue & ~TerrainMask.Grounded;

    private static readonly uint s_fish = TerrainMask.WaterBound(uint.MaxValue, 1, 5);

    [Fact]
    public void DeepWater_HidesNothing_AndStopsOnlyWhoCannotSwim()
    {
        ChunkWorld2D world = Plain();
        world.LayTile(8, Row, DeepWater());

        Assert.False(Hidden(world));
        Assert.True(Stopped(world, Walker));
        Assert.False(Stopped(world, Swimmer));
    }

    [Fact]
    public void ADeckOverDeepWater_IsGroundToAllButAWaterCreature()
    {
        ChunkWorld2D world = Plain();
        world.LayTile(8, Row, DeepWater());
        world.Buildings.ForcePlaceStructure(8, Row, StructureKind.WoodBridge);

        Assert.False(Hidden(world));
        Assert.False(Stopped(world, Walker));
    }

    [Fact]
    public void Water_IsAllAWaterCreaturesWayHas()
    {
        ChunkWorld2D world = Plain();
        for (int x = 2; x <= 14; x++)
        {
            world.LayTile(x, Row, DeepWater());
        }

        Assert.False(Stopped(world, s_fish));

        world.LayTile(8, Row, Ground(0));

        Assert.True(Stopped(world, s_fish));
        Assert.False(Hidden(world), "the shore between hides nothing");
    }

    [Fact]
    public void AStepInHeight_HidesAndStops_ButAJumperTakesIt()
    {
        ChunkWorld2D world = Plain();
        world.LayTile(8, Row, Ground(1));

        Assert.True(Hidden(world));
        Assert.True(Stopped(world, Walker));
        Assert.False(Stopped(world, Jumper));
    }

    [Theory]
    [InlineData(StructureKind.StoneWall, true)]
    [InlineData(StructureKind.WoodFloor, false)]
    public void WhatWasBuilt_HidesAndStopsWhenItIsSolid(StructureKind kind, bool solid)
    {
        ChunkWorld2D world = Plain();
        world.Buildings.ForcePlaceStructure(8, Row, kind);

        Assert.Equal(solid, Hidden(world));
        Assert.Equal(solid, Stopped(world, Walker));
    }

    [Fact]
    public void FromACutCorner_TheLowGroundIsInSight_BothWays_AndTheLedgeIsNot()
    {
        // A ledge east of column 8 and north of row 9: the south west corner of (8, 8) is cut away.
        ChunkWorld2D world = Plain();
        for (int y = 2; y <= Row; y++)
        {
            for (int x = 8; x <= 14; x++)
            {
                world.LayTile(x, y, Ground(1));
            }
        }

        Vector2 cut = new((8 * 32f) + 4f, (Row * 32f) + 26f);
        Vector2 low = new((5 * 32f) + 16f, (Row * 32f) + 26f);
        Vector2 sameTileAbove = new((8 * 32f) + 26f, (Row * 32f) + 4f);
        Vector2 ledge = new((11 * 32f) + 16f, (Row * 32f) + 16f);
        Assert.Equal(0, world.Surface.HeightLevelAt(cut));
        Assert.Equal(1, world.Surface.HeightLevelAt(sameTileAbove));

        Assert.False(Between(world, cut, low));
        Assert.False(Between(world, low, cut));
        Assert.True(Between(world, cut, ledge));
        Assert.True(Between(world, ledge, cut));
        Assert.True(Between(world, cut, sameTileAbove));
        Assert.True(Between(world, sameTileAbove, cut));
    }

    private static bool Between(ChunkWorld2D world, Vector2 from, Vector2 to)
    {
        Ray2D ray = new(from, Vector2.Normalize(to - from), Vector2.Distance(from, to));
        return world.Physics.RaycastSight(in ray, out _);
    }

    private static bool Hidden(ChunkWorld2D world)
    {
        Ray2D ray = Along();
        return world.Physics.RaycastSight(in ray, out _);
    }

    private static bool Stopped(ChunkWorld2D world, uint terrainMask)
    {
        Ray2D ray = Along();
        return world.Physics.RaycastWay(in ray, terrainMask, out _);
    }

    private static Ray2D Along() => new(new Vector2((4f * 32f) + 16f, (Row * 32f) + 16f), Vector2.UnitX, 8f * 32f);

    private static MapTile Ground(byte height) => new(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0, height);

    private static MapTile DeepWater() =>
        new(BiomeKind.DeepOcean, WaterDepth.ToElevation(WaterDepth.DeepFrom + 0.01f), 0.5f, 0.5f, true, 0, 0);

    private static ChunkWorld2D Plain()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(42UL), tileSize: 32f);
        _ = world.Chunks.GetOrCreate(0, 0).Props.RemoveAll(static _ => true);
        for (int y = 0; y < Chunk2D.Size; y++)
        {
            for (int x = 0; x < Chunk2D.Size; x++)
            {
                world.LayTile(x, y, Ground(0));
            }
        }

        return world;
    }
}
