// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>Rules that go with <see cref="MapLandmarkKind"/>.</summary>
internal static class MapLandmarkKinds
{
    /// <summary>Gets whether this kind is a village of any style.</summary>
    public static bool IsVillage(this MapLandmarkKind kind) =>
        kind is MapLandmarkKind.RiverVillage or MapLandmarkKind.DesertVillage or MapLandmarkKind.SnowVillage or MapLandmarkKind.SwampVillage;

    /// <summary>Gets whether a landmark of this kind stays on the map once seen.</summary>
    public static bool IsLasting(this MapLandmarkKind kind) =>
        kind is MapLandmarkKind.RiverVillage
            or MapLandmarkKind.DesertVillage
            or MapLandmarkKind.SnowVillage
            or MapLandmarkKind.SwampVillage
            or MapLandmarkKind.MountainShrine
            or MapLandmarkKind.CaveEntrance
            or MapLandmarkKind.CaveExit
            or MapLandmarkKind.Balloon
            or MapLandmarkKind.Motherlode
            or MapLandmarkKind.OutpostHeld
            or MapLandmarkKind.OutpostFreed
            or MapLandmarkKind.Inn
            or MapLandmarkKind.Lighthouse or MapLandmarkKind.HotSpring
            or MapLandmarkKind.Shipwreck
            or MapLandmarkKind.SunkenTemple;
}
