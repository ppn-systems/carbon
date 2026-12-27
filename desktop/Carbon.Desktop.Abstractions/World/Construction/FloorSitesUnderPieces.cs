// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Abstractions.World.Construction;

/// <summary>The floors ordered under what stands (ADR-192): they are drawn beneath the piece, not over it.</summary>
public static class FloorSitesUnderPieces
{
    /// <summary>Gets whether a floor of this kind on the tile would go under the piece standing there.</summary>
    public static bool Covers(ChunkWorld2D world, int tileX, int tileY, StructureKind floor)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.Buildings.TryGetStructure(tileX, tileY, out StructureTile standing) &&
            world.Buildings.GoesUnder(floor, standing);
    }

    /// <summary>Gets the stage of the floor being laid under the piece on the tile, or <see cref="ConstructionStage.None"/>.</summary>
    public static ConstructionStage StageAt(ChunkWorld2D world, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.SiteBook.TryGetSiteAt(tileX, tileY, out _, out _, out ConstructionSite site) && Covers(world, tileX, tileY, site.Type)
            ? site.Stage
            : ConstructionStage.None;
    }

    /// <summary>Gets <see cref="StageAt"/> of a tile that holds this piece and this site.</summary>
    public static ConstructionStage StageOf(ChunkWorld2D world, in StructureTile standing, ConstructionSite? site)
    {
        ArgumentNullException.ThrowIfNull(world);
        return site is not null && world.Buildings.GoesUnder(site.Type, standing) ? site.Stage : ConstructionStage.None;
    }
}
