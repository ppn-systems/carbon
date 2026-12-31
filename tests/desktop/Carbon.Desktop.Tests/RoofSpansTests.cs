// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The snow on an irregular roof ends where the roof ends, also in a notch (prompt 285).</summary>
public sealed class RoofSpansTests
{
    [Fact]
    public void A_run_under_a_notch_on_both_sides_is_split_where_its_upper_edge_changes()
    {
        // A wing two tiles wide on the middle of a hall six wide.
        RoofRun[] runs = [new(2, 4, 0, 2, Front: false), new(0, 6, 2, 2, Front: false)];
        List<RoofSpan> spans = [];

        for (int column = 0; column < 6; column = spans[^1].To)
        {
            spans.Add(RoofSpans.At(runs, in runs[1], column));
        }

        spans.Should().Equal(
            new RoofSpan(0, 2, SnowEdge.Top | SnowEdge.Bottom | SnowEdge.Left),
            new RoofSpan(2, 4, SnowEdge.Bottom),
            new RoofSpan(4, 6, SnowEdge.Top | SnowEdge.Bottom | SnowEdge.Right));
    }
}
