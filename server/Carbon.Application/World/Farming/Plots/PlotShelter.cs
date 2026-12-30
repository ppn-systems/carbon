// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Farming.Irrigation;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Farming.Plots;

/// <summary>
/// What is over and around a plot: the roof that keeps rain off and the sprinkler that keeps it wet. A change closes the
/// growth counted until then. Call under the world lock.
/// </summary>
internal sealed class PlotShelter
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly FarmPlotBook _book;
    private readonly SprinklerCoverage _sprinklers;
    private readonly FieldClimate _climate;
    private readonly PlotNews _news;

    public PlotShelter(ChunkWorld2D chunkWorld, FarmPlotBook book, SprinklerCoverage sprinklers, FieldClimate climate, PlotNews news)
    {
        _chunkWorld = chunkWorld;
        _book = book;
        _sprinklers = sprinklers;
        _climate = climate;
        _news = news;
    }

    /// <summary>Looks again at the roofs that a change at the tile may have touched.</summary>
    public void RefreshRoofs(int tileX, int tileY)
    {
        if (_book.Count == 0)
        {
            return;
        }

        const int Span = RoomDetector.DefaultMaxRoofSpan * 2;
        for (int cy = Chunk2D.ToChunkCoord(tileY - Span); cy <= Chunk2D.ToChunkCoord(tileY + Span); cy++)
        {
            for (int cx = Chunk2D.ToChunkCoord(tileX - Span); cx <= Chunk2D.ToChunkCoord(tileX + Span); cx++)
            {
                if (!_book.TryGetChunk(cx, cy, out List<FarmPlot> plots))
                {
                    continue;
                }

                foreach (FarmPlot plot in plots)
                {
                    if (plot.SetRoofed(_chunkWorld.Buildings.Roofs.IsRoofedAt(plot.TileX, plot.TileY), _climate.Now()))
                    {
                        this.Keep(plot);
                    }
                }
            }
        }
    }

    public void RefreshSprinkling(FarmPlot plot)
    {
        if (plot.SetSprinkled(_sprinklers.Covers(plot), _climate.Now()))
        {
            this.Keep(plot);
        }
    }

    /// <summary>Takes a change of who trusts whom: every plot follows it from now on.</summary>
    public void RefreshSprinklers()
    {
        foreach (FarmPlot plot in _book.All)
        {
            this.RefreshSprinkling(plot);
        }
    }

    private void Keep(FarmPlot plot)
    {
        _book.MarkDirty(plot);
        _news.Changed(plot);
    }
}
