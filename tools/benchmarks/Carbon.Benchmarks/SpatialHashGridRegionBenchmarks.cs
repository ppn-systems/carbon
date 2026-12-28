// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using BenchmarkDotNet.Attributes;
using Carbon.Physics.Shapes;
using Carbon.Simulation.Spatial;

namespace Carbon.Benchmarks;

/// <summary>
/// Target-search sized region queries on a sparse <see cref="SpatialHashGrid2D"/>: entities in small groups far apart,
/// as monsters around spread-out players are.
/// </summary>
[MemoryDiagnoser]
public class SpatialHashGridRegionBenchmarks
{
    private const int Groups = 200;
    private const int EntitiesPerGroup = 17;
    private const float CellSize = 32f;
    private const float GroupSpacing = 3072f;

    private readonly int[] _results = new int[512];
    private readonly CellCoord[] _centers = new CellCoord[Groups];
    private SpatialHashGrid2D _grid = null!;
    private SpatialHashGrid2D _fewer = null!;
    private int _next;

    /// <summary>Places the groups 3,072 units apart, 15 to a row.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _grid = new SpatialHashGrid2D(CellSize);
        _fewer = new SpatialHashGrid2D(CellSize);
        Random random = new(1234);
        int id = 0;
        for (int group = 0; group < Groups; group++)
        {
            Vector2 center = new(group % 15 * GroupSpacing, group / 15 * GroupSpacing);
            _centers[group] = new CellCoord((int)(center.X / CellSize), (int)(center.Y / CellSize));
            for (int i = 0; i < EntitiesPerGroup; i++)
            {
                Vector2 offset = new((random.NextSingle() - 0.5f) * 1200f, (random.NextSingle() - 0.5f) * 1200f);
                Aabb2D bounds = new(center + offset, center + offset);
                if (i < EntitiesPerGroup * 3 / 4)
                {
                    _ = _fewer.Update(id, in bounds);
                }

                _ = _grid.Update(id++, in bounds);
            }
        }
    }

    /// <summary>Queries a square of the given cell radius around the next group.</summary>
    /// <param name="cellRadius">Radius in cells.</param>
    [Benchmark]
    [Arguments(1)]
    [Arguments(10)]
    public int QueryCellRadius(int cellRadius)
    {
        _next = (_next + 1) % Groups;
        _grid.QueryCellRadius(in _centers[_next], cellRadius, _results, out int count);
        return count;
    }

    /// <summary>Queries what a player sees, 26 cells around them, which are more cells than there are entities.</summary>
    [Benchmark]
    public int QueryView()
    {
        _next = (_next + 1) % Groups;
        _fewer.QueryCellRadius(in _centers[_next], 26, _results, out int count);
        return count;
    }
}
