// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Underworld;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Where the keeper of the Root Fire lairs (ADR-227 D10).</summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class UnderworldLairTests
{
    private const ulong Seed = 1337UL;
    private const int Reach = 4;

    private static List<(int CellX, int CellY, int TileX, int TileY)> LairsOf(UnderworldWorldGenerator world)
    {
        List<(int, int, int, int)> found = [];
        for (int y = -Reach; y < Reach; y++)
        {
            for (int x = -Reach; x < Reach; x++)
            {
                if (world.Lairs.TryGet(x, y, out (int TileX, int TileY) tile))
                {
                    found.Add((x, y, tile.TileX, tile.TileY));
                }
            }
        }

        return found;
    }

    [Fact]
    public void TryGet_EveryLair_StandsInItsCellAndFarFromEveryAscent()
    {
        UnderworldWorldGenerator world = new(Seed);

        List<(int CellX, int CellY, int TileX, int TileY)> lairs = LairsOf(world);

        lairs.Should().HaveCountGreaterThan(16, "a walker must be able to find one, and {0} of 64 lair cells hold one", lairs.Count);
        foreach ((int cellX, int cellY, int tileX, int tileY) in lairs)
        {
            UnderworldLairs.CellOfTile(tileX, tileY).Should().Be((cellX, cellY));
            (int caveX, int caveY) = Landmarks.CaveEntranceResolver.CellOfTile(tileX, tileY);
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (world.TryGetDeepShaft(caveX + dx, caveY + dy, out (int TileX, int TileY) shaft))
                    {
                        long x = shaft.TileX - tileX;
                        long y = shaft.TileY - tileY;
                        ((x * x) + (y * y)).Should().BeGreaterThanOrEqualTo(
                            (long)UnderworldLairs.AscentClearTiles * UnderworldLairs.AscentClearTiles,
                            "the lair at {0},{1} is far from the shaft at {2},{3}", tileX, tileY, shaft.TileX, shaft.TileY);
                    }
                }
            }
        }
    }

    [Fact]
    public void TryGet_TwoWorldsAskingInEitherOrder_TellTheSameLairs()
    {
        UnderworldWorldGenerator first = new(Seed);
        UnderworldWorldGenerator second = new(Seed);
        _ = second.Lairs.TryGet(3, 3, out _);
        _ = second.Lairs.TryGet(-4, 1, out _);

        LairsOf(second).Should().Equal(LairsOf(first));
        LairsOf(new UnderworldWorldGenerator(Seed + 1)).Should().NotEqual(LairsOf(first));
    }

    [Fact]
    public void TryGet_Lairs_AreFoundInEveryLandOnOpenFloor()
    {
        UnderworldWorldGenerator world = new(Seed);
        HashSet<BiomeKind> lands = [];

        foreach ((_, _, int tileX, int tileY) in LairsOf(world))
        {
            lands.Add(world.RegionAt(tileX, tileY));
            for (int dy = -UnderworldGround.LandingTiles; dy <= UnderworldGround.LandingTiles; dy++)
            {
                for (int dx = -UnderworldGround.LandingTiles; dx <= UnderworldGround.LandingTiles; dx++)
                {
                    MapTile tile = world.SampleTile(tileX + dx, tileY + dy);
                    tile.IsSolid.Should().BeFalse();
                    tile.IsDryGround.Should().BeTrue();
                }
            }
        }

        lands.Should().HaveCount(4).And.Contain(
            [BiomeKind.GlowcapForest, BiomeKind.SunlessShore, BiomeKind.CrystalForest, BiomeKind.SeaOfFire]);
    }

    [Fact]
    public void TryGet_AKnownCell_AllocatesNothing()
    {
        UnderworldWorldGenerator world = new(Seed);
        _ = world.Lairs.TryGet(0, 0, out _);

        AllocationResult window = AllocationProbe.Measure(64, warmupIterations: 16, _ => world.Lairs.TryGet(0, 0, out (int, int) _));

        window.Bytes.Should().Be(0);
    }
}
