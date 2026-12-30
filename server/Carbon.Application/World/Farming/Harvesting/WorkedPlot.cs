// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Farming.Plots;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Items.Containers;
using Carbon.Maps.Farming;

namespace Carbon.Application.World.Farming.Harvesting;

/// <summary>
/// What follows work that changed a plot: the row is unsaved and tied to the worker's bag, both are told, and a harvest
/// asks for its save. Call under the world lock.
/// </summary>
internal sealed class WorkedPlot
{
    private readonly FarmPlotBook _book;
    private readonly PlotNews _news;
    private readonly HandBag _bag;
    private readonly IExchangeMarks _exchanges;
    private readonly HarvestSavePace? _pace;

    /// <param name="book">The plots of the world.</param>
    /// <param name="news">What is told about a plot.</param>
    /// <param name="bag">What is told about the bag.</param>
    /// <param name="exchanges">Who exchanged items and owes a save.</param>
    /// <param name="pace">The saves after a harvest, or null where plots are not stored.</param>
    public WorkedPlot(FarmPlotBook book, PlotNews news, HandBag bag, IExchangeMarks exchanges, HarvestSavePace? pace)
    {
        _book = book;
        _news = news;
        _bag = bag;
        _exchanges = exchanges;
        _pace = pace;
    }

    public void Record(PlayerState state, FarmPlot plot, ReadOnlySpan<ItemSlot> before, bool harvested)
    {
        Guid character = state.SourceCharacter.Id;
        _book.MarkDirty(plot);
        _book.Touch(plot, character);
        _news.Changed(plot);
        _bag.Stage(state, before);
        _exchanges.MarkExchanged(character);
        if (harvested)
        {
            _pace?.Request(character);
        }
    }

    /// <summary>The asker's view may be behind, so a refusal shows the plot as it is too.</summary>
    public void Refused(FarmPlot plot) => _news.Changed(plot);
}
