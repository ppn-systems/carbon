// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.Maps.Streaming;

/// <summary>
/// What the seed says of the cells of a world, each worked out once and kept (first in, first out). A cell a player nears is
/// worked out on the background workers of ADR-114, so whoever asks for it on the tick finds it there; one asked for before
/// it is ready is waited for. The answer is the same either way, so <c>find</c> may read only what the seed makes.
/// </summary>
/// <typeparam name="TValue">What is known of a cell.</typeparam>
/// <param name="world">The world.</param>
/// <param name="capacity">Cells kept.</param>
/// <param name="find">Works out a cell. Runs on any thread and takes no world lock.</param>
public sealed class CellsAhead<TValue>(ChunkWorld2D world, int capacity, Func<int, int, TValue> find)
    where TValue : struct
{
    private readonly SiteCache<TValue> _cells = new(capacity);
    private readonly IAheadGenerator? _workers = world.Generator as IAheadGenerator;

    /// <summary>Gets what is known of a cell, working it out here when nobody has.</summary>
    /// <param name="cellX">Cell X.</param>
    /// <param name="cellY">Cell Y.</param>
    /// <returns>What <c>find</c> says of the cell.</returns>
    public TValue Get(int cellX, int cellY) => _cells.GetOrCompute(cellX, cellY, () => find(cellX, cellY));

    /// <summary>Gets what is known of a cell only once it is worked out: one still in the making is not waited for.</summary>
    /// <param name="cellX">Cell X.</param>
    /// <param name="cellY">Cell Y.</param>
    /// <param name="value">What is known of the cell.</param>
    public bool TryGetFinished(int cellX, int cellY, out TValue value) => _cells.TryGetFinished(cellX, cellY, out value);

    /// <summary>
    /// Has a cell worked out in the background unless it is known already, which costs no allocation. A generator without
    /// background workers leaves it to <see cref="Get"/>.
    /// </summary>
    /// <param name="cellX">Cell X.</param>
    /// <param name="cellY">Cell Y.</param>
    public void Prepare(int cellX, int cellY)
    {
        if (_workers is not null && !_cells.Contains(cellX, cellY))
        {
            this.Start(_workers, cellX, cellY);
        }
    }

    // Apart from Prepare so that its closures are allocated only for a new cell.
    private void Start(IAheadGenerator workers, int cellX, int cellY)
    {
        _ = _cells.Register(cellX, cellY, () => find(cellX, cellY));
        workers.RunAhead(() => _ = this.Get(cellX, cellY));
    }
}
