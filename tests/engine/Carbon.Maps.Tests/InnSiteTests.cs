// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Maps.Tests;

/// <summary>Where wayfarer inns stand, and that a traveller walks into each (ADR-212 D1, D2).</summary>
public sealed class InnSiteTests(ITestOutputHelper output)
{
    // Cells to each side of the origin: a square of 6400 tiles a side.
    private const int Half = 4;

    public static TheoryData<ulong> Seeds => new() { 1UL, 2UL, 777UL, 1337UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Inns_StandInTheThreeLands_FarFromVillagesAndClearOfOtherPlaces(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        List<PlaceSite> inns = [.. Inns(generator, Half)];
        Dictionary<BiomeKind, int> lands = [];
        double villageNearest = double.MaxValue;
        double innNearest = double.MaxValue;
        foreach (PlaceSite inn in inns)
        {
            BiomeKind land = generator.SampleTile(inn.TileX, inn.TileY).Biome;
            lands[land] = lands.GetValueOrDefault(land) + 1;

            generator.Landmarks.TryFindNearestVillage(inn.TileX, inn.TileY, BoardReading.VillageSiteRadius, out PointOfInterest village)
                .Should().BeTrue();
            villageNearest = Math.Min(villageNearest, Distance(inn, village.TileX, village.TileY));
            generator.Landmarks.IsNearAny(inn.TileX, inn.TileY, InnSites.SiteClearance).Should().BeFalse();
            generator.Caves.TryGetNearTile(inn.TileX, inn.TileY, InnSites.SiteClearance, out _).Should().BeFalse();
            generator.Outposts.IsWithin(inn.TileX, inn.TileY, InnSites.SiteClearance).Should().BeFalse();
            generator.Balloons.IsWithin(inn.TileX, inn.TileY, InnSites.SiteClearance).Should().BeFalse();
            foreach (PlaceSite other in inns.Where(other => other != inn))
            {
                innNearest = Math.Min(innNearest, Distance(inn, other.TileX, other.TileY));
            }
        }

        output.WriteLine(
            $"seed {seed}: {string.Join(", ", lands.Select(land => $"{land.Key} {land.Value}"))}; " +
            $"nearest village {villageNearest:0}, nearest inn to inn {innNearest:0}");
        lands.Keys.Should().HaveCount(3).And.Contain(
            [BiomeKind.VolcanicAshland, BiomeKind.AlpinePeaks, BiomeKind.RedMesa]);
        villageNearest.Should().BeGreaterThanOrEqualTo(InnSites.VillageClearance);
        innNearest.Should().BeGreaterThanOrEqualTo(200, "each keeps a hundred tiles from the borders of its own cell");
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Inn_HasLevelGroundUnderItsWholeFootprint(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        foreach (PlaceSite inn in Inns(generator, Half))
        {
            byte level = generator.SampleTile(inn.TileX, inn.TileY).HeightLevel;
            for (int y = -InnLayouts.DoorstepY; y < InnLayouts.Height - InnLayouts.DoorstepY; y++)
            {
                for (int x = -InnLayouts.DoorX; x < InnLayouts.Width - InnLayouts.DoorX; x++)
                {
                    generator.SampleTile(inn.TileX + x, inn.TileY + y).HeightLevel
                        .Should().Be(level, $"inn at ({inn.TileX}, {inn.TileY}) stands on one level, also {x},{y} from its step");
                }
            }
        }
    }

    [Fact]
    public void Inns_AreTheSameWhateverOrderTheyAreAskedIn()
    {
        ProceduralWorldGenerator other = new(2UL);
        List<PlaceSite> backwards = [];
        for (int cellY = 1; cellY >= -2; cellY--)
        {
            for (int cellX = 1; cellX >= -2; cellX--)
            {
                backwards.Add(other.Places[0].GetCell(cellX, cellY));
            }
        }

        backwards.Where(site => site.Exists).Should().BeEquivalentTo(Inns(SharedGenerators.ForSeed(2UL), 2));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Inn_FromOutside_IsWalkedIntoAndEveryBedReached(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        ReachCount count = new();
        List<string> failures = [];
        InnSites sites = (InnSites)generator.Places[0];
        IEnumerable<PlaceSite> chosen = Inns(generator, Half)
            .GroupBy(site => generator.SampleTile(site.TileX, site.TileY).Biome)
            .SelectMany(land => land.Take(3));
        foreach (PlaceSite inn in chosen)
        {
            ChunkWorld2D world = new(generator);
            GeneratedReachWorld place = new(world, count, failures);
            place.Load(inn.TileX, inn.TileY, 32);
            new GeneratedSiteStreamer(world)
                .EnsureAround(Chunk2D.ToChunkCoord(inn.TileX), Chunk2D.ToChunkCoord(inn.TileY), 1)
                .Should().BeGreaterThan(0);
            string name = $"seed {seed} inn at ({inn.TileX}, {inn.TileY}) variant {inn.Variant}";

            // Fourteen tiles south of the door: past the yard and the level ground about it.
            place.Walk(inn.TileX, inn.TileY + 14, inn.TileX, inn.TileY, 24);
            place.Things(inn.TileX, inn.TileY - 3, 8, name);
            (int keeperX, int keeperY) = sites.KeeperTile(in inn);
            place.Person(keeperX, keeperY, name);
        }

        output.WriteLine($"seed {seed}: {count}");
        failures.Should().BeEmpty();
        count.Unexplained.Should().Be(0);
    }

    private static IEnumerable<PlaceSite> Inns(ProceduralWorldGenerator generator, int half)
    {
        for (int cellY = -half; cellY < half; cellY++)
        {
            for (int cellX = -half; cellX < half; cellX++)
            {
                PlaceSite site = generator.Places[0].GetCell(cellX, cellY);
                if (site.Exists)
                {
                    yield return site;
                }
            }
        }
    }

    private static double Distance(PlaceSite inn, int x, int y) =>
        Math.Sqrt(Math.Pow(inn.TileX - (double)x, 2) + Math.Pow(inn.TileY - (double)y, 2));
}
