// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// Puts the places that reach into the chunks a world loads into it, each once, owned by
/// <see cref="StructureOwners.World"/>: anyone uses them and nobody takes them down.
/// </summary>
internal sealed class PlaceStreamer(ChunkWorld2D world, Action<PlaceKind, PlaceSite>? onPlaced)
{
    private readonly HashSet<(PlaceKind Kind, long Cell)> _done = [];
    private readonly List<VillagePlacement> _scratch = [];

    /// <summary>Places what reaches the chunks from the first to the last, both counted.</summary>
    public int Ensure(int minChunkX, int minChunkY, int maxChunkX, int maxChunkY, ISet<long>? touchedChunks)
    {
        if (world.Generator is not IPlaceWorld { Places: { } places })
        {
            return 0;
        }

        int minX = minChunkX * Chunk2D.Size;
        int minY = minChunkY * Chunk2D.Size;
        int maxX = ((maxChunkX + 1) * Chunk2D.Size) - 1;
        int maxY = ((maxChunkY + 1) * Chunk2D.Size) - 1;
        int placed = 0;
        for (int i = 0; i < places.Count; i++)
        {
            PlaceSites sites = places[i];
            (int firstX, int firstY) = sites.CellOfTile(minX, minY);
            (int lastX, int lastY) = sites.CellOfTile(maxX, maxY);
            for (int cellY = firstY; cellY <= lastY; cellY++)
            {
                for (int cellX = firstX; cellX <= lastX; cellX++)
                {
                    (PlaceKind, long) key = (sites.Kind, Chunk2D.PackKey(cellX, cellY));
                    if (!sites.CouldStandNear(cellX, cellY, minX, minY, maxX, maxY, sites.Reach) || _done.Contains(key))
                    {
                        continue;
                    }

                    PlaceSite site = sites.GetCell(cellX, cellY);
                    if (site.Exists &&
                        (site.TileX < minX - sites.Reach || site.TileX > maxX + sites.Reach ||
                         site.TileY < minY - sites.Reach || site.TileY > maxY + sites.Reach))
                    {
                        continue;
                    }

                    _ = _done.Add(key);
                    if (site.Exists)
                    {
                        placed += this.Materialize(sites, in site, touchedChunks);
                        onPlaced?.Invoke(sites.Kind, site);
                    }
                }
            }
        }

        return placed;
    }

    private int Materialize(PlaceSites sites, in PlaceSite site, ISet<long>? touchedChunks)
    {
        _scratch.Clear();
        sites.Expand(in site, _scratch);
        int placed = 0;
        foreach (VillagePlacement piece in _scratch)
        {
            if (VillageMaterializer.TryPlace(world, world.Generator.Structures, in piece, StructureOwners.World))
            {
                placed++;
                _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(piece.X), Chunk2D.ToChunkCoord(piece.Y)));
            }
        }

        return placed;
    }
}
