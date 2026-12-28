// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>
/// Puts the outposts that reach into the chunks a world loads into it, each once. One farther off is left until its own
/// chunks are loaded: a cell is wide, and its outpost would otherwise make chunks nobody is near.
/// </summary>
internal sealed class OutpostStreamer(ChunkWorld2D world)
{
    private readonly HashSet<long> _done = [];

    /// <summary>Places what reaches the chunks from the first to the last, both counted.</summary>
    public int Ensure(int minChunkX, int minChunkY, int maxChunkX, int maxChunkY, ISet<long>? touchedChunks)
    {
        if (world.Generator is not IOutpostSites { Outposts: { } outposts })
        {
            return 0;
        }

        int minX = minChunkX * Chunk2D.Size;
        int minY = minChunkY * Chunk2D.Size;
        int maxX = ((maxChunkX + 1) * Chunk2D.Size) - 1;
        int maxY = ((maxChunkY + 1) * Chunk2D.Size) - 1;
        (int firstX, int firstY) = OutpostResolver.CellOfTile(minX, minY);
        (int lastX, int lastY) = OutpostResolver.CellOfTile(maxX, maxY);

        int placed = 0;
        for (int cellY = firstY; cellY <= lastY; cellY++)
        {
            for (int cellX = firstX; cellX <= lastX; cellX++)
            {
                if (!OutpostResolver.CouldStandNear(cellX, cellY, minX, minY, maxX, maxY, OutpostLayouts.MaxReach) ||
                    _done.Contains(Chunk2D.PackKey(cellX, cellY)))
                {
                    continue;
                }

                OutpostSite site = outposts.GetCell(cellX, cellY);
                if (site.Exists &&
                    (site.TileX < minX - OutpostLayouts.MaxReach || site.TileX > maxX + OutpostLayouts.MaxReach ||
                     site.TileY < minY - OutpostLayouts.MaxReach || site.TileY > maxY + OutpostLayouts.MaxReach))
                {
                    continue;
                }

                _ = _done.Add(Chunk2D.PackKey(cellX, cellY));
                placed += OutpostMaterializer.Materialize(world, world.Generator.Structures, in site, touchedChunks);
            }
        }

        return placed;
    }
}
