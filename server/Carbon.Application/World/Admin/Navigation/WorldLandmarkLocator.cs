// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Application.World.Admin.Navigation;

/// <summary>
/// Off-lock spatial search for <c>/locate</c> across generated biomes and landmarks (ADR-065).
/// </summary>
internal static class WorldLandmarkLocator
{
    private const int CaveSearchCellRadius = 12;
    private const int OutpostSearchCellRadius = 6;
    private const int PlaceSearchCellRadius = 4;

    public static WorldAdminOutcome LocateTarget(IWorldGenerator generator, string rawTarget, int fromX, int fromY)
    {
        ArgumentNullException.ThrowIfNull(generator);
        string target = rawTarget.Trim();

        if (generator.Caves is { } caves &&
            generator.CavePortalKind is StructureKind.CaveEntrance or StructureKind.CaveExit &&
            IsCaveTarget(target))
        {
            if (caves.TryFindNearest(fromX, fromY, CaveSearchCellRadius, out CaveEntranceSite site))
            {
                string label = generator.CavePortalKind == StructureKind.CaveExit ? PlaceNames.CaveExit : PlaceNames.CaveEntrance;
                return FoundOutcome(label, site.TileX, site.TileY, fromX, fromY);
            }

            return WorldAdminOutcome.Failed(OpStatus.NotFound, target);
        }

        // Under the ground the places are the ruins.
        if (generator is UnderworldWorldGenerator below &&
            Enum.TryParse(target, ignoreCase: true, out PlaceKind ruin) && Enum.IsDefined(ruin) && !char.IsAsciiDigit(target[0]))
        {
            return FindPlace(below.Places, ruin, target, fromX, fromY);
        }

        if (generator is not ProceduralWorldGenerator procGen)
        {
            return WorldAdminOutcome.Failed(OpStatus.Forbidden, target);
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

        if (Enum.TryParse(target, ignoreCase: true, out OutpostKind outpost) && Enum.IsDefined(outpost) && !char.IsAsciiDigit(target[0]))
        {
            return procGen.Outposts.TryFindNearest(fromX, fromY, OutpostSearchCellRadius, outpost, out OutpostSite site)
                ? FoundOutcome(outpost.ToString(), site.TileX, site.TileY, fromX, fromY)
                : WorldAdminOutcome.Failed(OpStatus.NotFound, target);
        }

        if (Enum.TryParse(target, ignoreCase: true, out PlaceKind place) && Enum.IsDefined(place) && !char.IsAsciiDigit(target[0]))
        {
            return FindPlace(procGen.Places, place, target, fromX, fromY);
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

    private static WorldAdminOutcome FindPlace(IReadOnlyList<PlaceSites> places, PlaceKind place, string target, int fromX, int fromY)
    {
        foreach (PlaceSites sites in places)
        {
            if (sites.Kind == place && sites.TryFindNearest(fromX, fromY, PlaceSearchCellRadius, out PlaceSite found))
            {
                return FoundOutcome(place.ToString(), found.TileX, found.TileY, fromX, fromY);
            }
        }

        return WorldAdminOutcome.Failed(OpStatus.NotFound, target);
    }

    private static bool IsCaveTarget(string target) =>
        target.Equals(PlaceNames.CaveEntrance, StringComparison.OrdinalIgnoreCase) ||
        target.Equals(PlaceNames.CaveExit, StringComparison.OrdinalIgnoreCase) ||
        target.Equals("Cavern", StringComparison.OrdinalIgnoreCase);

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
