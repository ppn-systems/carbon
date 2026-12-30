// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Landmarks.Places;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Where the outposts stand and how they are drawn (ADR-205 D1, D2).</summary>
public sealed class OutpostSiteTests
{
    private const ulong Seed = 1337UL;

    private static readonly ProceduralWorldGenerator s_generator = new(Seed, structures: TestStructures.Shipped);

    private static readonly (int X, int Y)[] s_cells =
        [.. from y in Enumerable.Range(-22, 45) from x in Enumerable.Range(-22, 45) select (x, y)];

    private static readonly Lazy<OutpostSite[]> s_sites =
        new(() => [.. s_cells.Select(c => s_generator.Outposts.GetCell(c.X, c.Y)).Where(site => site.Exists)]);

    [Fact]
    public void Cells_AskedInAnotherOrderByAnotherWorld_AnswerTheSame()
    {
        ProceduralWorldGenerator other = new(Seed, structures: TestStructures.Shipped);
        (int X, int Y)[] cells = [.. s_cells.Take(32)];

        OutpostSite[] forward = [.. cells.Select(c => s_generator.Outposts.GetCell(c.X, c.Y))];
        OutpostSite[] backward = [.. cells.Reverse().Select(c => other.Outposts.GetCell(c.X, c.Y)).Reverse()];

        backward.Should().Equal(forward);
    }

    [Fact]
    public void Sites_KeepEveryDistanceAndStandOnTheGroundOfTheirKind()
    {
        s_cells.Length.Should().BeGreaterThanOrEqualTo(2000);
        s_sites.Value.Length.Should().BeGreaterThan(s_cells.Length / 3, "a cell without a fit is the exception");
        s_sites.Value.Select(site => site.Kind).Distinct().Should().HaveCount(Enum.GetValues<OutpostKind>().Length);

        (int spawnX, int spawnY) = s_generator.SpawnTile;
        List<string> broken = [];
        foreach (OutpostSite site in s_sites.Value)
        {
            if (Squared(site.TileX - spawnX, site.TileY - spawnY) < Square(OutpostResolver.SpawnClearance) ||
                s_generator.Landmarks.IsNearAny(site.TileX, site.TileY, PlaceSites.SiteClearance) ||
                s_generator.Caves.TryGetNearTile(site.TileX, site.TileY, PlaceSites.SiteClearance, out _) ||
                IsNearBalloon(site) ||
                !OutpostBiomes.TryGetKind(s_generator.SampleTile(site.TileX, site.TileY).Biome, out OutpostKind kind) ||
                kind != site.Kind ||
                !IsDryAndLevel(site))
            {
                broken.Add($"{site.Kind} at {site.TileX},{site.TileY}");
            }
        }

        broken.Should().BeEmpty();
    }

    [Fact]
    public void Layouts_OfManySites_KeepTheBannerClearReachableAndGuarded()
    {
        List<string> broken = [];
        foreach (OutpostSite site in s_sites.Value.Take(600))
        {
            OutpostLayout layout = OutpostLayouts.Of(in site);
            OutpostSpot[] pieces = [.. layout.Pieces.ToArray()];
            HashSet<(int, int)> solid = [.. pieces.Where(p => p.Piece is not (StructureKind.Rubble or StructureKind.WarBanner))
                .Select(p => (p.X, p.Y))];
            if (layout.Guards.Length < 4 ||
                Math.Min(Math.Abs(layout.Leader.X), Math.Abs(layout.Leader.Y)) < 2 ||
                pieces.Count(p => p.Piece == StructureKind.WarBanner) != 1 ||
                !ReachesOutside(solid))
            {
                broken.Add($"{site.Kind} {site.Variant} at {site.TileX},{site.TileY}");
            }
        }

        broken.Should().BeEmpty();
    }

    [Fact]
    public void Layouts_OfSitesOfOneKindAndShape_DifferFromPlaceToPlace()
    {
        foreach (IGrouping<(OutpostKind, byte), OutpostSite> group in s_sites.Value.GroupBy(site => (site.Kind, site.Variant)))
        {
            OutpostSite[] sites = [.. group.Take(20)];
            string[] drawn = [.. sites.Select(site => string.Join(';', OutpostLayouts.Of(in site).Pieces.ToArray()))];

            drawn.Distinct().Count().Should().BeGreaterThan(sites.Length * 3 / 4, group.Key.ToString());
        }
    }

    private static bool ReachesOutside(HashSet<(int, int)> solid)
    {
        HashSet<(int, int)> seen = [(0, 0)];
        Stack<(int X, int Y)> open = new([(0, 0)]);
        while (open.TryPop(out (int X, int Y) at))
        {
            if (Math.Max(Math.Abs(at.X), Math.Abs(at.Y)) >= OutpostLayouts.Reach)
            {
                return true;
            }

            foreach ((int X, int Y) next in new[] { (at.X + 1, at.Y), (at.X - 1, at.Y), (at.X, at.Y + 1), (at.X, at.Y - 1) })
            {
                if (!solid.Contains(next) && seen.Add(next))
                {
                    open.Push(next);
                }
            }
        }

        return false;
    }

    private static long Square(long value) => value * value;

    private static long Squared(long x, long y) => (x * x) + (y * y);

    private static bool IsNearBalloon(OutpostSite site)
    {
        (int cellX, int cellY) = WildBalloonResolver.Grid.CellOfTile(site.TileX, site.TileY);
        return (from dy in Enumerable.Range(-1, 3)
                from dx in Enumerable.Range(-1, 3)
                let balloon = s_generator.Balloons.GetCell(cellX + dx, cellY + dy)
                where balloon.Exists &&
                    Squared(balloon.TileX - site.TileX, balloon.TileY - site.TileY) < Square(PlaceSites.SiteClearance)
                select balloon).Any();
    }

    private static bool IsDryAndLevel(OutpostSite site)
    {
        byte level = s_generator.SampleTile(site.TileX, site.TileY).HeightLevel;
        const int reach = OutpostLayouts.Reach;
        for (int dy = -reach; dy <= reach; dy++)
        {
            for (int dx = -reach; dx <= reach; dx++)
            {
                MapTile tile = s_generator.SampleTile(site.TileX + dx, site.TileY + dy);
                if (tile.IsSolid || tile.HeightLevel != level ||
                    tile.Biome is BiomeKind.ShallowWater or BiomeKind.DeepOcean)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
