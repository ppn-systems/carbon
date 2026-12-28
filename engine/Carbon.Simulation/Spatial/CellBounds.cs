// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.Spatial;

/// <summary>The inclusive rectangle of cells a body occupies.</summary>
/// <param name="Min">Lowest cell on both axes.</param>
/// <param name="Max">Highest cell on both axes.</param>
internal readonly record struct CellBounds(CellCoord Min, CellCoord Max);
