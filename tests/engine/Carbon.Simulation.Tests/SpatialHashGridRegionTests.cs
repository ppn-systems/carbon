// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Physics.Shapes;
using Carbon.Simulation.Spatial;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

public sealed class SpatialHashGridRegionTests
{
    private const float CellSize = 32f;

    /// <summary>
    /// Query results decide who is targeted and who is pushed first, so their order is behaviour: rows bottom to top,
    /// cells left to right, each cell in the order entities arrived in it.
    /// </summary>
    [Fact]
    public void QueryRegion_AfterRandomMoves_ReturnsEveryOccupantInRowThenColumnThenArrivalOrder()
    {
        SpatialHashGrid2D grid = new(CellSize);
        Dictionary<(int X, int Y), List<int>> cells = [];
        Dictionary<int, (int X, int Y)> positions = [];
        Random random = new(1234);
        int[] results = new int[512];

        for (int step = 0; step < 4000; step++)
        {
            int id = random.Next(1, 200);

            // Cells -200..200 cross several 64-cell words on both sides of zero.
            (int X, int Y) cell = (random.Next(-200, 201), random.Next(-3, 4));
            if (positions.TryGetValue(id, out (int X, int Y) old) && random.Next(4) == 0)
            {
                grid.Remove(id).Should().BeTrue();
                cells[old].Remove(id);
                positions.Remove(id);
            }
            else
            {
                System.Numerics.Vector2 corner = new(cell.X * CellSize, cell.Y * CellSize);
                _ = grid.Update(id, new Aabb2D(corner, corner));
                bool placed = positions.TryGetValue(id, out old);
                if (!placed || old != cell)
                {
                    if (placed)
                    {
                        cells[old].Remove(id);
                    }

                    if (!cells.TryGetValue(cell, out List<int>? bucket))
                    {
                        cells[cell] = bucket = [];
                    }

                    bucket.Add(id);
                    positions[id] = cell;
                }
            }

            if (step % 20 != 0)
            {
                continue;
            }

            int minX = random.Next(-220, 100);
            int maxX = minX + random.Next(0, 160);
            grid.QueryRegion(new CellCoord(minX, -3), new CellCoord(maxX, 3), results, out int count);

            List<int> expected = [];
            for (int y = -3; y <= 3; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (cells.TryGetValue((x, y), out List<int>? bucket))
                    {
                        expected.AddRange(bucket);
                    }
                }
            }

            results[..count].Should().Equal(expected, "query {0}..{1} at step {2}", minX, maxX, step);
        }
    }

    /// <summary>
    /// A region of more cells than there are entities is answered from the entities instead of the cells: in the order they
    /// came, one that comes after another left in the place of the last that left. That is a dictionary's order as well.
    /// </summary>
    [Fact]
    public void QueryRegion_MoreCellsThanEntities_ReturnsEveryOverlapInTheOrderOfADictionary()
    {
        SpatialHashGrid2D grid = new(CellSize);
        Dictionary<int, (int MinX, int MinY, int MaxX, int MaxY)> model = [];
        Random random = new(4321);
        int[] results = new int[512];
        for (int step = 0; step < 6000; step++)
        {
            // Ids beyond the room the grid starts with.
            int id = random.Next(1, 300) * 11;
            if (random.Next(3) == 0)
            {
                grid.Remove(id).Should().Be(model.Remove(id));
            }
            else
            {
                (int x, int y) = (random.Next(-60, 61), random.Next(-60, 61));
                (int width, int height) = (random.Next(3), random.Next(3));
                _ = grid.Update(id, new Aabb2D(
                    new System.Numerics.Vector2(x * CellSize, y * CellSize),
                    new System.Numerics.Vector2((x + width) * CellSize, (y + height) * CellSize)));
                model[id] = (x, y, x + width, y + height);
            }

            grid.EntityCount.Should().Be(model.Count);
            if (step % 20 != 0)
            {
                continue;
            }

            (int minX, int minY) = (random.Next(-60, 20), random.Next(-60, 20));
            (int maxX, int maxY) = (minX + 25, minY + 25);
            List<int> expected = [];
            foreach ((int other, (int MinX, int MinY, int MaxX, int MaxY) at) in model)
            {
                if (at.MaxX >= minX && at.MinX <= maxX && at.MaxY >= minY && at.MinY <= maxY)
                {
                    expected.Add(other);
                }
            }

            grid.QueryRegion(new CellCoord(minX, minY), new CellCoord(maxX, maxY), results, out int count);
            results[..count].Should().Equal(expected, "query from {0},{1} at step {2}", minX, minY, step);

            int half = expected.Count / 2;
            grid.QueryRegion(new CellCoord(minX, minY), new CellCoord(maxX, maxY), results.AsSpan(0, half), out count);
            results[..count].Should().Equal(expected[..half], "a full buffer keeps the first, at step {0}", step);
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(63, 0)]
    [InlineData(-64, -1)]
    public void QueryRegion_MultiCellEntityAcrossWordBoundary_IsReturnedOnce(int cellX, int cellY)
    {
        SpatialHashGrid2D grid = new(CellSize);
        Aabb2D bounds = new(
            new System.Numerics.Vector2(cellX * CellSize, cellY * CellSize),
            new System.Numerics.Vector2((cellX + 2) * CellSize, (cellY + 2) * CellSize));
        _ = grid.Update(7, in bounds);
        int[] results = new int[8];

        grid.QueryRegion(new CellCoord(cellX - 2, cellY - 2), new CellCoord(cellX + 4, cellY + 4), results, out int count);

        results[..count].Should().Equal(7);
    }

    /// <summary>The default hash of a packed pair is the XOR of its halves, so a diagonal would share one bucket.</summary>
    [Fact]
    public void HashKey_CellsAroundTheOrigin_HaveDistinctHashCodes()
    {
        HashSet<int> codes = [];
        for (int x = -100; x < 100; x++)
        {
            for (int y = -100; y < 100; y++)
            {
                codes.Add(new CellCoord(x, y).HashKey.GetHashCode());
            }
        }

        codes.Count.Should().BeGreaterThan(39_900);
    }
}
