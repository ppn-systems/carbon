// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The number of a village's name (ADR-152 D1).</summary>
public sealed class VillageNamingTests
{
    private const int Site = PointOfInterestResolver.SiteSize;

    [Theory]
    [InlineData(1337UL, 160, 160, 11)]
    [InlineData(1337UL, -1, -1, 17)]
    [InlineData(1337UL, -640, 320, 2)]
    [InlineData(2UL, 5000, -9000, 2)]
    public void Number_TheSameSeedAndPlace_GivesTheSameNumber(ulong seed, int x, int y, int expected) =>
        VillageNaming.Number(seed, x, y).Should().Be(expected).And.Be(VillageNaming.Number(seed, x, y));

    [Fact]
    public void Number_AnyTileOfOneSite_GivesTheSameNumber()
    {
        VillageNaming.Number(42UL, -Site, -Site).Should().Be(VillageNaming.Number(42UL, -1, -1));
        VillageNaming.Number(42UL, 0, 0).Should().NotBe(VillageNaming.Number(42UL, -1, 0));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(42UL)]
    [InlineData(1337UL)]
    [InlineData(0xFFFF_FFFF_FFFF_FFFFUL)]
    public void Number_AnyTwoSitesWithOneNumber_AreMoreThanTwoThousandTilesApart(ulong seed)
    {
        // The nearest two centres of two sites can be: the margin keeps each 44 tiles from its site's edge.
        const int margin = PointOfInterestResolver.SiteMargin;
        const int reach = 24;
        int origin = VillageNaming.Number(seed, margin, margin);
        HashSet<int> numbers = [];
        for (int dy = -reach; dy <= reach; dy++)
        {
            for (int dx = -reach; dx <= reach; dx++)
            {
                int number = VillageNaming.Number(seed, (dx * Site) + margin, (dy * Site) + margin);
                number.Should().BeInRange(0, VillageNaming.Count - 1);
                _ = numbers.Add(number);
                if (number != origin || (dx == 0 && dy == 0))
                {
                    continue;
                }

                long nearestX = Math.Max(0, (Math.Abs(dx) * Site) - (Site - (2 * margin)));
                long nearestY = Math.Max(0, (Math.Abs(dy) * Site) - (Site - (2 * margin)));
                ((nearestX * nearestX) + (nearestY * nearestY)).Should().BeGreaterThan(2000L * 2000L, "sites ({0},{1}) share a number", dx, dy);
            }
        }

        numbers.Should().HaveCount(VillageNaming.Count, "every name gets its turn");
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(42UL)]
    [InlineData(1337UL)]
    public void Number_TheVillagesOfARealWorld_ShareNoNameWithinTwoThousandTiles(ulong seed)
    {
        PointOfInterestResolver landmarks = new ProceduralWorldGenerator(seed, structures: TestStructures.Shipped).Landmarks!;
        List<PointOfInterest> villages = [];
        for (int sy = -5; sy <= 5; sy++)
        {
            for (int sx = -5; sx <= 5; sx++)
            {
                PointOfInterest site = landmarks.GetSite(sx, sy);
                if (site.Type.IsVillage())
                {
                    villages.Add(site);
                }
            }
        }

        villages.Count.Should().BeGreaterThanOrEqualTo(8);
        for (int i = 0; i < villages.Count; i++)
        {
            for (int j = i + 1; j < villages.Count; j++)
            {
                if (VillageNaming.Number(seed, villages[i].TileX, villages[i].TileY) == VillageNaming.Number(seed, villages[j].TileX, villages[j].TileY))
                {
                    long dx = villages[i].TileX - villages[j].TileX;
                    long dy = villages[i].TileY - villages[j].TileY;
                    ((dx * dx) + (dy * dy)).Should().BeGreaterThan(2000L * 2000L);
                }
            }
        }
    }
}
