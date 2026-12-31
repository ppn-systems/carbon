// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;

namespace Carbon.Maps.Landmarks;

/// <summary>Rules that go with <see cref="PointOfInterestKind"/>.</summary>
public static class PointOfInterestKinds
{
    /// <summary>Gets whether a kind of site is a village of any land: people live there, it has streets and a name.</summary>
    public static bool IsVillage(this PointOfInterestKind kind) =>
        kind is PointOfInterestKind.RiverVillage or PointOfInterestKind.DesertVillage or PointOfInterestKind.SnowVillage or PointOfInterestKind.SwampVillage;
}
