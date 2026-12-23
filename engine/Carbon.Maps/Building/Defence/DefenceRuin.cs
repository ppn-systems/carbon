// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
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
/// <param name="Width">Footprint width.</param>
/// <param name="Height">Footprint height.</param>
/// <param name="Floors">The floor beneath each footprint tile, row by row.</param>
/// <param name="Furnace">What a furnace held (empty otherwise).</param>
public sealed record DefenceRuin(
    StructureKind Type,
    StructureRotation Rotation,
    ulong OwnerId,
    int Width,
    int Height,
    IReadOnlyList<StructureKind> Floors,
    FurnaceState Furnace);
