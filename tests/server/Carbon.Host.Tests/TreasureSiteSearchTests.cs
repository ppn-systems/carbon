// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Treasure;
using Carbon.Maps;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>Where a treasure may lie (ADR-088 D5): dry land the player can walk to, away from villages.</summary>
public sealed class TreasureSiteSearchTests(ITestOutputHelper output)
{
    private const int Margin = 12;

    private static readonly MapTile s_land = new(BiomeKind.LushPlains, WorldConstants.SeaLevel + 0.05f, 0.5f, 0.5f, IsSolid: false, Variant: 0);

    [Theory]
    [InlineData("swim")]
    [InlineData("wall")]
    [InlineData("cliff")]
    public void Find_PlayerCutOffFromEverything_FindsNothing(string barrier)
    {
        (int X, int Y)? site = TreasureSiteSearch.Find((x, y) => Moated(x, y, barrier), (_, _) => false, 0, 0, 100, 200, seed: 1);

        site.Should().BeNull("a treasure past a {0} could only be reached by swimming, mining or climbing", barrier);
    }

    [Fact]
    public void Find_WadeableMoat_IsCrossed()
    {
        (int X, int Y)? site = TreasureSiteSearch.Find((x, y) => Moated(x, y, "wade"), (_, _) => false, 0, 0, 100, 200, seed: 1);

        site.Should().NotBeNull();
    }

    [Fact]
    public void Find_ExcludedGround_IsNeverChosen()
    {
        for (ulong seed = 0; seed < 50; seed++)
        {
            (int X, int Y)? site = TreasureSiteSearch.Find((_, _) => s_land, (x, _) => x > 0, 0, 0, 100, 200, seed);

            site.Should().NotBeNull();
            site!.Value.X.Should().BeLessThanOrEqualTo(0);
        }
    }

    [Fact]
    public void Find_GeneratedWorlds_GivesDryReachableGroundOutsideVillagesAtTheShippedDistance()
    {
        const int Min = 300;
        const int Max = 1200;
        int found = 0;
        for (ulong world = 1; world <= 6; world++)
        {
            ProceduralWorldGenerator generator = new(world);
            (int X, int Y) spawn = generator.SpawnTile;
            for (ulong seed = 0; seed < 5; seed++)
            {
                (int X, int Y)? site = TreasureSiteSearch.Find(
                    (x, y) => generator.SampleTile(x, y),
                    (x, y) => generator.Landmarks!.IsNearAny(x, y, Margin),
                    spawn.X,
                    spawn.Y,
                    Min,
                    Max,
                    (world * 1000) + seed);
                if (site is not { } tile)
                {
                    continue;
                }

                found++;
                double distance = Math.Sqrt(Math.Pow(tile.X - spawn.X, 2) + Math.Pow(tile.Y - spawn.Y, 2));
                distance.Should().BeInRange(Min - 1, Max + 1);
                MapTile ground = generator.SampleTile(tile.X, tile.Y);
                ground.IsSolid.Should().BeFalse();
                WaterDepth.TierOf(ground).Should().Be(WaterDepthTier.Dry);
                generator.Landmarks!.IsNearAny(tile.X, tile.Y, Margin).Should().BeFalse();
                Walks(generator, tile, spawn).Should().BeTrue($"world {world} seed {seed} hid it where nobody can walk");
            }
        }

        output.WriteLine($"{found} of 30 searches found a site");
        found.Should().BeGreaterThanOrEqualTo(27, "a used map should nearly always find a place");
    }

    // A ring of the barrier at radius 20 around the origin.
    private static MapTile Moated(int x, int y, string barrier)
    {
        double radius = Math.Sqrt((x * x) + (y * y));
        if (radius is < 20 or > 24)
        {
            return s_land;
        }

        return barrier switch
        {
            "swim" => s_land with { Biome = BiomeKind.ShallowWater, Elevation = WorldConstants.SeaLevel - WaterDepth.MediumFrom - 0.01f },
            "wade" => s_land with { Biome = BiomeKind.ShallowWater, Elevation = WorldConstants.SeaLevel - 0.005f },
            "wall" => s_land with { IsSolid = true },
            _ => s_land with { HeightLevel = 2 },
        };
    }

    // A second, separate walk of the same rules: weighted A* from the treasure back to the player, with far more room.
    private static bool Walks(ProceduralWorldGenerator generator, (int X, int Y) from, (int X, int Y) to)
    {
        PriorityQueue<(int X, int Y, int Steps), double> open = new();
        HashSet<(int X, int Y)> seen = [from];
        open.Enqueue((from.X, from.Y, 0), 0);
        ReadOnlySpan<(int X, int Y)> sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];
        while (open.TryDequeue(out (int X, int Y, int Steps) at, out _) && seen.Count < 2_000_000)
        {
            if (Math.Abs(at.X - to.X) <= 8 && Math.Abs(at.Y - to.Y) <= 8)
            {
                return true;
            }

            byte height = generator.SampleTile(at.X, at.Y).HeightLevel;
            foreach ((int dx, int dy) in sides)
            {
                (int X, int Y) next = (at.X + dx, at.Y + dy);
                if (seen.Contains(next))
                {
                    continue;
                }

                MapTile tile = generator.SampleTile(next.X, next.Y);
                if (tile.IsSolid || WaterDepth.TierOf(tile) > WaterDepthTier.Shore || Math.Abs(tile.HeightLevel - height) > 1)
                {
                    continue;
                }

                _ = seen.Add(next);
                double left = Math.Sqrt(Math.Pow(next.X - to.X, 2) + Math.Pow(next.Y - to.Y, 2));
                open.Enqueue((next.X, next.Y, at.Steps + 1), at.Steps + 1 + (3 * left));
            }
        }

        return false;
    }
}
