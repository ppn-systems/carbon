// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Underworld;

/// <summary>
/// What a wall of a ruin joins. A ruin's wall is no <c>StructureCategory.Wall</c>: it would close rooms, carry roofs, take
/// the colours of wood and block the keeper's sight, so the join is a rule of its own.
/// </summary>
public static class RuinWalls
{
    /// <summary>Gets whether a wall of a ruin runs into a piece of this kind instead of ending beside it.</summary>
    public static bool Joins(StructureKind kind) => kind is
        StructureKind.RuinedWall or StructureKind.HomeHearth or StructureKind.GatePillar or StructureKind.RootColumn;
}
