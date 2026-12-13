// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>
/// Explicit Anti-Corruption Layer mapping engine landmark and portal types to HUD <see cref="MapLandmarkKind"/> values.
/// </summary>
internal static class MapLandmarkMapper
{
    public static MapLandmarkKind FromPointOfInterest(PointOfInterestKind type) => type switch
    {
        PointOfInterestKind.RiverVillage => MapLandmarkKind.RiverVillage,
        PointOfInterestKind.MountainShrine => MapLandmarkKind.MountainShrine,
        PointOfInterestKind.DesertVillage => MapLandmarkKind.DesertVillage,
        PointOfInterestKind.SnowVillage => MapLandmarkKind.SnowVillage,
        PointOfInterestKind.SwampVillage => MapLandmarkKind.SwampVillage,
        PointOfInterestKind.None or _ => MapLandmarkKind.None,
    };

    public static MapLandmarkKind FromCavePortal(StructureKind portalKind)
    {
        if (portalKind == StructureKind.CaveEntrance)
        {
            return MapLandmarkKind.CaveEntrance;
        }

        return portalKind == StructureKind.CaveExit ? MapLandmarkKind.CaveExit : MapLandmarkKind.None;
    }
}
