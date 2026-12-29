// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Maps.Tests;

/// <summary>Where hot springs stand, and that a traveller walks into each and round it (ADR-213).</summary>
public sealed class SpringSiteTests(ITestOutputHelper output)
{
    // Cells to each side of the origin: a square of 5600 tiles a side.
    private const int Half = 4;

    public static TheoryData<ulong> Seeds => new() { 1UL, 2UL, 777UL, 1337UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Springs_StandInTundraAndOnPeaks_ClearOfVillagesAndOtherPlaces(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        List<PlaceSite> springs = [.. Springs(generator, Half)];
        Dictionary<BiomeKind, int> lands = [];
        foreach (PlaceSite spring in springs)
        {
            BiomeKind land = generator.SampleTile(spring.TileX, spring.TileY).Biome;
            lands[land] = lands.GetValueOrDefault(land) + 1;
            generator.Landmarks.IsNearAny(spring.TileX, spring.TileY, SpringSites.SiteClearance).Should().BeFalse();
            generator.Landmarks.IsVillageWithin(spring.TileX, spring.TileY, SpringSites.VillageClearance).Should().BeFalse();
            generator.Caves.TryGetNearTile(spring.TileX, spring.TileY, SpringSites.SiteClearance, out _).Should().BeFalse();
            generator.Outposts.IsWithin(spring.TileX, spring.TileY, SpringSites.SiteClearance).Should().BeFalse();
            generator.Balloons.IsWithin(spring.TileX, spring.TileY, SpringSites.SiteClearance).Should().BeFalse();
            Of(generator, PlaceKind.Inn).IsWithin(spring.TileX, spring.TileY, SpringSites.SiteClearance).Should().BeFalse("an inn keeps its own ground");
            Of(generator, PlaceKind.Lighthouse).IsWithin(spring.TileX, spring.TileY, SpringSites.SiteClearance)
                .Should().BeFalse("a lighthouse keeps its own ground");
        }

        output.WriteLine($"seed {seed}: {springs.Count} springs: {string.Join(", ", lands.Select(land => $"{land.Key} {land.Value}"))}");
        lands.Keys.Should().HaveCount(2).And.Contain([BiomeKind.FrozenTundra, BiomeKind.AlpinePeaks]);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Spring_FromTheSouth_IsWadedInto_AndWalkedRound(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        ReachCount count = new();
        IEnumerable<PlaceSite> chosen = Springs(generator, Half)
            .GroupBy(site => generator.SampleTile(site.TileX, site.TileY).Biome)
            .SelectMany(land => land.Take(3));
        foreach (PlaceSite spring in chosen)
        {
            ChunkWorld2D world = new(generator);
            GeneratedReachWorld place = new(world, count, []);
            place.Load(spring.TileX, spring.TileY, 32);
            new GeneratedSiteStreamer(world)
                .EnsureAround(Chunk2D.ToChunkCoord(spring.TileX), Chunk2D.ToChunkCoord(spring.TileY), 1)
                .Should().BeGreaterThan(0);
            (int left, int top) = SpringSites.PoolTile(in spring);
            string name = $"seed {seed} spring at ({spring.TileX}, {spring.TileY}) variant {spring.Variant}";
            Count(world, left, top, StructureKind.HotSpring).Should().Be(SpringPool.Width * SpringPool.Height, name);
            Count(world, left, top, StructureKind.SpringLantern).Should().Be(1, name);
            Count(world, left, top, StructureKind.SpringBench).Should().Be(2, name);

            place.Walk(spring.TileX, spring.TileY + 14, spring.TileX, spring.TileY, 24);

            // Every tile of the pool, and the ring of tiles about it.
            for (int y = -1; y <= SpringPool.Height; y++)
            {
                for (int x = -1; x <= SpringPool.Width; x++)
                {
                    bool furniture = world.Buildings.TryGetStructure(left + x, top + y, out StructureTile piece) &&
                        piece.Type is StructureKind.SpringLantern or StructureKind.SpringBench;
                    if (!furniture)
                    {
                        place.Walked(left + x, top + y).Should().BeTrue("{0}: ({1}, {2}) of the pool is walked to", name, x, y);
                    }
                }
            }

            SpringPool.IsBathing(world, new Vector2((left + 3.5f) * 32f, (top + 2.5f) * 32f)).Should().BeTrue(name);
            SpringPool.IsBathing(world, new Vector2((left + 0.1f) * 32f, (top + 0.1f) * 32f)).Should().BeFalse(name);
            SpringPool.IsBathing(world, new Vector2((spring.TileX + 0.5f) * 32f, (spring.TileY + 0.5f) * 32f)).Should().BeFalse(name);
        }
    }

    [Fact]
    public void Springs_AreTheSameWhateverOrderTheyAreAskedIn()
    {
        ProceduralWorldGenerator other = new(2UL);
        List<PlaceSite> backwards = [];
        for (int cellY = 1; cellY >= -2; cellY--)
        {
            for (int cellX = 1; cellX >= -2; cellX--)
            {
                backwards.Add(Of(other, PlaceKind.HotSpring).GetCell(cellX, cellY));
            }
        }

        backwards.Where(site => site.Exists).Should().BeEquivalentTo(Springs(SharedGenerators.ForSeed(2UL), 2));
    }

    private static PlaceSites Of(ProceduralWorldGenerator generator, PlaceKind kind) => generator.Places.Single(sites => sites.Kind == kind);

    private static int Count(ChunkWorld2D world, int left, int top, StructureKind kind)
    {
        int found = 0;
        for (int y = top - 3; y <= top + SpringPool.Height; y++)
        {
            for (int x = left - 3; x <= left + SpringPool.Width + 2; x++)
            {
                if (world.Buildings.TryGetStructure(x, y, out StructureTile piece) && piece.Type == kind)
                {
                    found++;
                }
            }
        }

        return found;
    }

    private static IEnumerable<PlaceSite> Springs(ProceduralWorldGenerator generator, int half)
    {
        PlaceSites sites = Of(generator, PlaceKind.HotSpring);
        for (int cellY = -half; cellY < half; cellY++)
        {
            for (int cellX = -half; cellX < half; cellX++)
            {
                PlaceSite site = sites.GetCell(cellX, cellY);
                if (site.Exists)
                {
                    yield return site;
                }
            }
        }
    }
}
