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

        GridRect loaded = GridRect.OfChunks(minChunkX, minChunkY, maxChunkX, maxChunkY);
        SiteGrid grid = OutpostResolver.Grid;
        int placed = 0;
        foreach ((int cellX, int cellY) in grid.CellsOver(loaded))
        {
            if (!grid.CouldStandNear(cellX, cellY, loaded, OutpostLayouts.MaxReach) || _done.Contains(Chunk2D.PackKey(cellX, cellY)))
            {
                continue;
            }

            OutpostSite site = outposts.GetCell(cellX, cellY);
            if (site.Exists && !loaded.Grown(OutpostLayouts.MaxReach).Contains(site.TileX, site.TileY))
            {
                continue;
            }

            _ = _done.Add(Chunk2D.PackKey(cellX, cellY));
            placed += OutpostMaterializer.Materialize(world, world.Generator.Structures, in site, touchedChunks);
        }

        return placed;
    }
}
