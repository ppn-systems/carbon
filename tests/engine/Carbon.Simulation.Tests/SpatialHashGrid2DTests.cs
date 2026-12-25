// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Shapes;
using Carbon.Simulation.Spatial;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

public sealed class SpatialHashGrid2DTests
{
    [Fact]
    public void WorldToCell_ShouldMapCoordinatesToCorrectGridBuckets()
    {
        SpatialHashGrid2D grid = new(32f);

        CellCoord c00 = grid.WorldToCell(new Vector2(10f, 15f));
        c00.X.Should().Be(0);
        c00.Y.Should().Be(0);

        CellCoord cNeg = grid.WorldToCell(new Vector2(-5f, -33f));
        cNeg.X.Should().Be(-1);
        cNeg.Y.Should().Be(-2);

        CellCoord c32 = grid.WorldToCell(new Vector2(32f, 64f));
        c32.X.Should().Be(1);
        c32.Y.Should().Be(2);
    }

    [Fact]
    public void InsertAndUpdateAndRemove_ShouldManageEntityCellBuckets()
    {
        SpatialHashGrid2D grid = new(32f);
        grid.EntityCount.Should().Be(0);

        _ = grid.Update(1, At(10f, 10f));
        grid.EntityCount.Should().Be(1);
        Occupants(grid, new CellCoord(0, 0)).Should().Equal(1);

        // A second entity far away stays, so that a query of an emptied grid still reaches the cells.
        _ = grid.Update(2, At(5000f, 5000f));

        bool migrated = grid.Update(1, At(20f, 20f));
        migrated.Should().BeFalse();

        migrated = grid.Update(1, At(40f, 10f));
        migrated.Should().BeTrue();

        bool removed = grid.Remove(1);
        removed.Should().BeTrue();
        grid.EntityCount.Should().Be(1);
        Occupants(grid, new CellCoord(1, 0)).Should().BeEmpty();
    }

    private static Aabb2D At(float x, float y) => new(new Vector2(x, y), new Vector2(x, y));

    private static int[] Occupants(SpatialHashGrid2D grid, CellCoord cell)
    {
        int[] found = new int[4];
        grid.QueryRegion(in cell, in cell, found, out int count);
        return found[..count];
    }
}
