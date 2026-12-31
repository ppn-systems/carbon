// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Farming;

namespace Carbon.Application.World.Farming.Plots;

/// <summary>The fields' share of a night that was slept (ADR-200 D9). Call under the world lock.</summary>
internal sealed class FieldNight(FarmPlotBook book, FieldClimate climate, PlotNews news)
{
    public void PassLocked(long seconds)
    {
        GrowthConditions conditions = climate.Now();
        foreach (FarmPlot plot in book.All)
        {
            if (plot.Pass(seconds, conditions))
            {
                book.MarkDirty(plot);
                news.Changed(plot);
            }
        }
    }
}
