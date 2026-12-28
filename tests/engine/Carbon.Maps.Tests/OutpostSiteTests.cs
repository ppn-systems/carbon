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
                s_generator.Landmarks.IsNearAny(site.TileX, site.TileY, OutpostResolver.SiteClearance) ||
                s_generator.Caves.TryGetNearTile(site.TileX, site.TileY, OutpostResolver.SiteClearance, out _) ||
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
    public void Layouts_AreThreePerKindWithTheBannerInTheMiddleAndRoomForAGarrison()
    {
        foreach (OutpostKind kind in Enum.GetValues<OutpostKind>())
        {
            ReadOnlySpan<OutpostLayout> layouts = OutpostLayouts.Of(kind);
            layouts.Length.Should().BeGreaterThanOrEqualTo(3);
            foreach (OutpostLayout layout in layouts)
            {
                ((layout.Reach * 2) + 1).Should().BeInRange(11, 17);
                layout.Guards.Length.Should().BeGreaterThanOrEqualTo(4);
                OutpostSpot[] banners = [.. layout.Pieces.ToArray().Where(spot => spot.Piece == StructureKind.WarBanner)];
                banners.Should().ContainSingle().Which.Should().Be(new OutpostSpot(0, 0, StructureKind.WarBanner));
                // Turned or mirrored, a leader in line with the banner can stand before it and hide it.
                Math.Min(Math.Abs(layout.Leader.X), Math.Abs(layout.Leader.Y)).Should().BeGreaterThanOrEqualTo(2);
            }
        }
    }

    private static long Square(long value) => value * value;

    private static long Squared(long x, long y) => (x * x) + (y * y);

    private static bool IsNearBalloon(OutpostSite site)
    {
        (int cellX, int cellY) = WildBalloonResolver.CellOfTile(site.TileX, site.TileY);
        return (from dy in Enumerable.Range(-1, 3)
                from dx in Enumerable.Range(-1, 3)
                let balloon = s_generator.Balloons.GetCell(cellX + dx, cellY + dy)
                where balloon.Exists &&
                    Squared(balloon.TileX - site.TileX, balloon.TileY - site.TileY) < Square(OutpostResolver.SiteClearance)
                select balloon).Any();
    }

    private static bool IsDryAndLevel(OutpostSite site)
    {
        byte level = s_generator.SampleTile(site.TileX, site.TileY).HeightLevel;
        int reach = OutpostLayouts.Of(in site).Reach;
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
