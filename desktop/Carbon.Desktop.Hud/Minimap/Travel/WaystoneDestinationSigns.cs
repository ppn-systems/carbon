// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Travel;

/// <summary>
/// The sign before each destination of the waystone window: the one the World Map and its legend show for that place, so
/// a bed, the town above the clouds, a stone and a stone under ground are told apart before a word is read.
/// </summary>
internal static class WaystoneDestinationSigns
{
    private const float Cell = LandmarkGlyphs.WorldMapCell;

    /// <summary>Gets the map's mark for a destination of <paramref name="kind"/> in the world <paramref name="worldId"/>.</summary>
    public static MapMarkKind SignOf(WaystoneDestinationKind kind, string worldId) => kind switch
    {
        WaystoneDestinationKind.HomeBed => MapMarkKind.HomeBed,
        WaystoneDestinationKind.Skyhaven => MapMarkKind.Village,
        WaystoneDestinationKind.Waystone or _ => string.Equals(worldId, WorldPortalTargets.Caverns, StringComparison.OrdinalIgnoreCase)
            ? MapMarkKind.CaveEntrance
            : MapMarkKind.Waystone,
    };

    /// <summary>Draws the sign of <paramref name="kind"/> in <paramref name="worldId"/> about <paramref name="center"/>.</summary>
    public static void Draw(GeometryBatch batch, Vector2 center, WaystoneDestinationKind kind, string worldId)
    {
        MapMarkKind sign = SignOf(kind, worldId);
        if (sign == MapMarkKind.HomeBed)
        {
            LandmarkGlyphs.DrawHomeBed(batch, center, Cell);
        }
        else if (sign == MapMarkKind.Village)
        {
            LandmarkGlyphs.Draw(batch, center, MapLandmarkKind.RiverVillage, Cell);
        }
        else if (sign == MapMarkKind.CaveEntrance)
        {
            LandmarkGlyphs.Draw(batch, center, MapLandmarkKind.CaveEntrance, Cell);
        }
        else
        {
            LandmarkGlyphs.DrawWaystone(batch, center, Cell);
        }
    }
}
