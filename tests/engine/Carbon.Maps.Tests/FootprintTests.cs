// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class FootprintTests
{
    [Fact]
    public void Walk_GoesRowByRowFromTheAnchor()
    {
        List<(int X, int Y)> tiles = [];
        foreach ((int x, int y) in new Footprint(-1, 5, 3, 2))
        {
            tiles.Add((x, y));
        }

        tiles.Should().Equal((-1, 5), (0, 5), (1, 5), (-1, 6), (0, 6), (1, 6));
    }

    [Theory]
    [InlineData(-1, 5, true, 0)]
    [InlineData(1, 6, true, 0)]
    [InlineData(2, 5, false, 1)]
    [InlineData(-2, 4, false, 1)]
    [InlineData(1, 9, false, 3)]
    [InlineData(-6, 6, false, 5)]
    public void CoversAndDistance_AreOfTheNearestTile(int x, int y, bool covered, int distance)
    {
        Footprint footprint = new(-1, 5, 3, 2);

        footprint.Covers(x, y).Should().Be(covered);
        footprint.DistanceTo(x, y).Should().Be(distance);
    }

    [Fact]
    public void Default_HasNoTile()
    {
        int tiles = 0;
        foreach ((int _, int _) in default(Footprint))
        {
            tiles++;
        }

        tiles.Should().Be(0);
        default(Footprint).Covers(0, 0).Should().BeFalse();
    }

    [Fact]
    public void Walk_AllocatesNothing()
    {
        Footprint footprint = new(3, 4, 15, 15);
        long sum = 0;

        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, i =>
        {
            foreach ((int x, int y) in footprint)
            {
                sum += x + y;
            }
        });

        sum.Should().BePositive();
        window.Bytes.Should().Be(0, window.ToString());
    }
}
