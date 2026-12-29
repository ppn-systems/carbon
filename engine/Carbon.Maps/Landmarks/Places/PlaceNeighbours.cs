// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Caverns;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Landmarks.Outposts;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// What else a world has placed, for a lone place to keep clear of: the first spawn, villages and shrines, cave mouths,
/// moored balloons and outposts.
/// </summary>
internal sealed class PlaceNeighbours(
    PointOfInterestResolver landmarks,
    CaveEntranceResolver caves,
    WildBalloonResolver balloons,
    OutpostResolver outposts,
    Lazy<(int X, int Y)> spawn)
{
    /// <summary>Gets whether the tile is at least <paramref name="distance"/> tiles from the first spawn.</summary>
    public bool IsFarFromSpawn(int tileX, int tileY, int distance)
    {
        (int spawnX, int spawnY) = spawn.Value;
        long dx = tileX - (long)spawnX;
        long dy = tileY - (long)spawnY;
        return (dx * dx) + (dy * dy) >= (long)distance * distance;
    }

    /// <summary>Gets whether no shrine, cave mouth, balloon or outpost lies within <paramref name="distance"/> tiles.</summary>
    public bool IsClearOfSites(int tileX, int tileY, int distance) =>
        !caves.TryGetNearTile(tileX, tileY, distance, out _) &&
        !balloons.IsWithin(tileX, tileY, distance) &&
        !outposts.IsWithin(tileX, tileY, distance) &&
        !landmarks.IsNearAny(tileX, tileY, distance);

    /// <summary>Gets whether no village's footprint lies within <paramref name="distance"/> tiles. The costliest to know.</summary>
    public bool IsClearOfVillages(int tileX, int tileY, int distance) => !landmarks.IsVillageWithin(tileX, tileY, distance);
}
