// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building.Defence;

/// <summary>
/// A structure broken during a base defence battle, kept in the chunk delta of its anchor until the battle ends and it
/// is built again (ADR-096 D4, D8). Server-side state, never replicated.
/// </summary>
/// <param name="Type">What stood there.</param>
/// <param name="Rotation">Its rotation.</param>
/// <param name="OwnerId">Its owner.</param>
/// <param name="Footprint">The tiles it stood on.</param>
/// <param name="Floors">The floor beneath each footprint tile, row by row.</param>
/// <param name="Furnace">What a furnace held (empty otherwise).</param>
public sealed record DefenceRuin(
    StructureKind Type,
    StructureRotation Rotation,
    ulong OwnerId,
    Footprint Footprint,
    IReadOnlyList<CoveredFloor> Floors,
    FurnaceState Furnace);
