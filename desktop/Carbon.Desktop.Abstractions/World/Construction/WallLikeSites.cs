// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Abstractions.World.Construction;

/// <summary>The sites that walls and doors turn towards, as they turn towards the finished piece.</summary>
public static class WallLikeSites
{
    /// <summary>Gets whether a site of this kind is one of them.</summary>
    public static bool Includes(StructureKind kind) => kind is StructureKind.WoodWall or StructureKind.StoneWall or
        StructureKind.SandstoneWall or StructureKind.MetalWall or StructureKind.WoodDoor or StructureKind.StoneDoor or
        StructureKind.MetalDoor or StructureKind.RoofPillar;

    /// <summary>Gets whether one of them is anchored on the tile.</summary>
    public static bool IsAnchoredAt(ChunkWorld2D world, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.Construction.TryGetSiteAt(tileX, tileY, out int anchorX, out int anchorY, out ConstructionSite site) &&
            anchorX == tileX && anchorY == tileY && Includes(site.Type);
    }
}
