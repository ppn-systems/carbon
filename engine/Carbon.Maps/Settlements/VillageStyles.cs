// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Landmarks;

namespace Carbon.Maps.Settlements;

/// <summary>Which <see cref="VillageStyle"/> a settlement is built and stocked in.</summary>
public static class VillageStyles
{
    /// <summary>Gets the style of a settlement of a kind.</summary>
    public static VillageStyle Of(PointOfInterestKind kind) => kind switch
    {
        PointOfInterestKind.DesertVillage => VillageStyle.Desert,
        PointOfInterestKind.SnowVillage => VillageStyle.Snow,
        PointOfInterestKind.SwampVillage => VillageStyle.Swamp,
        PointOfInterestKind.RiverVillage or PointOfInterestKind.MountainShrine or PointOfInterestKind.None or _ => VillageStyle.Temperate,
    };
}
