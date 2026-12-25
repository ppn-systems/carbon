// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using BenchmarkDotNet.Attributes;
using Carbon.Physics.Shapes;
using Carbon.Simulation.Spatial;

namespace Carbon.Benchmarks;

/// <summary>Area-of-Interest queries on <see cref="SpatialHashGrid2D"/>.</summary>
[MemoryDiagnoser]
public class SpatialHashGridBenchmarks
{
    private const int EntityCount = 10_000;
    private const float CellSize = 32f;
    private const int AoiCellRadius = 3;

    private readonly int[] _found = new int[EntityCount];
    private SpatialHashGrid2D _grid = null!;
    private CellCoord _center;

    /// <summary>Spreads entities over a 100 x 100 cell area.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _grid = new SpatialHashGrid2D(CellSize);
        Random random = new(1234);
        for (int id = 0; id < EntityCount; id++)
        {
            Vector2 position = new(random.NextSingle() * 100f * CellSize, random.NextSingle() * 100f * CellSize);
            _ = _grid.Update(id, new Aabb2D(position, position));
        }

        _center = new CellCoord(50, 50);
    }

    /// <summary>Collects every entity within the AoI radius of the center cell.</summary>
    [Benchmark]
    public int QueryCellRadius()
    {
        _grid.QueryCellRadius(in _center, AoiCellRadius, _found, out int count);
        return count;
    }

    /// <summary>Moves one entity to another cell and back.</summary>
    [Benchmark]
    public bool UpdateAcrossCells()
    {
        Vector2 near = new(10f * CellSize, 10f * CellSize);
        Vector2 far = new(90f * CellSize, 90f * CellSize);
        return _grid.Update(0, new Aabb2D(near, near)) | _grid.Update(0, new Aabb2D(far, far));
    }
}
