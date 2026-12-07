// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Off-lock spatial search for <c>/locate</c> across generated biomes and landmarks (ADR-065).
/// </summary>
internal static class WorldPoiLocator
{
    public static AdminWorldOutcome LocateTarget(ProceduralWorldGenerator procGen, string rawTarget, int fromX, int fromY)
    {
        string target = rawTarget.Trim();
        if (Enum.TryParse(target, ignoreCase: true, out PointOfInterestType poiType) &&
            Enum.IsDefined(poiType) &&
            poiType != PointOfInterestType.None)
        {
            (int X, int Y)? found = DebugSpawnResolver.FindNearestPoi(procGen, poiType, VillageBuildingRole.Stall, inside: false, (fromX, fromY));
            if (found is { } coords)
            {
                int dx = coords.X - fromX;
                int dy = coords.Y - fromY;
                int distanceTiles = (int)MathF.Round(MathF.Sqrt((dx * dx) + (dy * dy)));
                return new AdminWorldOutcome(
                    OpStatus.Ok,
                    poiType.ToString(),
                    coords.X.ToString(CultureInfo.InvariantCulture),
                    coords.Y.ToString(CultureInfo.InvariantCulture),
                    distanceTiles.ToString(CultureInfo.InvariantCulture));
            }

            return AdminWorldOutcome.Failed(OpStatus.NotFound, target);
        }

        if (Enum.TryParse(target, ignoreCase: true, out BiomeType biome) && Enum.IsDefined(biome))
        {
            if (BiomeLocator.TryFind(procGen, biome, fromX, fromY, DebugSpawnResolver.BiomeSearchRadius, out int bx, out int by))
            {
                int dx = bx - fromX;
                int dy = by - fromY;
                int distanceTiles = (int)MathF.Round(MathF.Sqrt((dx * dx) + (dy * dy)));
                return new AdminWorldOutcome(
                    OpStatus.Ok,
                    biome.ToString(),
                    bx.ToString(CultureInfo.InvariantCulture),
                    by.ToString(CultureInfo.InvariantCulture),
                    distanceTiles.ToString(CultureInfo.InvariantCulture));
            }

            return AdminWorldOutcome.Failed(OpStatus.NotFound, target);
        }

        return AdminWorldOutcome.Failed(OpStatus.Invalid, target);
    }
}
