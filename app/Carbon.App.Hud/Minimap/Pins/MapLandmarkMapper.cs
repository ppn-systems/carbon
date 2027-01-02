// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.App.Hud.Minimap.Pins;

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

    /// <summary>The point of interest a mark stands for; a cave's portal is none.</summary>
    public static PointOfInterestKind ToPointOfInterest(MapLandmarkKind kind) =>
        // A village and the shrine have one number on both sides.
        kind.IsVillage() || kind == MapLandmarkKind.MountainShrine ? (PointOfInterestKind)kind : PointOfInterestKind.None;

    /// <summary>The mark of a lone place of a kind.</summary>
    public static MapLandmarkKind FromPlace(PlaceKind kind) => kind switch
    {
        PlaceKind.Inn => MapLandmarkKind.Inn,
        PlaceKind.Lighthouse => MapLandmarkKind.Lighthouse,
        PlaceKind.HotSpring => MapLandmarkKind.HotSpring,
        PlaceKind.Shipwreck => MapLandmarkKind.Shipwreck,
        PlaceKind.SunkenTemple => MapLandmarkKind.SunkenTemple,

        // The ruins below are not marked on the map.
        PlaceKind.LeftHome => MapLandmarkKind.LeftHome,
        PlaceKind.MinersCamp => MapLandmarkKind.MinersCamp,
        PlaceKind.RootTemple => MapLandmarkKind.RootTemple,
        PlaceKind.GreatTemple => MapLandmarkKind.GreatTemple,
        _ => MapLandmarkKind.None,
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
