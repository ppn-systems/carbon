// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class ToolReachSwingTests
{
    [Fact]
    public void CollectSwingTiles_AimAndProbes_ComeInTheOrderTheyAreTried()
    {
        Span<(int X, int Y)> tiles = stackalloc (int X, int Y)[ToolReach.SwingTileCount];

        ToolReach.CollectSwingTiles(new Vector2(100f, 100f), new Vector2(10f, 10f), Vector2.UnitX, 16f, tiles);

        // The aim; 24 ahead (34, 10); 24 along (0.85, 0.52) and (0.85, -0.52).
        tiles.ToArray().Should().Equal((6, 6), (2, 0), (1, 1), (1, -1));
    }

    [Fact]
    public void IsWithin_UsesTheTileCenterAndTheSwingReach()
    {
        ToolReach.IsWithin(new Vector2(16f, 16f), 1, 0, 32f).Should().BeTrue("32px between centers");
        ToolReach.IsWithin(new Vector2(16f, 16f), 2, 0, 32f).Should().BeFalse("64px is past the 52px reach");
    }

    [Theory]
    [InlineData(28f, 16f, true)] // 52 px from tile (2,0)'s centre (80,16): the edge of the reach
    [InlineData(27.5f, 16f, false)] // 52.5 px
    [InlineData(48f, 56f, true)] // (32,40) off the centre: 51.2 px
    [InlineData(40f, 64f, false)] // (40,48) off the centre: 62.5 px
    public void IsWithin_PlayerAt_ReachesTileTwoZeroWithin52PxOfItsCentre(float x, float y, bool expected) =>
        ToolReach.IsWithin(new Vector2(x, y), 2, 0, 32f).Should().Be(expected);
}
