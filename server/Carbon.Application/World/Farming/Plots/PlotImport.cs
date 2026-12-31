// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.Data.Stores.World;
using Carbon.Application.World.Farming.Irrigation;
using Carbon.Contracts.Maps.Farming;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Farming.Plots;

/// <summary>Reads the plots back when the world starts.</summary>
internal sealed class PlotImport
{
    private readonly FarmPlotStore? _store;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly FarmPlotBook _book;
    private readonly SprinklerCoverage _sprinklers;
    private readonly PlotFootings _footings;
    private readonly BuiltPlots _built;
    private readonly FieldClimate _climate;
    private List<(int X, int Y)> _rebuiltAtBoot = [];

    public PlotImport(
        FarmPlotStore? store,
        ChunkWorld2D chunkWorld,
        FarmPlotBook book,
        SprinklerCoverage sprinklers,
        PlotFootings footings,
        BuiltPlots built,
        FieldClimate climate)
    {
        _store = store;
        _chunkWorld = chunkWorld;
        _book = book;
        _sprinklers = sprinklers;
        _footings = footings;
        _built = built;
        _climate = climate;
    }

    public async Task<IReadOnlyList<FarmPlotRecord>> ReadAsync(string worldId, CancellationToken ct) =>
        _store is null ? [] : await _store.LoadAsync(worldId, ct).ConfigureAwait(false);

    /// <summary>
    /// Call under the world lock, with the buildings already in: a row without its plot is dropped. A plot rebuilt just
    /// now did not grow while it was in ruins (ADR-113 D4).
    /// </summary>
    public void Import(IReadOnlyList<FarmPlotRecord> records, List<(int X, int Y)> rebuilt)
    {
        _sprinklers.Import();
        _rebuiltAtBoot = rebuilt;
        foreach (FarmPlotRecord record in records)
        {
            if (_book.TryGet(record.TileX, record.TileY, out _))
            {
                continue;
            }

            FarmPlot plot = new(
                record.TileX,
                record.TileY,
                record.OwnerId,
                new StoredCrop((CropKind)record.Crop, record.PlantedAt, record.GrownSeconds, record.SettledAt, record.WateredUntil),
                _chunkWorld.Buildings.Roofs.IsRoofedAt(record.TileX, record.TileY),
                _sprinklers.Covers(record.TileX, record.TileY, record.OwnerId));

            _book.Add(plot, saved: true);
            if (!_footings.TryFind(record.TileX, record.TileY, out _))
            {
                _book.Remove(plot);
            }
            else if (rebuilt.Contains((record.TileX, record.TileY)))
            {
                plot.SkipGrowthUntil(_climate.UtcSeconds);
                _book.MarkDirty(plot);
            }
        }

        // A rebuilt plot that had no row gets an empty one.
        foreach ((int x, int y) in rebuilt)
        {
            _built.Follow(x, y, 1, 1);
        }
    }

    /// <summary>
    /// Sets the coverage once the plots, the sprinklers and the build rights are in, without closing any growth: nothing
    /// changed while the server was down. Only a plot that no standing sprinkler served is different: one built again
    /// after the restart watered nothing while it lay in ruins. Call under the world lock.
    /// </summary>
    public void RestoreSprinklers()
    {
        foreach (FarmPlot plot in _book.All)
        {
            bool sprinkled = _sprinklers.Covers(plot);
            plot.RecallSprinkled(sprinkled);
            if (sprinkled && !_sprinklers.Covers(plot, _rebuiltAtBoot))
            {
                plot.RecallSprinkled(false);
                _ = plot.SetSprinkled(true, _climate.Now()); // What water and rain gave it stays.
                _book.MarkDirty(plot);
            }
        }

        _rebuiltAtBoot = [];
    }
}
