// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Gives the chests of a ruin to the caches that fill again (ADR-227 D12), once the ruin stands. A chest never filled is
/// filled at once; one already looted waits its turn, also after a restart. Call under the world lock.
/// </summary>
internal sealed class RuinChests(ChunkWorld2D chunkWorld, ChestContents chests, MinerCacheRefill refill)
{
    private readonly List<VillagePlacement> _pieces = [];

    public void OnPlaceRaised(PlaceKind kind, PlaceSite site)
    {
        if (chunkWorld.Generator is not IPlaceWorld { Places: { } places })
        {
            return;
        }

        foreach (PlaceSites sites in places)
        {
            if (sites.Kind != kind || sites is not UnderworldYardSites)
            {
                continue;
            }

            _pieces.Clear();
            sites.Expand(in site, _pieces);
            foreach (VillagePlacement piece in _pieces)
            {
                if (piece.Type is StructureKind.MinerCache or StructureKind.OldChest &&
                    chunkWorld.Buildings.TryGetStructure(piece.X, piece.Y, out StructureTile standing) && standing.Type == piece.Type)
                {
                    refill.OnCacheLocked(piece.X, piece.Y, isNew: chests.IsEmptySinceLocked(piece.X, piece.Y, 0L));
                }
            }
        }
    }
}
