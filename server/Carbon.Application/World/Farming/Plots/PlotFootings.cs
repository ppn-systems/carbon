// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Farming.Irrigation;
using Carbon.Application.World.Grounds;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Farming.Plots;

/// <summary>
/// The plot of a tile follows what stands on the tile: built or planned, broken in a battle, built again, or gone. Call
/// under the world lock.
/// </summary>
internal sealed class PlotFootings
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly FarmPlotBook _book;
    private readonly SprinklerCoverage _sprinklers;
    private readonly DefenceGrounds _defence;
    private readonly FieldClimate _climate;
    private readonly PlotNews _news;

    public PlotFootings(
        ChunkWorld2D chunkWorld, FarmPlotBook book, SprinklerCoverage sprinklers, DefenceGrounds defence, FieldClimate climate, PlotNews news)
    {
        _chunkWorld = chunkWorld;
        _book = book;
        _sprinklers = sprinklers;
        _defence = defence;
        _climate = climate;
        _news = news;
    }

    /// <summary>Gets whether a plot or its blueprint is on the tile, and whose.</summary>
    public bool TryFind(int tileX, int tileY, out ulong ownerId)
    {
        ownerId = 0;
        if (_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) && tile.Type == StructureKind.FarmPlot && !tile.IsDestroyed)
        {
            ownerId = _chunkWorld.Records.TryGetRecord(tileX, tileY, out StructureRecord record) ? record.OwnerId : 0;
            return true;
        }

        if (_chunkWorld.SiteBook.TryGetSiteAt(tileX, tileY, out _, out _, out ConstructionSite site) && site.Type == StructureKind.FarmPlot)
        {
            ownerId = site.OwnerId;
            return true;
        }

        return false;
    }

    public void Follow(int tileX, int tileY)
    {
        bool exists = this.TryFind(tileX, tileY, out ulong owner);
        if (_book.TryGet(tileX, tileY, out FarmPlot plot))
        {
            if (exists && plot.OwnerId == owner)
            {
                if (plot.StandAgain(_climate.UtcSeconds))
                {
                    _book.MarkDirty(plot);
                    _news.Changed(plot);
                }

                return;
            }

            // ADR-113 D1: a plot broken in a running battle keeps its row, crop and place in the owner's count.
            if (!exists && _defence.IsLocked(tileX, tileY) && _defence.TryGetRuin(tileX, tileY, out DefenceRuin? ruin) &&
                ruin!.Type == StructureKind.FarmPlot)
            {
                if (plot.Break(_climate.Now()))
                {
                    _book.MarkDirty(plot);
                    _news.Changed(plot, removed: true);
                }

                return;
            }

            this.Remove(plot);
        }

        if (exists)
        {
            bool roofed = _chunkWorld.Buildings.Roofs.IsRoofedAt(tileX, tileY);
            FarmPlot added = new(tileX, tileY, owner, _climate.UtcSeconds, roofed, _sprinklers.Covers(tileX, tileY, owner));
            _book.Add(added);
            _news.Changed(added);
        }
    }

    /// <summary>ADR-113 D3: the tile of a ruin was taken, so the crop goes with the ruin.</summary>
    public void DropBroken(int tileX, int tileY)
    {
        if (_book.TryGet(tileX, tileY, out FarmPlot plot) && plot.IsBroken)
        {
            this.Remove(plot);
        }
    }

    private void Remove(FarmPlot plot)
    {
        _book.Remove(plot);
        _news.Changed(plot, removed: true);
    }
}
