// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using BenchmarkDotNet.Attributes;
using Carbon.Simulation.Spatial;

namespace Carbon.Benchmarks;

/// <summary>Area-of-Interest queries on <see cref="SpatialHashGrid2D"/>.</summary>
[MemoryDiagnoser]
public class SpatialHashGridBenchmarks
{
    private const int EntityCount = 10_000;
    private const float CellSize = 32f;
    private const int AoiCellRadius = 3;

    private readonly int[] _entered = new int[EntityCount];
    private readonly int[] _exited = new int[EntityCount];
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
            _grid.Insert(id, new Vector2(random.NextSingle() * 100f * CellSize, random.NextSingle() * 100f * CellSize));
        }

        _center = new CellCoord(50, 50);
    }

    /// <summary>Collects every entity within the AoI radius of the center cell.</summary>
    [Benchmark]
    public int QueryCellRadius()
    {
        _grid.QueryCellRadius(in _center, AoiCellRadius, _entered, out int count);
        return count;
    }

    /// <summary>Computes entered/exited entities when the observer moves one cell.</summary>
    [Benchmark]
    public int QueryAoiDiff()
    {
        CellCoord next = new(_center.X + 1, _center.Y);
        _grid.QueryAoiDiff(in _center, in next, AoiCellRadius, _entered, out int entered, _exited, out int exited);
        return entered + exited;
    }

    /// <summary>Moves one entity to another cell and back.</summary>
    [Benchmark]
    public bool UpdateAcrossCells() =>
        _grid.Update(0, new Vector2(10f * CellSize, 10f * CellSize)) | _grid.Update(0, new Vector2(90f * CellSize, 90f * CellSize));
}
