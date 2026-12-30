// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Landmarks.Balloons;

/// <summary>Puts the balloons near the chunks a world loads into it, each cell once.</summary>
internal sealed class WildBalloonStreamer(ChunkWorld2D world)
{
    private readonly HashSet<long> _done = [];

    /// <summary>Places what stands near the chunks from the first to the last, both counted.</summary>
    public int Ensure(int minChunkX, int minChunkY, int maxChunkX, int maxChunkY, ISet<long>? touchedChunks)
    {
        if (world.Generator is not IWildBalloonSites { Balloons: { } balloons })
        {
            return 0;
        }

        GridRect loaded = GridRect.OfChunks(minChunkX, minChunkY, maxChunkX, maxChunkY);
        SiteGrid grid = WildBalloonResolver.Grid;
        int placed = 0;
        foreach ((int cellX, int cellY) in grid.CellsOver(loaded))
        {
            if (grid.CouldStandNear(cellX, cellY, loaded, reach: 0) && _done.Add(Chunk2D.PackKey(cellX, cellY)))
            {
                WildBalloonSite site = balloons.GetCell(cellX, cellY);
                placed += WildBalloonMaterializer.Materialize(world, world.Generator.Structures, in site, touchedChunks);
            }
        }

        return placed;
    }
}
