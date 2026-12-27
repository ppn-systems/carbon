// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Caverns;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Caverns;

/// <summary>How strong the mine a tile of a cavern lies in is: the tier and the distance of its entrance (ADR-194 D5, D6).</summary>
internal sealed class MineStrength(ChunkWorld2D chunkWorld)
{
    /// <summary>Gets the zone tier of the mine of a tile, and how far its entrance lies from the origin, in tiles.</summary>
    public (int Tier, double Tiles) At(int tileX, int tileY)
    {
        if (chunkWorld.Generator.Caves is not { } caves)
        {
            return (0, 0d);
        }

        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(tileX, tileY);
        CaveEntranceSite site = caves.GetCell(cellX, cellY);
        return site.Exists
            ? (site.ZoneTier, Math.Sqrt(((double)site.TileX * site.TileX) + ((double)site.TileY * site.TileY)))
            : (0, 0d);
    }
}
