// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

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

    public static string Key(MapLandmarkKind type) => MapSign.Of(type).NameKey;
}
