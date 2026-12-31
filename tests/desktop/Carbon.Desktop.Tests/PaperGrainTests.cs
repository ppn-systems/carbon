// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.WorldMap.Painters;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The grain of the unexplored paper: few groups, held to places of the world (prompt 307 D1).</summary>
public sealed class PaperGrainTests
{
    [Theory]
    [InlineData(0.6f)]
    [InlineData(3.125f)]
    [InlineData(8f)]
    public void TryGetGroup_LeavesMostOfThePaperBare(float pixelsPerTile)
    {
        int step = PaperGrain.StepTiles(pixelsPerTile);
        int groups = 0;
        for (int j = 0; j < 40; j++)
        {
            for (int i = 0; i < 40; i++)
            {
                if (PaperGrain.TryGetGroup(i, j, step, out Vector2 tile))
                {
                    groups++;
                    Vector2.Distance(tile, new Vector2(i, j) * step).Should().BeLessThan(step, "a group stays by its lattice point");
                }
            }
        }

        (step * pixelsPerTile).Should().BeInRange(128f, 256f);
        groups.Should().BeInRange(400, 1000);
    }

    [Fact]
    public void Strokes_StayWithinTheReachOfTheGroup()
    {
        Span<(int Column, int Row, int Length)> strokes = stackalloc (int, int, int)[PaperGrain.MaxStrokes];
        for (int i = 0; i < 500; i++)
        {
            int count = PaperGrain.Strokes(i, -i, 64, strokes);
            count.Should().BeInRange(10, PaperGrain.MaxStrokes);
            for (int s = 0; s < count; s++)
            {
                (int column, int row, int length) = strokes[s];
                (Math.Max(Math.Abs(column), Math.Abs(column + length)) * PaperGrain.Cell).Should().BeLessThanOrEqualTo(PaperGrain.Extent);
                (Math.Abs(row) * PaperGrain.Cell).Should().BeLessThanOrEqualTo(PaperGrain.Extent);
            }
        }
    }
}
