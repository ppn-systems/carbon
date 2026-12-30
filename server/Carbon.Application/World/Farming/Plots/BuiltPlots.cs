// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Farming.Irrigation;
using Carbon.Maps.Farming;

namespace Carbon.Application.World.Farming.Plots;

/// <summary>
/// Plots follow what is built: every change of a structure comes through here, so the rows follow the plots and a roof or
/// a sprinkler that came or went reaches them. Call under the world lock.
/// </summary>
internal sealed class BuiltPlots
{
    private readonly FarmPlotBook _book;
    private readonly SprinklerCoverage _sprinklers;
    private readonly PlotFootings _footings;
    private readonly PlotShelter _shelter;

    public BuiltPlots(FarmPlotBook book, SprinklerCoverage sprinklers, PlotFootings footings, PlotShelter shelter)
    {
        _book = book;
        _sprinklers = sprinklers;
        _footings = footings;
        _shelter = shelter;
    }

    /// <summary>The structures of a footprint changed.</summary>
    public void Follow(int tileX, int tileY, int width, int height)
    {
        // Sprinklers first, so a plot built here is born with them.
        bool sprinklersChanged = false;
        for (int y = tileY; y < tileY + Math.Max(1, height); y++)
        {
            for (int x = tileX; x < tileX + Math.Max(1, width); x++)
            {
                sprinklersChanged |= _sprinklers.Reconcile(x, y);
                _footings.Follow(x, y);
            }
        }

        _shelter.RefreshRoofs(tileX, tileY);
        if (sprinklersChanged)
        {
            const int Reach = FarmingRules.MaxSprinklerRadius;
            for (int y = tileY - Reach; y < tileY + Math.Max(1, height) + Reach; y++)
            {
                for (int x = tileX - Reach; x < tileX + Math.Max(1, width) + Reach; x++)
                {
                    if (_book.TryGet(x, y, out FarmPlot plot))
                    {
                        _shelter.RefreshSprinkling(plot);
                    }
                }
            }
        }
    }

    /// <summary>The tile of a ruin was taken by something else.</summary>
    public void DropBroken(int tileX, int tileY)
    {
        _footings.DropBroken(tileX, tileY);
        this.Follow(tileX, tileY, 1, 1);
    }
}
