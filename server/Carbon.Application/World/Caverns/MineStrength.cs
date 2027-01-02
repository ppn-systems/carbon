// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Caverns;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Maps.Topography;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// How strong the ground of a chest is: in a cavern the tier and the distance of its mine's entrance (ADR-194 D5, D6), in
/// the underworld those of the tile itself (ADR-227 D12).
/// </summary>
internal sealed class MineStrength(ChunkWorld2D chunkWorld)
{
    /// <summary>Gets the zone tier of a tile, and how far what gives it its strength lies from the origin, in tiles.</summary>
    public (int Tier, double Tiles) At(int tileX, int tileY)
    {
        if (chunkWorld.Generator is UnderworldWorldGenerator below)
        {
            return (ZoneProgression.GetZoneTier(below.Seed, tileX, tileY), Distance(tileX, tileY));
        }

        if (chunkWorld.Generator.Caves is not { } caves)
        {
            return (0, 0d);
        }

        CaveEntranceSite site = caves.SiteOfTile(tileX, tileY);
        return site.Exists
            ? (site.ZoneTier, Distance(site.TileX, site.TileY))
            : (0, 0d);
    }

    private static double Distance(int tileX, int tileY) => Math.Sqrt(((double)tileX * tileX) + ((double)tileY * tileY));
}
