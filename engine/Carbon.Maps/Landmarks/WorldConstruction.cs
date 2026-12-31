// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// Construction over a streamed world: the rules of <see cref="Building"/> asked against its terrain, its props and the
/// ground its landmarks keep clear.
/// </summary>
public static class WorldConstruction
{
    /// <summary>
    /// Creates a service over a streamed world, persisting every change into its chunk deltas.
    /// </summary>
    /// <param name="world">The chunk world.</param>
    /// <param name="catalog">Structure definitions and rules.</param>
    /// <param name="permissions">Ownership policy.</param>
    /// <param name="isEntityAt">Optional predicate reporting live entities on a tile.</param>
    /// <returns>The service.</returns>
    public static ConstructionEngine Engine(
        ChunkWorld2D world,
        StructureCatalog catalog,
        IBuildPermissions permissions,
        Func<int, int, bool>? isEntityAt = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        return new ConstructionEngine(world.Buildings, world.SiteBook, world.Records, catalog, new ChunkConstructionEnvironment(world, isEntityAt), permissions);
    }

    /// <summary>Creates the rule over a streamed world, for who only asks and never builds.</summary>
    /// <param name="world">The chunk world.</param>
    /// <param name="catalog">Structure definitions and rules.</param>
    /// <param name="permissions">Ownership policy.</param>
    /// <param name="isEntityAt">Optional predicate reporting live entities on a tile.</param>
    /// <returns>The rule.</returns>
    public static PlacementRule Rule(
        ChunkWorld2D world,
        StructureCatalog catalog,
        IBuildPermissions permissions,
        Func<int, int, bool>? isEntityAt = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(permissions);
        return new PlacementRule(
            world.Buildings,
            world.SiteBook,
            world.Records,
            catalog,
            new ChunkConstructionEnvironment(world, isEntityAt),
            new BuildAuthority(world.Buildings, world.Records, permissions));
    }
}
