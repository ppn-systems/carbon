// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;
using Carbon.Physics.Obstacles;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Who may walk into lava, and where what is put down in it lies (ADR-227 D8).</summary>
public sealed class LavaGroundTests
{
    private const ulong Seed = 1337UL;
    private const float Tile = 32f;

    // A land walker that wades, a player, a creature of the fire and one of the water.
    private const uint Walker = uint.MaxValue;
    private const uint Player = uint.MaxValue & ~TerrainMask.DeepWater;
    private const uint Firewalker = uint.MaxValue & ~TerrainMask.Lava;

    [Theory]
    [InlineData(Walker, false)]
    [InlineData(Player, true)]
    [InlineData(Firewalker, true)]
    public void IsOpen_ATileOfLava_OnlyToAPlayerAndACreatureOfTheFire(uint mask, bool open)
    {
        ChunkWorld2D world = World();
        (int x, int y) = LavaBesideFloor(world);

        world.NavGrid.IsOpen(x, y, mask).Should().Be(open);
        world.NavGrid.CanTraverse(x - 1, y, x, y, mask).Should().Be(open);
    }

    [Fact]
    public void IsOpen_ATileOfLava_IsClosedToAWaterCreatureAlsoOneWithoutItsBit()
    {
        ChunkWorld2D world = World();
        (int x, int y) = LavaBesideFloor(world);

        world.NavGrid.IsOpen(x, y, TerrainMask.WaterBound(Firewalker, 1, 5)).Should().BeFalse();
    }

    [Theory]
    [InlineData(Walker, false)]
    [InlineData(Player, false)]
    [InlineData(Firewalker, true)]
    public void ForTerrainMask_TheWayItChooses_LeadsThroughLavaOnlyForACreatureOfTheFire(uint mask, bool through)
    {
        ChunkWorld2D world = World();
        (int x, int y) = LavaBesideFloor(world);

        ITileWalkabilityGrid grid = world.NavGrid.ForTerrainMask(mask);

        grid.IsWalkable(x, y).Should().Be(through);
        grid.CanTraverse(x - 1, y, x, y).Should().Be(through);
    }

    [Theory]
    [InlineData(Walker, true)]
    [InlineData(Player, false)]
    [InlineData(Firewalker, false)]
    public void ResolveCollision_ABodyPressedIntoLava_PushesOnlyWhomItStops(uint mask, bool pushed)
    {
        ChunkWorld2D world = World();
        (int x, int y) = LavaBesideFloor(world);
        Vector2 position = new((x * Tile) + 2f, (y * Tile) + (Tile * 0.5f));

        bool collided = world.Physics.ResolveCircleCollision(ref position, 7f, mask, out _);

        collided.Should().Be(pushed);
    }

    [Fact]
    public void Ashore_APlaceOnLava_IsTheNearestDryTileBesideIt()
    {
        ChunkWorld2D world = World();
        (int x, int y) = LavaBesideFloor(world);
        Vector2 inLava = new((x * Tile) + 2f, (y * Tile) + (Tile * 0.5f));

        Vector2 ashore = LavaShore.Ashore(world, inLava);

        ashore.Should().Be(TileSpace.Middle(x - 1, y, Tile));
        LavaShore.IsInLava(world, ashore).Should().BeFalse();
        LavaShore.Ashore(world, ashore).Should().Be(ashore, "dry ground is left as it is");
    }

    [Fact]
    public void Ashore_FromTheMiddleOfALake_AllocatesNothing()
    {
        ChunkWorld2D world = World();
        (int x, int y) = LavaBesideFloor(world);
        Vector2 inLava = TileSpace.Middle(x + 3, y, Tile);
        _ = LavaShore.Ashore(world, inLava);

        AllocationResult window = AllocationProbe.Measure(16, warmupIterations: 16, _ => LavaShore.Ashore(world, inLava));

        window.Bytes.Should().Be(0);
    }

    [Fact]
    public void IsLava_APoolInEveryLand_IsLavaAndNotRock()
    {
        foreach (BiomeKind land in new[] { BiomeKind.GlowcapForest, BiomeKind.SunlessShore, BiomeKind.CrystalForest, BiomeKind.SeaOfFire })
        {
            MapTile lava = new(land, 0.5f, 0.5f, 0.5f, IsSolid: true, 0, HeightLevel: 0);
            MapTile rock = lava with { HeightLevel = 2 };

            BiomeLand.IsLava(in lava).Should().BeTrue();
            lava.IsRock.Should().BeFalse();
            BiomeLand.IsLava(in rock).Should().BeFalse();
            rock.IsRock.Should().BeTrue();
        }
    }

    internal static ChunkWorld2D World() => new(new UnderworldWorldGenerator(Seed), tileSize: Tile);

    /// <summary>The west end of a stretch of lava with dry, level, empty floor before it and nothing else near.</summary>
    private static (int X, int Y) LavaBesideFloor(ChunkWorld2D world)
    {
        for (int y = -600; y < 600; y += 3)
        {
            for (int x = -600; x < 600; x++)
            {
                if (IsShore(world, x, y))
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("No shore of lava near the origin.");
    }

    private static bool IsShore(ChunkWorld2D world, int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -2; dx <= 5; dx++)
            {
                MapTile tile = world.Ground.PeekTile(x + dx, y + dy);
                bool fits = dx < 0 ? tile.IsDryGround && tile.HeightLevel == 0 : BiomeLand.IsLava(in tile);
                if (!fits)
                {
                    return false;
                }
            }
        }

        return world.NavGrid.IsWalkable(x - 1, y);
    }
}
