// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Villages;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>The words for the places a map names.</summary>
internal static class WorldMapLandmarkNames
{
    /// <summary>
    /// Gets the name the map writes for <paramref name="place"/>: a village's own name (ADR-152), else what the place is. The
    /// one spot a place's name comes from.
    /// </summary>
    public static string Name(in MapLandmark place, ulong worldSeed) =>
        place.Type.IsVillage() ? KnownVillages.NameOf(in place, worldSeed) : GameText.Get(Key(place.Type));

    /// <summary>Gets the key of what a place of a kind is; for a village, its land ("River village").</summary>
    public static string Key(PointOfInterestKind type) => Key(MapLandmarkMapper.FromPointOfInterest(type));

    public static string Key(MapLandmarkKind type) => type switch
    {
        MapLandmarkKind.DesertVillage => "village_land.desert",
        MapLandmarkKind.SnowVillage => "village_land.snow",
        MapLandmarkKind.SwampVillage => "village_land.swamp",
        MapLandmarkKind.MountainShrine => "world_map.landmark_shrine",
        MapLandmarkKind.CaveEntrance => "world_map.landmark_cave_entrance",
        MapLandmarkKind.CaveExit => "world_map.landmark_cave_exit",
        MapLandmarkKind.Balloon => "world_map.landmark_balloon",
        MapLandmarkKind.Motherlode => "world_map.landmark_motherlode",
        MapLandmarkKind.OutpostHeld => "world_map.landmark_outpost_held",
        MapLandmarkKind.OutpostFreed => "world_map.landmark_outpost_freed",
        MapLandmarkKind.Inn => "world_map.landmark_inn",
        MapLandmarkKind.Lighthouse => "world_map.landmark_lighthouse",
        MapLandmarkKind.HotSpring => "world_map.landmark_hotspring",
        MapLandmarkKind.Shipwreck => "world_map.landmark_shipwreck",
        MapLandmarkKind.SunkenTemple => "world_map.landmark_sunken_temple",
        MapLandmarkKind.None or MapLandmarkKind.RiverVillage or _ => "village_land.river",
    };
}
