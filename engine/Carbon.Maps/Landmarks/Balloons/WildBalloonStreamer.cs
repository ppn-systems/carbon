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

        int minX = minChunkX * Chunk2D.Size;
        int minY = minChunkY * Chunk2D.Size;
        int maxX = ((maxChunkX + 1) * Chunk2D.Size) - 1;
        int maxY = ((maxChunkY + 1) * Chunk2D.Size) - 1;
        (int firstX, int firstY) = WildBalloonResolver.CellOfTile(minX, minY);
        (int lastX, int lastY) = WildBalloonResolver.CellOfTile(maxX, maxY);

        int placed = 0;
        for (int cellY = firstY; cellY <= lastY; cellY++)
        {
            for (int cellX = firstX; cellX <= lastX; cellX++)
            {
                if (WildBalloonResolver.CouldStandNear(cellX, cellY, minX, minY, maxX, maxY, reach: 0) &&
                    _done.Add(Chunk2D.PackKey(cellX, cellY)))
                {
                    WildBalloonSite site = balloons.GetCell(cellX, cellY);
                    placed += WildBalloonMaterializer.Materialize(world, world.Generator.Structures, in site, touchedChunks);
                }
            }
        }

        return placed;
    }
}
