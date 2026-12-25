// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Physics.Shapes;
using Carbon.Simulation.Spatial;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

/// <summary>A position the grid cannot represent must not turn a cell walk into an endless one.</summary>
public sealed class SpatialHashGridExtremePositionTests
{
    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(7e10f)]
    [InlineData(-7e10f)]
    [InlineData(float.MaxValue)]
    [InlineData(float.MinValue)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.NaN)]
    public async Task InsertMoveQueryRemove_AtAnExtremePosition_Returns(float coordinate)
    {
        Task<(int Found, int Left)> walk = Task.Run(() =>
        {
            SpatialHashGrid2D grid = new(32f);
            Span<int> found = stackalloc int[4];
            Vector2 far = new(coordinate, coordinate);
            _ = grid.Update(1, new Aabb2D(Vector2.Zero, Vector2.Zero));
            _ = grid.Update(1, new Aabb2D(far, far));
            _ = grid.Update(2, new Aabb2D(far, far));
            grid.QueryRadius(far, 64f, found, out int count);
            _ = grid.Update(1, new Aabb2D(Vector2.Zero, Vector2.Zero));
            _ = grid.Remove(2);
            _ = grid.Remove(1);
            return (count, grid.EntityCount);
        });

        (int found, int left) = await walk.WaitAsync(s_limit);

        found.Should().Be(2);
        left.Should().Be(0);
    }
}
