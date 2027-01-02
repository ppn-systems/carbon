// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Underworld;

namespace Carbon.Application.World.Core.Spatial;

/// <summary>
/// The ground where players arrive, closed to building so that nobody can be walled in: around the Overworld's spawn
/// tile, around the arrival tile at each cave mouth and under each cave ladder, and around that beside each shaft and ascent.
/// </summary>
internal sealed class ArrivalGround(
    (int X, int Y)? spawnTile, CaveEntranceResolver? caves, IDeepShaftSites? shafts, bool hasLadders, StructureCatalog structures,
    Func<bool> inForce)
{
    /// <summary>The closed distance in tiles around the Overworld's spawn tile.</summary>
    public const int SpawnClearanceTiles = 10;

    /// <summary>The closed distance in tiles around the arrival tile of a cave.</summary>
    public const int CaveClearanceTiles = 3;

    /// <summary>Gets whether any tile of the structure would stand on closed ground.</summary>
    public bool IsClosed(int tileX, int tileY, StructureKind type, StructureRotation rotation)
    {
        if (!inForce())
        {
            return false;
        }

        (int width, int height) = structures.TryGet(type, out StructureDefinition definition) ? definition.GetFootprint(rotation) : (1, 1);
        if (spawnTile is { } spawn && Reaches(spawn.X, spawn.Y, SpawnClearanceTiles, tileX, tileY, width, height))
        {
            return true;
        }

        if (caves is null)
        {
            return false;
        }

        // An entrance keeps far from its cell's border, so the anchor's cell is the only one that can be near.
        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(tileX, tileY);
        CaveEntranceSite site = caves.GetCell(cellX, cellY);
        if (!site.Exists)
        {
            return false;
        }

        // Both sides of a cave arrive on the tile south of its mouth and its ladder; the underworld has neither.
        (int arrivalX, int arrivalY) = site.UndergroundSpawnTile;
        if (hasLadders && Reaches(arrivalX, arrivalY, CaveClearanceTiles, tileX, tileY, width, height))
        {
            return true;
        }

        // So do both sides of a shaft.
        return shafts is not null && shafts.TryGetDeepShaft(cellX, cellY, out (int TileX, int TileY) way) &&
            Reaches(way.TileX, way.TileY + 1, CaveClearanceTiles, tileX, tileY, width, height);
    }

    private static bool Reaches(int x, int y, int reach, int tileX, int tileY, int width, int height)
    {
        long dx = Math.Clamp(x, tileX, tileX + width - 1) - (long)x;
        long dy = Math.Clamp(y, tileY, tileY + height - 1) - (long)y;
        return (dx * dx) + (dy * dy) <= (long)reach * reach;
    }
}
