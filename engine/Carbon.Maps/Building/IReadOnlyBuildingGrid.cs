// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Building.Structures;
using Carbon.Physics.Shapes;

namespace Carbon.Maps.Building;

/// <summary>
/// Read-only spatial grid interface for querying constructed structures, wall collision, and roof coverage.
/// Adheres to Interface Segregation Principle (ISP).
/// </summary>
public interface IReadOnlyBuildingGrid
{
    /// <summary>
    /// Gets the count of constructed structures registered on the grid.
    /// </summary>
    int StructureCount { get; }

    /// <summary>
    /// Attempts to retrieve the structure located at the specified world tile coordinates.
    /// </summary>
    bool TryGetStructure(int worldTileX, int worldTileY, out StructureTile structureTile);

    /// <summary>
    /// Evaluates whether the specified world tile coordinate contains an impassable physical solid structure.
    /// </summary>
    bool IsSolidAt(int worldTileX, int worldTileY);

    /// <summary>
    /// Evaluates whether the specified world tile coordinate is covered by an overhead constructed roof.
    /// </summary>
    bool IsRoofedAt(int worldTileX, int worldTileY);

    /// <summary>
    /// Evaluates whether <paramref name="worldTileX"/>,<paramref name="worldTileY"/> lies within
    /// <paramref name="radiusTiles"/> tiles of any intact campfire structure. Zero heap allocations.
    /// </summary>
    bool IsNearCampfire(int worldTileX, int worldTileY, int radiusTiles);

    /// <summary>
    /// Resolves physical circle-box collision against solid constructed walls and closed doors.
    /// </summary>
    bool ResolveCollision(ref Vector2 position, float radius, float tileSize, out Vector2 pushNormal);

    /// <summary>
    /// Resolves physical AABB collision against solid constructed walls and closed doors.
    /// </summary>
    bool ResolveAabbCollision(ref Vector2 position, in Aabb2D localBox, float tileSize, out Vector2 pushNormal);
}
