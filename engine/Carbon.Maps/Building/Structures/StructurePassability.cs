// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Structures;

/// <summary>
/// Traversal rule for a completed structure tile (ADR-046 D2).
/// </summary>
public enum StructurePassability : byte
{
    /// <summary>Entities walk freely across the tile without collision or speed penalty.</summary>
    Standable = 0,

    /// <summary>Passable with movement speed penalty (barricades, fences); provides tactical cover.</summary>
    SlowPassThrough = 1,

    /// <summary>Completely blocks movement (solid walls, closed doors, heavy furniture/stations).</summary>
    Impassable = 2,
}
