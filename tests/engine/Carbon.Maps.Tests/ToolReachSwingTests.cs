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
}
