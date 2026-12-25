// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// The per-cell arrays of one region build, each at least <see cref="RoutingGrid.CellCount"/> long. They are rented and
/// returned by <see cref="RiverRegionBuilder"/>; the steps of a build only fill and read them.
/// </summary>
/// <param name="Grid">The cells the arrays are indexed by.</param>
/// <param name="Relief">Terrain elevation.</param>
/// <param name="Filled">Elevation with the depressions flooded.</param>
/// <param name="Done">Scratch of the flood.</param>
/// <param name="Flow">Springs upstream; zero where no river runs.</param>
/// <param name="Next">The cell a river runs on to, or -1.</param>
/// <param name="Prev">The greatest river that runs in, or -1.</param>
/// <param name="Mouth">Widening at an estuary; 1 elsewhere.</param>
/// <param name="IsLake">Whether a lake covers the cell.</param>
internal readonly record struct RoutingCells(
    RoutingGrid Grid,
    float[] Relief,
    float[] Filled,
    bool[] Done,
    int[] Flow,
    int[] Next,
    int[] Prev,
    float[] Mouth,
    bool[] IsLake);
