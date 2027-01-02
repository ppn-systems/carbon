// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Construction;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Structures;

/// <summary>What stands on a tile and beside it, as the structure bakers ask it.</summary>
internal static class StructureNeighbours
{
    /// <summary>Whether a placed thing stands up from the floor, and so has a foot to shade.</summary>
    public static bool Stands(StructureTile structure) =>
        structure.Category is StructureCategory.Pillar or StructureCategory.Station or StructureCategory.Furniture &&
        structure.Type is not (StructureKind.RugSmall or StructureKind.RugLarge or StructureKind.HotSpring or StructureKind.Painting or
            StructureKind.Banner or StructureKind.Chandelier or StructureKind.FarmPlot or StructureKind.SpikeTrap or
            StructureKind.CaveEntrance or StructureKind.CaveExit or StructureKind.DeepShaft or StructureKind.DeepAscent or
            StructureKind.WallTorch);

    /// <summary>Gets the sides of a tile whose neighbour <paramref name="joins"/> says yes to.</summary>
    public static Neighbours Around(ChunkWorld2D world, int tx, int ty, Func<ChunkWorld2D, int, int, bool> joins) =>
        (joins(world, tx, ty - 1) ? Neighbours.North : Neighbours.None) |
        (joins(world, tx + 1, ty) ? Neighbours.East : Neighbours.None) |
        (joins(world, tx, ty + 1) ? Neighbours.South : Neighbours.None) |
        (joins(world, tx - 1, ty) ? Neighbours.West : Neighbours.None);

    /// <summary>Gets whether a wall joins what stands on the tile.</summary>
    public static bool IsWallConnectable(ChunkWorld2D world, int tx, int ty) =>
        world.Buildings.TryGetStructure(tx, ty, out StructureTile s) &&
        !s.IsDestroyed &&
        WallAutotiler.CanConnectToWall(s.Category);

    /// <summary>Gets whether a door joins the tile: what a wall joins, or the site of a wall, door or pillar.</summary>
    public static bool IsWallLikeBuildingOrSite(ChunkWorld2D world, int tx, int ty)
    {
        if (IsWallConnectable(world, tx, ty))
        {
            return true;
        }

        return world.SiteBook.TryGetSiteAt(tx, ty, out _, out _, out ConstructionSite site) &&
               WallLikeSites.Includes(site.Type);
    }

    /// <summary>Gets whether a floor goes on into the tile: floor, wall, or a floor beneath a building.</summary>
    public static bool HasFloorContinuity(ChunkWorld2D world, int tx, int ty)
    {
        if (world.Buildings.TryGetStructure(tx, ty, out StructureTile s) && !s.IsDestroyed)
        {
            if (s.Category == StructureCategory.Floor || WallAutotiler.CanConnectToWall(s.Category))
            {
                return true;
            }
        }

        return world.Records.TryGetRecord(tx, ty, out StructureRecord rec) && rec.FloorBeneath != StructureKind.None;
    }

    /// <summary>Gets whether a bridge tile can be walked off onto the tile.</summary>
    public static bool HasBridgeOrFloor(ChunkWorld2D world, int tx, int ty)
    {
        if (world.Buildings.TryGetStructure(tx, ty, out StructureTile s) &&
            !s.IsDestroyed &&
            s.Category == StructureCategory.Floor)
        {
            return true;
        }

        return world.Records.TryGetRecord(tx, ty, out StructureRecord rec) &&
               rec.FloorBeneath != StructureKind.None;
    }

    /// <summary>Gets whether a bridge lies on the tile, also beneath a building.</summary>
    public static bool IsBridgeTile(ChunkWorld2D world, int tx, int ty)
    {
        if (world.Buildings.TryGetStructure(tx, ty, out StructureTile s) &&
            !s.IsDestroyed &&
            s.Type == StructureKind.WoodBridge)
        {
            return true;
        }

        return world.Records.TryGetRecord(tx, ty, out StructureRecord rec) &&
               rec.FloorBeneath == StructureKind.WoodBridge;
    }

    /// <summary>Gets whether a bridge can lead onto the tile: floor, or dry ground.</summary>
    public static bool IsBridgeApproach(ChunkWorld2D world, int tx, int ty)
    {
        if (HasFloorContinuity(world, tx, ty))
        {
            return true;
        }

        MapTile tile = world.Ground.PeekTile(tx, ty);
        return !WaterWading.IsWater(tile.Biome) && tile.Biome != BiomeKind.SkyAbyss;
    }

    /// <summary>Counts the bridge tiles that follow one another from a tile in a direction, at most 16.</summary>
    public static int CountBridgeSpan(ChunkWorld2D world, int tx, int ty, int dx, int dy)
    {
        int count = 0;
        for (int step = 1; step <= 16; step++)
        {
            if (!IsBridgeTile(world, tx + (dx * step), ty + (dy * step)))
            {
                break;
            }

            count++;
        }

        return count;
    }
}
