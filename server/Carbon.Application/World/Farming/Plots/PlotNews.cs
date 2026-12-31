// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Contracts.Maps.Farming;
using Carbon.Maps.Farming;

namespace Carbon.Application.World.Farming.Plots;

/// <summary>What is told about a plot: its state as the players see it, and each change to those near its tile.</summary>
internal sealed class PlotNews
{
    private readonly FieldClimate _climate;
    private readonly OutboundTickBuffer _outbound;
    private readonly Func<int, int, (int Offset, int Count)> _appendTileRecipients;

    public PlotNews(FieldClimate climate, OutboundTickBuffer outbound, Func<int, int, (int Offset, int Count)> appendTileRecipients)
    {
        _climate = climate;
        _outbound = outbound;
        _appendTileRecipients = appendTileRecipients;
    }

    /// <summary>Gets the plot as it is at <paramref name="now"/>; a removed or broken one is gone to the client.</summary>
    public FarmPlotWire SnapshotOf(FarmPlot plot, long now, bool removed = false) => new()
    {
        TileX = plot.TileX,
        TileY = plot.TileY,
        Crop = plot.Crop,
        Marks = (plot.Roofed ? FarmPlotMarks.Roofed : FarmPlotMarks.None) |
            (plot.Sprinkled ? FarmPlotMarks.Sprinkled : FarmPlotMarks.None) |
            (removed || plot.IsBroken ? FarmPlotMarks.Removed : FarmPlotMarks.None),
        GrownSeconds = (int)plot.GrownAt(_climate.At(now)),
        WateredSeconds = (int)Math.Max(0, plot.WateredUntil - now),
    };

    /// <summary>Call under the world lock.</summary>
    public void Changed(FarmPlot plot, bool removed = false)
    {
        (int offset, int count) = _appendTileRecipients(plot.TileX, plot.TileY);
        if (count > 0)
        {
            _outbound.Pending.FarmPlots.Add(new OutboundFarmPlot(offset, count, this.SnapshotOf(plot, _climate.UtcSeconds, removed)));
        }
    }
}
