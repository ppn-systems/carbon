// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// What the board of an inn says (ADR-212 D5): the nearest village and the nearest cave mouth. It comes from the public
/// seed alone, so the client reads it by itself.
/// </summary>
/// <param name="Village">The nearest village.</param>
/// <param name="Cave">The nearest cave mouth.</param>
public readonly record struct BoardReading(Waymark Village, Waymark Cave)
{
    /// <summary>How many sites of the landmark grid off a board looks for a village.</summary>
    public const int VillageSiteRadius = 12;

    /// <summary>How many cave cells off a board looks for a mouth.</summary>
    public const int CaveCellRadius = 12;

    /// <summary>
    /// Reads the board on a tile. It may resolve hundreds of sites: call it off the frame and keep the answer.
    /// </summary>
    public static BoardReading At(
        ProceduralWorldGenerator generator, int tileX, int tileY, int villageSiteRadius = VillageSiteRadius, int caveCellRadius = CaveCellRadius)
    {
        ArgumentNullException.ThrowIfNull(generator);
        Waymark village = generator.Landmarks.TryFindNearestVillage(tileX, tileY, villageSiteRadius, out PointOfInterest poi)
            ? new Waymark(true, poi.TileX, poi.TileY, poi.Type)
            : default;
        Waymark cave = generator.Caves.TryFindNearest(tileX, tileY, caveCellRadius, out CaveEntranceSite mouth)
            ? new Waymark(true, mouth.TileX, mouth.TileY, PointOfInterestKind.None)
            : default;
        return new BoardReading(village, cave);
    }
}
