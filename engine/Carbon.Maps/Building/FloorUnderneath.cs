// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>What a floor goes under (ADR-192 D2 and D3): the one rule of the server and of the client's drawing.</summary>
public static class FloorUnderneath
{
    /// <summary>Gets whether this is a floor, no bridge, and a piece stands there that may have one under it.</summary>
    /// <param name="floor">The floor ordered.</param>
    /// <param name="standing">What stands on the tile.</param>
    public static bool Covers(StructureDefinition floor, in StructureTile standing)
    {
        ArgumentNullException.ThrowIfNull(floor);
        return floor.Category == StructureCategory.Floor && !floor.IsBridge &&
            standing.IsOccupied && !standing.IsDestroyed &&
            standing.Category is StructureCategory.Station or StructureCategory.Furniture or StructureCategory.Pillar or
                StructureCategory.Door;
    }
}
