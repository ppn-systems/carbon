// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Makes the cells of the underworld on the thread pool ahead of the walkers (ADR-227 D13): a cold one costs the plan of a
/// mine, which the tick must not pay. Jobs take no world lock and stop with the server. Asking for cells that are all known
/// allocates nothing.
/// </summary>
internal sealed class UnderworldPrewarmer(UnderworldCellResolver cells, GreatTempleSites temples) : IThreadPoolWorkItem
{
    /// <summary>Tiles beyond what loads within which a cell is wanted.</summary>
    public const int AheadTiles = 160;

    private const int MaxWorkers = 2;

    private readonly Lock _gate = new();
    private readonly Dictionary<ulong, GridRect> _wanted = [];
    private readonly Queue<(int X, int Y)> _queue = new();
    private readonly HashSet<(int X, int Y)> _queued = [];
    private readonly HashSet<(int X, int Y)> _askedLairs = [];
    private readonly Queue<Action> _others = new();
    private int _running;
    private bool _stopped;

    /// <summary>Gets whether nothing is queued or running (tests).</summary>
    internal bool IsIdle
    {
        get
        {
            lock (_gate)
            {
                return _running == 0 && _queue.Count == 0 && _others.Count == 0;
            }
        }
    }

    /// <summary>Queues the cells that the chunks within <paramref name="chunkRadius"/> of a centre are near.</summary>
    public void Request(int centerChunkX, int centerChunkY, int chunkRadius, ulong stream)
    {
        int reach = chunkRadius + 1;
        int x0 = ((centerChunkX - reach) * Chunk2D.Size) - AheadTiles;
        int y0 = ((centerChunkY - reach) * Chunk2D.Size) - AheadTiles;
        int x1 = ((centerChunkX + reach + 1) * Chunk2D.Size) + AheadTiles;
        int y1 = ((centerChunkY + reach + 1) * Chunk2D.Size) + AheadTiles;
        (int left, int top) = CaveEntranceResolver.CellOfTile(x0, y0);
        (int right, int bottom) = CaveEntranceResolver.CellOfTile(x1, y1);
        GridRect wanted = new(left, top, right, bottom);

        lock (_gate)
        {
            if (_stopped)
            {
                return;
            }

            _wanted[stream] = wanted;
            foreach ((int x, int y) in wanted)
            {
                if (!cells.HasCell(x, y) && _queued.Add((x, y)))
                {
                    _queue.Enqueue((x, y));
                }
            }

            this.AskForLairsLocked(x0, y0, x1, y1);
            while (_running < MaxWorkers && _running < _queue.Count)
            {
                this.StartWorkerLocked();
            }
        }
    }

    /// <summary>Runs <paramref name="work"/> on the same workers, after the cells that wait. Dropped once stopped.</summary>
    public void Run(Action work)
    {
        lock (_gate)
        {
            if (_stopped)
            {
                return;
            }

            _others.Enqueue(work);
            if (_running < MaxWorkers)
            {
                this.StartWorkerLocked();
            }
        }
    }

    /// <summary>Forgets what <paramref name="stream"/> wanted.</summary>
    public void Release(ulong stream)
    {
        lock (_gate)
        {
            _ = _wanted.Remove(stream);
        }
    }

    /// <summary>Drops what is queued, takes no more and waits for what runs.</summary>
    /// <returns>Whether everything ended within <paramref name="timeout"/>.</returns>
    public bool Stop(TimeSpan timeout)
    {
        lock (_gate)
        {
            _stopped = true;
            _queue.Clear();
            _queued.Clear();
            _others.Clear();
        }

        return SpinWait.SpinUntil(() => this.IsIdle, timeout);
    }

    /// <inheritdoc/>
    void IThreadPoolWorkItem.Execute()
    {
        while (true)
        {
            (int X, int Y) cell;
            Action? other = null;
            lock (_gate)
            {
                if (!this.TryDequeueLocked(out cell) && !_others.TryDequeue(out other))
                {
                    _running--;
                    return;
                }
            }

            try
            {
                if (other is not null)
                {
                    other();
                }
                else
                {
                    _ = cells.GetCell(cell.X, cell.Y);
                }
            }
            catch (Exception failure) when (failure is not OutOfMemoryException)
            {
                // Whoever asks for the same cell or chunk on the tick builds it there and meets the error.
            }
        }
    }

    // A lair cell may cost the plans of several mines, and the ground of every tile asks for its own.
    private void AskForLairsLocked(int x0, int y0, int x1, int y1)
    {
        (int left, int top) = UnderworldLairs.CellOfTile(x0, y0);
        (int right, int bottom) = UnderworldLairs.CellOfTile(x1, y1);
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                if (!temples.HasCell(x, y) && _askedLairs.Add((x, y)))
                {
                    this.AskForLairLocked(x, y);
                }
            }
        }
    }

    // Apart from the loop so that its closure is allocated only for a cell not asked before.
    private void AskForLairLocked(int cellX, int cellY)
    {
        _others.Enqueue(() => temples.GetCell(cellX, cellY));
        if (_running < MaxWorkers)
        {
            this.StartWorkerLocked();
        }
    }

    private void StartWorkerLocked()
    {
        _running++;
        _ = ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
    }

    // Skips cells that left every stream's range while they waited.
    private bool TryDequeueLocked(out (int X, int Y) cell)
    {
        while (_queue.TryDequeue(out cell))
        {
            _ = _queued.Remove(cell);
            foreach (GridRect wanted in _wanted.Values)
            {
                if (wanted.Contains(cell.X, cell.Y))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
