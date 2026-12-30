// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>Rules that go with <see cref="MapLandmarkKind"/>.</summary>
internal static class MapLandmarkKinds
{
    /// <summary>Gets whether this kind is a village of any style.</summary>
    public static bool IsVillage(this MapLandmarkKind kind) =>
        kind is MapLandmarkKind.RiverVillage or MapLandmarkKind.DesertVillage or MapLandmarkKind.SnowVillage or MapLandmarkKind.SwampVillage;

    /// <summary>Gets whether a landmark of this kind stays on the map once seen: every place the game knows does.</summary>
    public static bool IsLasting(this MapLandmarkKind kind) => kind != MapLandmarkKind.None && Enum.IsDefined(kind);

    /// <summary>
    /// Gets whether the minimap takes a place of this kind from the explored map. Villages and shrines come to it from the
    /// streamed chunks, and caves from the world's cave sites.
    /// </summary>
    public static bool IsMinimapSignFromExploredMap(this MapLandmarkKind kind) =>
        kind.IsLasting() && !kind.IsVillage() &&
        kind is not (MapLandmarkKind.MountainShrine or MapLandmarkKind.CaveEntrance or MapLandmarkKind.CaveExit);
}
