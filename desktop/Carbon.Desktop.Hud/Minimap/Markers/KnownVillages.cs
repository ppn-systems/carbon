// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>
/// The villages the player has seen in the bound world, and which of them a tile is near (ADR-152 D3). Only the explored map
/// is asked: a village nobody has seen has no name here, and no site is computed to find one.
/// </summary>
/// <param name="map">The explored map of the bound world.</param>
internal sealed class KnownVillages(ExploredMap map)
{
    /// <summary>A village farther than this from a tile is not near it, in tiles from its centre.</summary>
    internal const int NearTiles = 96;

    /// <summary>Gets a value that changes when a village may have become known or another world was bound.</summary>
    public (ulong Seed, int Bind, int Places) Revision => (map.WorldSeed, map.Chunks.BindVersion, map.Chunks.Landmarks.Count);

    /// <summary>Gets the name of the nearest known village to a tile, or <see langword="null"/> when none is near.</summary>
    public string? NameNear(int tileX, int tileY) => NameNear(map.Chunks.Landmarks, map.WorldSeed, tileX, tileY);

    /// <summary>Gets the name of the village centred on a tile when the player has seen it, or <see langword="null"/>.</summary>
    public string? NameAt(int tileX, int tileY)
    {
        IReadOnlyList<MapLandmark> places = map.Chunks.Landmarks;
        for (int i = 0; i < places.Count; i++)
        {
            MapLandmark place = places[i];
            if (place.TileX == tileX && place.TileY == tileY && place.Type.IsVillage())
            {
                return NameOf(in place, map.WorldSeed);
            }
        }

        return null;
    }

    /// <summary>Gets the name of the nearest village of <paramref name="places"/> to a tile, or <see langword="null"/>.</summary>
    public static string? NameNear(IReadOnlyList<MapLandmark> places, ulong seed, int tileX, int tileY) =>
        TryFind(places, tileX, tileY, out MapLandmark village) ? NameOf(in village, seed) : null;

    /// <summary>Gets the name of a village on the explored map.</summary>
    public static string NameOf(in MapLandmark village, ulong seed) =>
        VillageNames.Of(seed, MapLandmarkMapper.ToPointOfInterest(village.Type), village.TileX, village.TileY);

    /// <summary>Finds the village of <paramref name="places"/> whose centre is nearest a tile and at most <see cref="NearTiles"/> from it.</summary>
    public static bool TryFind(IReadOnlyList<MapLandmark> places, int tileX, int tileY, out MapLandmark village)
    {
        ArgumentNullException.ThrowIfNull(places);
        long best = ((long)NearTiles * NearTiles) + 1;
        village = default;
        for (int i = 0; i < places.Count; i++)
        {
            MapLandmark place = places[i];
            long dx = (long)place.TileX - tileX;
            long dy = (long)place.TileY - tileY;
            long distance = (dx * dx) + (dy * dy);
            if (distance < best && place.Type.IsVillage())
            {
                best = distance;
                village = place;
            }
        }

        return best <= (long)NearTiles * NearTiles;
    }
}
