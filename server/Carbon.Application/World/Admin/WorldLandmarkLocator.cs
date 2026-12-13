// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Off-lock spatial search for <c>/locate</c> across generated biomes and landmarks (ADR-065).
/// </summary>
internal static class WorldLandmarkLocator
{
    private const int CaveSearchCellRadius = 8;

    public static WorldAdminOutcome LocateTarget(ProceduralWorldGenerator procGen, string rawTarget, int fromX, int fromY)
    {
        string target = rawTarget.Trim();
        if (target.Equals("CaveEntrance", StringComparison.OrdinalIgnoreCase) ||
            target.Equals("Cavern", StringComparison.OrdinalIgnoreCase))
        {
            if (procGen.Caves.TryFindNearest(fromX, fromY, CaveSearchCellRadius, out CaveEntranceSite site))
            {
                return FoundOutcome("CaveEntrance", site.TileX, site.TileY, fromX, fromY);
            }

            return WorldAdminOutcome.Failed(OpStatus.NotFound, target);
        }

        if (Enum.TryParse(target, ignoreCase: true, out PointOfInterestKind poiType) &&
            Enum.IsDefined(poiType) &&
            poiType != PointOfInterestKind.None)
        {
            (int X, int Y)? found = DebugSpawnResolver.FindNearestPoi(procGen, poiType, VillageBuildingRole.Stall, inside: false, (fromX, fromY));
            if (found is { } coords)
            {
                return FoundOutcome(poiType.ToString(), coords.X, coords.Y, fromX, fromY);
            }

            return WorldAdminOutcome.Failed(OpStatus.NotFound, target);
        }

        if (Enum.TryParse(target, ignoreCase: true, out BiomeKind biome) && Enum.IsDefined(biome))
        {
            if (BiomeLocator.TryFind(procGen, biome, fromX, fromY, DebugSpawnResolver.BiomeSearchRadius, out int bx, out int by))
            {
                return FoundOutcome(biome.ToString(), bx, by, fromX, fromY);
            }

            return WorldAdminOutcome.Failed(OpStatus.NotFound, target);
        }

        return WorldAdminOutcome.Failed(OpStatus.Invalid, target);
    }

    public static WorldAdminOutcome LocateCavernTarget(CavernWorldGenerator cavernGen, string rawTarget, int fromX, int fromY)
    {
        string target = rawTarget.Trim();
        if (target.Equals("CaveExit", StringComparison.OrdinalIgnoreCase) ||
            target.Equals("CaveEntrance", StringComparison.OrdinalIgnoreCase) ||
            target.Equals("Cavern", StringComparison.OrdinalIgnoreCase))
        {
            if (cavernGen.Caves.TryFindNearest(fromX, fromY, CaveSearchCellRadius, out CaveEntranceSite site))
            {
                return FoundOutcome("CaveExit", site.TileX, site.TileY, fromX, fromY);
            }

            return WorldAdminOutcome.Failed(OpStatus.NotFound, target);
        }

        return WorldAdminOutcome.Failed(OpStatus.Forbidden, target);
    }

    private static WorldAdminOutcome FoundOutcome(string label, int targetX, int targetY, int fromX, int fromY)
    {
        int dx = targetX - fromX;
        int dy = targetY - fromY;
        int distanceTiles = (int)MathF.Round(MathF.Sqrt((dx * dx) + (dy * dy)));
        return new WorldAdminOutcome(
            OpStatus.Ok,
            label,
            targetX.ToString(CultureInfo.InvariantCulture),
            targetY.ToString(CultureInfo.InvariantCulture),
            distanceTiles.ToString(CultureInfo.InvariantCulture));
    }
}
