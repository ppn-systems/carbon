// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Maps.Tests;

/// <summary>Where lighthouses stand, and how their piers are walked and left by boat (ADR-210 D1, D2).</summary>
public sealed class LighthouseSiteTests(ITestOutputHelper output)
{
    // Cells to each side of the origin: a square of 7200 tiles a side.
    private const int Half = 3;

    public static TheoryData<ulong> Seeds => new() { 1UL, 2UL, 777UL, 1337UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Lighthouses_StandOnTheCoast_ClearOfOtherPlaces(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        List<PlaceSite> found = [.. Lighthouses(generator, Half)];
        double nearest = double.MaxValue;
        double villageNearest = double.MaxValue;
        foreach (PlaceSite site in found)
        {
            (int x, int y) = (site.TileX, site.TileY);
            generator.SampleTile(x, y).Biome.Should().Be(BiomeKind.BeachSand);
            generator.Landmarks.TryFindNearestVillage(x, y, BoardReading.VillageSiteRadius, out PointOfInterest village)
                .Should().BeTrue();
            villageNearest = Math.Min(villageNearest, Distance(site, village.TileX, village.TileY));
            generator.Landmarks.IsNearAny(x, y, LighthouseSites.SiteClearance).Should().BeFalse();
            generator.Caves.TryGetNearTile(x, y, LighthouseSites.SiteClearance, out _).Should().BeFalse();
            generator.Outposts.IsWithin(x, y, LighthouseSites.SiteClearance).Should().BeFalse();
            generator.Balloons.IsWithin(x, y, LighthouseSites.SiteClearance).Should().BeFalse();
            if (generator.Places[0].TryFindNearest(x, y, 2, out PlaceSite inn))
            {
                Distance(site, inn.TileX, inn.TileY).Should().BeGreaterThanOrEqualTo(LighthouseSites.SiteClearance);
            }

            Distance(site, 0, 0).Should().BeGreaterThanOrEqualTo(LighthouseSites.SpawnClearance);
            foreach (PlaceSite other in found.Where(other => other != site))
            {
                nearest = Math.Min(nearest, Distance(site, other.TileX, other.TileY));
            }
        }

        int cells = 4 * Half * Half;
        output.WriteLine(
            $"seed {seed}: {found.Count} lighthouses in {cells} cells of {LighthouseSites.Cell} tiles; " +
            $"nearest lighthouse to lighthouse {nearest:0}, nearest village {villageNearest:0}");
        found.Count.Should().BeGreaterThanOrEqualTo(cells / 4, "a coast is found in many cells");
        villageNearest.Should().BeGreaterThanOrEqualTo(LighthouseSites.VillageClearance);
        nearest.Should().BeGreaterThanOrEqualTo(120, "each keeps sixty tiles from the borders of its own cell");
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Pier_RunsFromTheSandOverWater_AndEndsWhereABoatFloats(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        foreach (PlaceSite site in Lighthouses(generator, Half))
        {
            LighthousePlan plan = LighthouseSites.PlanOf(in site);
            string name = $"seed {seed} lighthouse at ({site.TileX}, {site.TileY}) way {plan.Way}";
            plan.Length.Should().BeInRange(LighthousePlan.ShortestPier, LighthousePlan.LongestPier, name);
            for (int u = 1; u < plan.Length; u++)
            {
                for (int v = 0; v <= 1; v++)
                {
                    (int x, int y) = plan.At(u, v);
                    MapTile tile = generator.SampleTile(x, y);
                    WaterWading.IsWater(tile.Biome).Should().BeTrue("{0}: the pier crosses no land at {1},{2}", name, u, v);
                    if (u >= plan.Length - LighthousePlan.AfloatTiles)
                    {
                        (WaterDepth.TierOf(tile) >= WaterDepthTier.Shallow).Should()
                            .BeTrue("{0}: the pier does not end in ankle water", name);
                    }
                }
            }

            (int endX, int endY) = plan.At(plan.Length, 0);
            (WaterDepth.TierOf(generator.SampleTile(endX, endY)) >= WaterDepthTier.Shallow).Should().BeTrue(name);
        }
    }

    [Fact]
    public void Lighthouses_AreTheSameWhateverOrderTheyAreAskedIn()
    {
        ProceduralWorldGenerator other = new(2UL);
        List<PlaceSite> backwards = [];
        for (int cellY = 1; cellY >= -2; cellY--)
        {
            for (int cellX = 1; cellX >= -2; cellX--)
            {
                backwards.Add(other.Places[1].GetCell(cellX, cellY));
            }
        }

        backwards.Where(site => site.Exists).Should().NotBeEmpty()
            .And.BeEquivalentTo(Lighthouses(SharedGenerators.ForSeed(2UL), 2));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Pier_AsBuilt_IsWalkedToItsEnd_LeftByBoat_AndTrapsNobody(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        ReachCount count = new();
        List<string> failures = [];
        foreach (PlaceSite site in Lighthouses(generator, Half).GroupBy(site => site.Variant & 3).SelectMany(way => way.Take(2)))
        {
            LighthousePlan plan = LighthouseSites.PlanOf(in site);
            ChunkWorld2D world = new(generator);
            GeneratedReachWorld place = new(world, count, failures);
            place.Load(site.TileX, site.TileY, 40);
            new GeneratedSiteStreamer(world)
                .EnsureAround(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY), 1)
                .Should().BeGreaterThan(0);
            string name = $"seed {seed} lighthouse at ({site.TileX}, {site.TileY}) way {plan.Way}";

            // From ashore, without a jump.
            (int startX, int startY) = plan.At(-3, 0);
            place.Walk(startX, startY, site.TileX, site.TileY, 30);
            (int anglerX, int anglerY) = plan.Angler;
            place.Person(anglerX, anglerY, name);
            for (int u = 0; u < plan.Length; u++)
            {
                for (int v = -LighthousePlan.HeadAside; v <= 1 + LighthousePlan.HeadAside; v++)
                {
                    (int x, int y) = plan.At(u, v);
                    if (!plan.IsDeck(u, v))
                    {
                        continue;
                    }

                    world.Buildings.TryGetStructure(x, y, out StructureTile piece).Should().BeTrue(name);
                    if (piece.Type != StructureKind.PierDeck)
                    {
                        piece.Type.Should().BeOneOf(StructureKind.MooringPost, StructureKind.FishBarrels);
                        continue;
                    }

                    place.Walked(x, y).Should().BeTrue("{0}: the planks at {1},{2} are walked to", name, u, v);
                    world.Physics.FloatsHull(Centre(x, y)).Should().BeFalse("{0}: one stands on the planks", name);
                }
            }

            // Past the end a boat floats; beside the pier a swimmer finds the way back ashore.
            (int endX, int endY) = plan.At(plan.Length, 0);
            world.Physics.FloatsHull(Centre(endX, endY)).Should().BeTrue("{0}: a boat is boarded off the end", name);
            for (int u = 1; u < plan.Length - LighthousePlan.HeadLength; u++)
            {
                foreach (int v in (ReadOnlySpan<int>)[-1, 2])
                {
                    (int x, int y) = plan.At(u, v);
                    place.Walked(x, y).Should().BeTrue("{0}: the water at {1},{2} is no trap", name, u, v);
                }
            }
        }

        failures.Should().BeEmpty();
        count.Unexplained.Should().Be(0);
    }

    private static IEnumerable<PlaceSite> Lighthouses(ProceduralWorldGenerator generator, int half)
    {
        for (int cellY = -half; cellY < half; cellY++)
        {
            for (int cellX = -half; cellX < half; cellX++)
            {
                PlaceSite site = generator.Places[1].GetCell(cellX, cellY);
                if (site.Exists)
                {
                    yield return site;
                }
            }
        }
    }

    private static Vector2 Centre(int x, int y) => new((x + 0.5f) * 32f, (y + 0.5f) * 32f);

    private static double Distance(PlaceSite site, int x, int y) =>
        Math.Sqrt(Math.Pow(site.TileX - (double)x, 2) + Math.Pow(site.TileY - (double)y, 2));
}
