// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Maps.Building.Beds;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Needs;

/// <summary>The beds of a world as a resting player meets them (ADR-206). Call under the world lock.</summary>
internal sealed class RestingPlaces(ChunkWorld2D chunkWorld, NeedsService needs, PlayerRegistry players, float tileSize)
{
    /// <summary>Gets the bed <paramref name="asker"/> at <paramref name="position"/> would lie in, by the rule of <see cref="BedSearch"/>.</summary>
    public BedChoice Choose(PlayerState asker, Vector2 position) => BedSearch.Find(
        chunkWorld.Buildings, chunkWorld.Records, position, tileSize, needs.Config.BedReachTiles, new OtherSleepers(players.Everyone, asker));

    /// <summary>Gets whether the bed anchored on the tile still stands.</summary>
    public bool StillStands(int anchorX, int anchorY) =>
        BedSearch.TryGet(chunkWorld.Buildings, chunkWorld.Records, anchorX, anchorY, out BedPlace bed) &&
        bed.AnchorX == anchorX && bed.AnchorY == anchorY;

    /// <summary>
    /// Gets whether the bed on the tile is one of a wayfarer inn (ADR-212): it lies in the house of an inn and no player
    /// built it.
    /// </summary>
    public bool IsInnBed(int tileX, int tileY)
    {
        if (chunkWorld.Generator is not IPlaceWorld { Places: { } places } ||
            (chunkWorld.Records.TryGetRecord(tileX, tileY, out StructureRecord record) && record.OwnerId != 0UL &&
            !StructureOwners.IsFaction(record.OwnerId)))
        {
            return false;
        }

        for (int kind = 0; kind < places.Count; kind++)
        {
            if (places[kind] is not InnSites inns)
            {
                continue;
            }

            foreach ((int cellX, int cellY) in inns.Grid.CellsOver(GridRect.At(tileX, tileY).Grown(inns.Reach)))
            {
                PlaceSite site = inns.GetCell(cellX, cellY);
                if (inns.Covers(in site, tileX, tileY))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Gets whether the bed tile is under a roof (comfortable sleep).</summary>
    public bool IsRoofed(int tileX, int tileY) => chunkWorld.Buildings.Roofs.IsRoofedAt(tileX, tileY);
}
