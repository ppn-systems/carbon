// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>What holds a tree back from a tile: a piece that stands on it, or a site that reserves it.</summary>
internal sealed class TakenGround(BuildingGrid buildings, SiteBook sites)
{
    public bool IsTaken(int worldTileX, int worldTileY) =>
        (buildings.TryGetStructure(worldTileX, worldTileY, out StructureTile structure) && structure.IsOccupied) ||
        sites.IsReserved(worldTileX, worldTileY);
}
