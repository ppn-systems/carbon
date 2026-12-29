// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Simulation.Spatial;

/// <summary>
/// The entities of one cell, in the order they arrived. Most cells that hold something hold one entity, which is kept here
/// and not in a list of its own, so that a query finds it with the cell.
/// </summary>
/// <param name="Only">The entity, when there is one alone.</param>
/// <param name="All">Every entity, when there are more than one; otherwise <see langword="null"/>.</param>
internal readonly record struct CellOccupants(int Only, List<int>? All);
