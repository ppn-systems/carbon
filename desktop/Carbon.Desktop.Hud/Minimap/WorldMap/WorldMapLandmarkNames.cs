// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>The locale keys of the places a map names.</summary>
internal static class WorldMapLandmarkNames
{
    /// <summary>Gets the name the map writes for <paramref name="place"/>; the one spot a place's name comes from.</summary>
    public static string Name(in MapLandmark place) => GameText.Get(Key(place.Type));

    public static string Key(PointOfInterestKind type) => Key(MapLandmarkMapper.FromPointOfInterest(type));

    public static string Key(MapLandmarkKind type) => type switch
    {
        MapLandmarkKind.DesertVillage => "world_map.landmark_desert_village",
        MapLandmarkKind.SnowVillage => "world_map.landmark_snow_village",
        MapLandmarkKind.SwampVillage => "world_map.landmark_swamp_village",
        MapLandmarkKind.MountainShrine => "world_map.landmark_shrine",
        MapLandmarkKind.CaveEntrance => "world_map.landmark_cave_entrance",
        MapLandmarkKind.CaveExit => "world_map.landmark_cave_exit",
        MapLandmarkKind.None or MapLandmarkKind.RiverVillage or _ => "world_map.landmark_river_village",
    };
}
