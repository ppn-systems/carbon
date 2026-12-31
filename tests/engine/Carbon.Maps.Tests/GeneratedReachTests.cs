// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Landmarks.Villages;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Maps.Tests;

/// <summary>ADR-174 and D8 of prompt 335: nothing a generator puts into a world is out of a hand's reach.</summary>
public sealed class GeneratedReachTests(ITestOutputHelper output)
{
    private const int SitesOfEachKind = 3;
    private const int CaveCells = 4;

    public static TheoryData<ulong> Seeds => new() { 1UL, 2UL, 777UL, 1337UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Villages_EveryThingAndEveryHome_IsReachedOnFoot(ulong seed)
    {
        ReachCount count = new();
        List<string> failures = [];
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        PointOfInterestKind[] kinds =
        [
            PointOfInterestKind.RiverVillage, PointOfInterestKind.MountainShrine, PointOfInterestKind.DesertVillage,
            PointOfInterestKind.SnowVillage, PointOfInterestKind.SwampVillage,
        ];
        Dictionary<PointOfInterestKind, int> visited = [];
        foreach ((int sx, int sy) in SitesOutwards(16))
        {
            PointOfInterest site = generator.Landmarks.GetSite(sx, sy);
            if (!kinds.Contains(site.Type) || visited.GetValueOrDefault(site.Type) >= SitesOfEachKind ||
                generator.Landmarks.GetLayout(sx, sy).Plots.IsEmpty)
            {
                continue;
            }

            visited[site.Type] = visited.GetValueOrDefault(site.Type) + 1;
            ChunkWorld2D world = new(generator);
            GeneratedReachWorld place = new(world, count, failures);
            int radius = site.Radius + 6;
            place.Load(site.TileX, site.TileY, radius + 8);
            _ = new VillageMaterializer(world, TestStructures.Villages, TestStructures.Shipped).Materialize(sx, sy);
            place.Walk(site.TileX, site.TileY, site.TileX, site.TileY, radius + 6);
            string name = $"seed {seed} {site.Type} at ({site.TileX}, {site.TileY})";
            place.Things(site.TileX, site.TileY, radius, name);
            foreach (VillagePlot plot in generator.Landmarks.GetLayout(sx, sy).Plots)
            {
                if (VillageBlueprint.TryGetNpcTile(plot, out int homeX, out int homeY))
                {
                    place.Person(homeX, homeY, name);
                }
            }
        }

        output.WriteLine($"seed {seed} villages {string.Join(", ", visited.Select(v => $"{v.Key}: {v.Value}"))}: {count}");
        visited.Keys.Should().Contain(
            [PointOfInterestKind.RiverVillage, PointOfInterestKind.DesertVillage, PointOfInterestKind.SnowVillage, PointOfInterestKind.SwampVillage]);
        failures.Should().BeEmpty();
        count.Unexplained.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Caves_EveryMouthExitAndCrypt_IsReachedOnFoot(ulong seed)
    {
        ReachCount count = new();
        List<string> failures = [];
        ProceduralWorldGenerator surface = SharedGenerators.ForSeed(seed);
        CavernWorldGenerator caverns = new(seed);
        int caves = 0;
        for (int cellY = -CaveCells; cellY <= CaveCells && caves < 4; cellY++)
        {
            for (int cellX = -CaveCells; cellX <= CaveCells && caves < 4; cellX++)
            {
                CaveEntranceSite site = surface.Caves.GetCell(cellX, cellY);
                if (!site.Exists)
                {
                    continue;
                }

                caves++;
                ChunkWorld2D above = new(surface);
                GeneratedReachWorld mouth = new(above, count, failures);
                mouth.Load(site.TileX, site.TileY, 24);
                _ = CavePortalMaterializer.MaterializeSite(above, surface.Structures, in site, StructureKind.CaveEntrance);
                mouth.Walk(site.TileX, site.TileY + 1, site.TileX, site.TileY, 16);
                mouth.Things(site.TileX, site.TileY, 8, $"seed {seed} mouth ({site.TileX}, {site.TileY})");

                ChunkWorld2D below = new(caverns);
                GeneratedReachWorld pocket = new(below, count, failures);
                pocket.Load(site.TileX, site.TileY, 64);
                (int spawnX, int spawnY) = site.UndergroundSpawnTile;
                _ = new CavePortalStreamer(below).EnsureAroundChunkRadius(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY), 0);
                pocket.Walk(spawnX, spawnY, site.TileX, site.TileY, 56);
                pocket.Things(site.TileX, site.TileY, 48, $"seed {seed} cavern ({site.TileX}, {site.TileY})");
            }
        }

        output.WriteLine($"seed {seed} caves {caves}: {count}");
        caves.Should().BeGreaterThan(0);
        failures.Should().BeEmpty();
        count.Unexplained.Should().Be(0);
    }

    [Fact]
    public void Skyhaven_EveryThingAndEveryPerson_IsReachedOnFootOrByAJump()
    {
        ReachCount count = new();
        List<string> failures = [];
        SkyhavenGenerator generator = new();
        ChunkWorld2D world = new(generator);
        GeneratedReachWorld place = new(world, count, failures);
        HandCraftedMapTemplate map = HandCraftedMapCatalog.Skyhaven;
        (int spawnX, int spawnY) = map.SpawnTile;
        int radius = System.Math.Max(map.Width, map.Height);
        place.Load(spawnX, spawnY, radius);
        SkyhavenLayout.MaterializeSkyhaven(world, TestStructures.Shipped);
        place.Walk(spawnX, spawnY, spawnX, spawnY, radius);
        place.Things(spawnX, spawnY, radius, "Skyhaven");
        foreach (HandCraftedNpcPlacement npc in map.Npcs)
        {
            place.Person(npc.TileX, npc.TileY, "Skyhaven");
        }

        output.WriteLine($"Skyhaven: {count}");

        // The shrine of the summit stands on a plateau one level up, which a jump climbs (ADR-174).
        failures.Should().Equal("Skyhaven: no hand reaches the AncientShrine at (0, -39)");
        failures.Clear();
        place.Walk(spawnX, spawnY, spawnX, spawnY, radius, jumps: true);
        place.Things(spawnX, spawnY, radius, "Skyhaven");
        failures.Should().BeEmpty();
        count.Unexplained.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void WildBalloons_AreReachedOnFootFromTheirPad(ulong seed)
    {
        ReachCount count = new();
        List<string> failures = [];
        ProceduralWorldGenerator generator = new(seed, structures: TestStructures.Shipped);
        int balloons = 0;
        foreach ((int cellX, int cellY) in SitesOutwards(1))
        {
            WildBalloonSite site = generator.Balloons.GetCell(cellX, cellY);
            if (!site.Exists)
            {
                continue;
            }

            balloons++;
            ChunkWorld2D world = new(generator, tileSize: 32f);
            GeneratedReachWorld place = new(world, count, failures);
            place.Load(site.TileX, site.TileY, 16);
            WildBalloonMaterializer.Materialize(world, generator.Structures, in site).Should().Be(1);
            place.Walk(site.TileX, site.TileY + WildBalloonResolver.PadReach, site.TileX, site.TileY, 16);
            place.Things(site.TileX, site.TileY, 4, "wild balloon");
        }

        output.WriteLine($"seed {seed}: {balloons} balloons: {count}");
        balloons.Should().BeGreaterThan(0);
        failures.Should().BeEmpty();
        count.Unexplained.Should().Be(0);
    }

    private static IEnumerable<(int X, int Y)> SitesOutwards(int radius) =>
        from y in Enumerable.Range(-radius, (radius * 2) + 1)
        from x in Enumerable.Range(-radius, (radius * 2) + 1)
        orderby (x * x) + (y * y), y, x
        select (x, y);
}
