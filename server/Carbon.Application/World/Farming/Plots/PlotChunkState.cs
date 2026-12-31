// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Replication.Chunks;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Maps.Farming;

namespace Carbon.Application.World.Farming.Plots;

/// <summary>The plots of a chunk, for a player near enough to ask for it. Takes the world lock.</summary>
internal sealed class PlotChunkState
{
    private readonly Lock _gate;
    private readonly ChunkReach _reach;
    private readonly FarmPlotBook _book;
    private readonly FieldClimate _climate;
    private readonly PlotNews _news;

    public PlotChunkState(Lock gate, ChunkReach reach, FarmPlotBook book, FieldClimate climate, PlotNews news)
    {
        _gate = gate;
        _reach = reach;
        _book = book;
        _climate = climate;
        _news = news;
    }

    public bool TryPopulate(ulong connectionId, int chunkX, int chunkY, int start, FarmPlotsChangedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        lock (_gate)
        {
            if (!_reach.IsWithinLocked(connectionId, chunkX, chunkY) || !_book.TryGetChunk(chunkX, chunkY, out List<FarmPlot> plots) ||
                start >= plots.Count)
            {
                return false;
            }

            int count = Math.Min(FarmPlotsChangedEvent.MaxPlots, plots.Count - start);
            FarmPlotWire[] rows = new FarmPlotWire[count];
            long now = _climate.UtcSeconds;
            for (int i = 0; i < count; i++)
            {
                rows[i] = _news.SnapshotOf(plots[start + i], now);
            }

            packet.Plots = rows;

            return true;
        }
    }
}
