// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence;
using Carbon.Maps.Data;

namespace Carbon.Application.World.Farming;

/// <summary>
/// The farm plots of one world (ADR-103), indexed by tile, chunk and owner, with the rows not saved yet. Nothing here runs
/// on the tick: a plot changes only when a player or a building touches it. Call under the world lock.
/// </summary>
internal sealed class FarmPlotBook
{
    private readonly Dictionary<long, FarmPlot> _plots = [];
    private readonly Dictionary<long, List<FarmPlot>> _chunks = [];
    private readonly Dictionary<ulong, int> _owned = [];
    private readonly HashSet<long> _dirty = [];
    private readonly HashSet<long> _removed = [];

    public int Count => _plots.Count;

    public bool HasChanges => _dirty.Count > 0 || _removed.Count > 0;

    public bool TryGet(int tileX, int tileY, out FarmPlot plot) => _plots.TryGetValue(Key(tileX, tileY), out plot!);

    public int CountOf(ulong ownerId) => _owned.GetValueOrDefault(ownerId);

    public bool TryGetChunk(int chunkX, int chunkY, out List<FarmPlot> plots) =>
        _chunks.TryGetValue(Chunk2D.PackKey(chunkX, chunkY), out plots!);

    /// <summary>Adds a plot; <paramref name="saved"/> marks one just read from the store.</summary>
    public void Add(FarmPlot plot, bool saved = false)
    {
        long key = Key(plot.TileX, plot.TileY);
        _plots.Add(key, plot);
        long chunk = ChunkKey(plot);
        if (!_chunks.TryGetValue(chunk, out List<FarmPlot>? list))
        {
            _chunks[chunk] = list = [];
        }

        list.Add(plot);
        _owned[plot.OwnerId] = this.CountOf(plot.OwnerId) + 1;
        if (!saved)
        {
            _ = _removed.Remove(key);
            _ = _dirty.Add(key);
        }
    }

    public void Remove(FarmPlot plot)
    {
        long key = Key(plot.TileX, plot.TileY);
        if (!_plots.Remove(key))
        {
            return;
        }

        long chunk = ChunkKey(plot);
        List<FarmPlot> list = _chunks[chunk];
        _ = list.Remove(plot);
        if (list.Count == 0)
        {
            _ = _chunks.Remove(chunk);
        }

        int left = this.CountOf(plot.OwnerId) - 1;
        if (left > 0)
        {
            _owned[plot.OwnerId] = left;
        }
        else
        {
            _ = _owned.Remove(plot.OwnerId);
        }

        _ = _dirty.Remove(key);
        _ = _removed.Add(key);
    }

    public void MarkDirty(FarmPlot plot) => _ = _dirty.Add(Key(plot.TileX, plot.TileY));

    /// <summary>Takes the unsaved rows.</summary>
    public FarmPlotBatch Collect(string worldId)
    {
        List<FarmPlotRecord> plots = new(_dirty.Count);
        foreach (long key in _dirty)
        {
            FarmPlot plot = _plots[key];
            plots.Add(new FarmPlotRecord(
                worldId,
                plot.TileX,
                plot.TileY,
                plot.OwnerId,
                (byte)plot.Crop,
                plot.PlantedAt,
                plot.GrownSeconds,
                plot.SettledAt,
                plot.WateredUntil));
        }

        List<(int TileX, int TileY)> removed = new(_removed.Count);
        foreach (long key in _removed)
        {
            removed.Add(((int)(key >> 32), (int)(uint)key));
        }

        _dirty.Clear();
        _removed.Clear();
        return new FarmPlotBatch(plots, removed);
    }

    /// <summary>Puts the rows of a failed save back; a newer change of the same tile wins.</summary>
    public void Requeue(FarmPlotBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        foreach (FarmPlotRecord record in batch.Plots)
        {
            this.RequeueTile(Key(record.TileX, record.TileY));
        }

        foreach ((int x, int y) in batch.Removed)
        {
            this.RequeueTile(Key(x, y));
        }
    }

    private void RequeueTile(long key) => _ = (_plots.ContainsKey(key) ? _dirty : _removed).Add(key);

    private static long Key(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;

    private static long ChunkKey(FarmPlot plot) => Chunk2D.PackKey(Chunk2D.ToChunkCoord(plot.TileX), Chunk2D.ToChunkCoord(plot.TileY));
}
