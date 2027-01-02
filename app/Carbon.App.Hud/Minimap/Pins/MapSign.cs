// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Minimap.WorldMap.Marks;

namespace Carbon.App.Hud.Minimap.Pins;

/// <summary>The one description of the sign of each place: its mark on the World Map, its icon on the minimap and the key of its name.</summary>
/// <param name="Mark">What it is on the World Map.</param>
/// <param name="Icon">What it is on the minimap.</param>
/// <param name="NameKey">The key of what it is called; for a village, of its land.</param>
internal readonly record struct MapSign(MapMarkKind Mark, MinimapIconKind Icon, string NameKey)
{
    private static readonly MapLandmarkKind[] s_places = PlacesByIcon();

    /// <summary>Gets the sign of a place of <paramref name="place"/>; <see cref="MapLandmarkKind.None"/> has none.</summary>
    public static MapSign Of(MapLandmarkKind place) => place switch
    {
        MapLandmarkKind.RiverVillage => new(MapMarkKind.Village, MinimapIconKind.Village, "village_land.river"),
        MapLandmarkKind.DesertVillage => new(MapMarkKind.Village, MinimapIconKind.Village, "village_land.desert"),
        MapLandmarkKind.SnowVillage => new(MapMarkKind.Village, MinimapIconKind.Village, "village_land.snow"),
        MapLandmarkKind.SwampVillage => new(MapMarkKind.Village, MinimapIconKind.Village, "village_land.swamp"),
        MapLandmarkKind.MountainShrine => new(MapMarkKind.Shrine, MinimapIconKind.Shrine, "world_map.landmark_shrine"),
        MapLandmarkKind.CaveEntrance => new(MapMarkKind.CaveEntrance, MinimapIconKind.CaveEntrance, "world_map.landmark_cave_entrance"),
        MapLandmarkKind.CaveExit => new(MapMarkKind.CaveExit, MinimapIconKind.CaveExit, "world_map.landmark_cave_exit"),
        MapLandmarkKind.DeepShaft => new(MapMarkKind.DeepShaft, MinimapIconKind.DeepShaft, "world_map.landmark_deep_shaft"),
        MapLandmarkKind.DeepAscent => new(MapMarkKind.DeepAscent, MinimapIconKind.DeepAscent, "world_map.landmark_deep_ascent"),
        MapLandmarkKind.LeftHome => new(MapMarkKind.LeftHome, MinimapIconKind.LeftHome, "world_map.landmark_left_home"),
        MapLandmarkKind.MinersCamp => new(MapMarkKind.MinersCamp, MinimapIconKind.MinersCamp, "world_map.landmark_miners_camp"),
        MapLandmarkKind.RootTemple => new(MapMarkKind.RootTemple, MinimapIconKind.RootTemple, "world_map.landmark_root_temple"),
        MapLandmarkKind.GreatTemple => new(MapMarkKind.GreatTemple, MinimapIconKind.GreatTemple, "world_map.landmark_great_temple"),
        MapLandmarkKind.Balloon => new(MapMarkKind.Airship, MinimapIconKind.Airship, "world_map.landmark_balloon"),
        MapLandmarkKind.Motherlode => new(MapMarkKind.Motherlode, MinimapIconKind.Motherlode, "world_map.landmark_motherlode"),
        MapLandmarkKind.OutpostHeld => new(MapMarkKind.OutpostHeld, MinimapIconKind.OutpostHeld, "world_map.landmark_outpost_held"),
        MapLandmarkKind.OutpostFreed => new(MapMarkKind.OutpostFreed, MinimapIconKind.OutpostFreed, "world_map.landmark_outpost_freed"),
        MapLandmarkKind.Inn => new(MapMarkKind.Inn, MinimapIconKind.Inn, "world_map.landmark_inn"),
        MapLandmarkKind.Lighthouse => new(MapMarkKind.Lighthouse, MinimapIconKind.Lighthouse, "world_map.landmark_lighthouse"),
        MapLandmarkKind.HotSpring => new(MapMarkKind.HotSpring, MinimapIconKind.HotSpring, "world_map.landmark_hotspring"),
        MapLandmarkKind.Shipwreck => new(MapMarkKind.Shipwreck, MinimapIconKind.Shipwreck, "world_map.landmark_shipwreck"),
        MapLandmarkKind.SunkenTemple => new(MapMarkKind.SunkenTemple, MinimapIconKind.SunkenTemple, "world_map.landmark_sunken_temple"),
        MapLandmarkKind.KeeperLair => new(MapMarkKind.KeeperLair, MinimapIconKind.KeeperLair, "world_map.landmark_keeper_lair"),
        MapLandmarkKind.None or _ => throw new ArgumentOutOfRangeException(nameof(place), place, "No sign is described for this place."),
    };

    /// <summary>Gets the place a minimap icon is the sign of; the first of them for villages, none for a figure.</summary>
    public static MapLandmarkKind PlaceOf(MinimapIconKind icon) => s_places[(int)icon];

    private static MapLandmarkKind[] PlacesByIcon()
    {
        MapLandmarkKind[] places = new MapLandmarkKind[Enum.GetValues<MinimapIconKind>().Length];
        foreach (MapLandmarkKind place in Enum.GetValues<MapLandmarkKind>())
        {
            if (place != MapLandmarkKind.None && places[(int)Of(place).Icon] == MapLandmarkKind.None)
            {
                places[(int)Of(place).Icon] = place;
            }
        }

        return places;
    }
}
