// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Maps.Generators;

/// <summary>
/// Resolves landmark sites, cave, balloon, outpost and lone-place cells on the thread pool ahead of the players (ADR-114), so the chunks they are about
/// to load find them ready. At most <see cref="MaxWorkers"/> jobs run at once (ADR-045 D5); a queued cell no stream still
/// wants is dropped before it starts (D6); jobs take no world lock (D9) and stop with the server (D10). Other work that only
/// samples the world is run by the same workers once no cell waits (<see cref="Run"/>).
/// </summary>
internal sealed class SitePrewarmer(
    PointOfInterestResolver landmarks,
    CaveEntranceResolver caves,
    WildBalloonResolver balloons,
    OutpostResolver outposts,
    IReadOnlyList<PlaceSites> places)
{
    /// <summary>Chunks beyond the load radius whose sites are wanted.</summary>
    public const int MarginChunks = 1;

    /// <summary>
    /// Tiles beyond what loads within which a balloon's cell is wanted: far enough that no walker, rider or flyer meets
    /// a cold one, which costs a tenth of a second (ADR-187 D10).
    /// </summary>
    public const int BalloonAheadTiles = 224;

    /// <summary>Background jobs running at once.</summary>
    public const int MaxWorkers = 2;

    private readonly Lock _gate = new();
    private readonly Dictionary<ulong, Wanted> _wanted = [];
    private readonly Queue<Cell> _queue = new();
    private readonly HashSet<Cell> _queued = [];
    private readonly Queue<Action> _others = new();
    private readonly List<Task> _workers = [];
    private int _running;
    private bool _stopped;

    /// <summary>Gets whether no cell is queued or being resolved (tests).</summary>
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

    /// <summary>
    /// Queues what the chunks within <paramref name="chunkRadius"/> + <see cref="MarginChunks"/> of a centre will ask for:
    /// their landmark sites with one more ring around, and their cave cells. Every request looks at every wanted cell, for
    /// the caches drop their oldest; it allocates nothing while none is missing.
    /// </summary>
    public void Request(int centerChunkX, int centerChunkY, int chunkRadius, ulong stream)
    {
        int reach = chunkRadius + MarginChunks;
        int x0 = (centerChunkX - reach) * Chunk2D.Size;
        int y0 = (centerChunkY - reach) * Chunk2D.Size;
        int x1 = (centerChunkX + reach) * Chunk2D.Size;
        int y1 = (centerChunkY + reach) * Chunk2D.Size;
        Wanted wanted = new(
            new CellRect(
                SiteOf(x0) - 1,
                SiteOf(y0) - 1,
                SiteOf(x1 + Chunk2D.Size - 1) + 1,
                SiteOf(y1 + Chunk2D.Size - 1) + 1),
            new CellRect(CaveOf(x0), CaveOf(y0), CaveOf(x1), CaveOf(y1)),
            new CellRect(
                BalloonOf(x0 - BalloonAheadTiles),
                BalloonOf(y0 - BalloonAheadTiles),
                BalloonOf(x1 + BalloonAheadTiles),
                BalloonOf(y1 + BalloonAheadTiles)),
            new CellRect(
                OutpostOf(x0 - BalloonAheadTiles),
                OutpostOf(y0 - BalloonAheadTiles),
                OutpostOf(x1 + BalloonAheadTiles),
                OutpostOf(y1 + BalloonAheadTiles)),
            new CellRect(x0 - BalloonAheadTiles, y0 - BalloonAheadTiles, x1 + BalloonAheadTiles, y1 + BalloonAheadTiles));

        lock (_gate)
        {
            if (_stopped)
            {
                return;
            }

            _wanted[stream] = wanted;
            for (int y = wanted.Sites.Y0; y <= wanted.Sites.Y1; y++)
            {
                for (int x = wanted.Sites.X0; x <= wanted.Sites.X1; x++)
                {
                    if (!landmarks.HasSite(x, y))
                    {
                        this.EnqueueLocked(new Cell(CellKind.Site, x, y));
                    }
                }
            }

            for (int y = wanted.Caves.Y0; y <= wanted.Caves.Y1; y++)
            {
                for (int x = wanted.Caves.X0; x <= wanted.Caves.X1; x++)
                {
                    if (!caves.HasCell(x, y))
                    {
                        this.EnqueueLocked(new Cell(CellKind.Cave, x, y));
                    }
                }
            }

            // Only the cells whose balloon could stand near what loads, as the chunks ask (ADR-187 D10).
            for (int y = wanted.Balloons.Y0; y <= wanted.Balloons.Y1; y++)
            {
                for (int x = wanted.Balloons.X0; x <= wanted.Balloons.X1; x++)
                {
                    if (WildBalloonResolver.CouldStandNear(x, y, x0, y0, x1, y1, BalloonAheadTiles) &&
                        !balloons.HasCell(x, y))
                    {
                        this.EnqueueLocked(new Cell(CellKind.Balloon, x, y));
                    }
                }
            }

            for (int y = wanted.Outposts.Y0; y <= wanted.Outposts.Y1; y++)
            {
                for (int x = wanted.Outposts.X0; x <= wanted.Outposts.X1; x++)
                {
                    if (OutpostResolver.CouldStandNear(x, y, x0, y0, x1, y1, BalloonAheadTiles) &&
                        !outposts.HasCell(x, y))
                    {
                        this.EnqueueLocked(new Cell(CellKind.Outpost, x, y));
                    }
                }
            }

            for (int i = 0; i < places.Count; i++)
            {
                PlaceSites sites = places[i];
                (int firstX, int firstY) = sites.CellOfTile(wanted.PlaceTiles.X0, wanted.PlaceTiles.Y0);
                (int lastX, int lastY) = sites.CellOfTile(wanted.PlaceTiles.X1, wanted.PlaceTiles.Y1);
                for (int y = firstY; y <= lastY; y++)
                {
                    for (int x = firstX; x <= lastX; x++)
                    {
                        if (sites.CouldStandNear(x, y, x0, y0, x1, y1, BalloonAheadTiles) && !sites.HasCell(x, y))
                        {
                            this.EnqueueLocked(new Cell(CellKind.Place, x, y, (byte)i));
                        }
                    }
                }
            }

            while (_running < MaxWorkers && _running < _queue.Count)
            {
                this.StartWorkerLocked();
            }
        }
    }

    /// <summary>Runs <paramref name="work"/> on the same workers, after the cells that wait. Dropped once stopped.</summary>
    /// <param name="work">Work that samples the world and takes no world lock.</param>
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

    /// <summary>Forgets what <paramref name="stream"/> wanted (the player left).</summary>
    public void Release(ulong stream)
    {
        lock (_gate)
        {
            _ = _wanted.Remove(stream);
        }
    }

    /// <summary>Drops the queued cells and takes no more; the running jobs are returned by <see cref="Running"/>.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _stopped = true;
            _queue.Clear();
            _queued.Clear();
            _others.Clear();
        }
    }

    /// <summary>Gets the jobs still running.</summary>
    public Task[] Running()
    {
        lock (_gate)
        {
            return [.. _workers];
        }
    }

    private void EnqueueLocked(Cell cell)
    {
        if (_queued.Add(cell))
        {
            _queue.Enqueue(cell);
        }
    }

    private void StartWorkerLocked()
    {
        _ = _workers.RemoveAll(static worker => worker.IsCompleted);
        _running++;
        Task worker = Task.Run(this.Work);
        _workers.Add(worker);

        // Observed, so a failed job never surfaces as unobserved; the tick that asks for the cell meets the error itself.
        _ = worker.ContinueWith(
            static failed => _ = failed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private void Work()
    {
        while (true)
        {
            Cell cell;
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
                    this.Resolve(cell);
                }
            }
            catch (OperationCanceledException)
            {
                // The river network stopped under this job (shutdown).
            }
            catch
            {
                lock (_gate)
                {
                    _running--;
                }

                throw;
            }
        }
    }

    private void Resolve(Cell cell) =>
        _ = cell.Kind switch
        {
            CellKind.Cave => caves.GetCell(cell.X, cell.Y).Exists,
            CellKind.Balloon => balloons.GetCell(cell.X, cell.Y).Exists,
            CellKind.Outpost => outposts.GetCell(cell.X, cell.Y).Exists,
            CellKind.Place => places[cell.Place].GetCell(cell.X, cell.Y).Exists,
            CellKind.Site or _ => landmarks.GetSite(cell.X, cell.Y).Type != PointOfInterestKind.None,
        };

    // Skips cells that moved out of every stream's range while they waited.
    private bool TryDequeueLocked(out Cell cell)
    {
        while (_queue.TryDequeue(out cell))
        {
            _ = _queued.Remove(cell);
            foreach (Wanted wanted in _wanted.Values)
            {
                if (cell.Kind == CellKind.Place
                    ? this.IsPlaceWanted(in cell, wanted.PlaceTiles)
                    : wanted.Of(cell.Kind).Contains(cell.X, cell.Y))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsPlaceWanted(in Cell cell, CellRect tiles)
    {
        PlaceSites sites = places[cell.Place];
        (int firstX, int firstY) = sites.CellOfTile(tiles.X0, tiles.Y0);
        (int lastX, int lastY) = sites.CellOfTile(tiles.X1, tiles.Y1);
        return new CellRect(firstX, firstY, lastX, lastY).Contains(cell.X, cell.Y);
    }

    private static int SiteOf(int tile) => (int)Math.Floor(tile / (double)PointOfInterestResolver.SiteSize);

    private static int CaveOf(int tile) => CaveEntranceResolver.CellOfTile(tile, 0).CellX;

    private static int BalloonOf(int tile) => WildBalloonResolver.CellOfTile(tile, 0).CellX;

    private static int OutpostOf(int tile) => OutpostResolver.CellOfTile(tile, 0).CellX;

    private enum CellKind
    {
        Site,
        Cave,
        Balloon,
        Outpost,
        Place,
    }

    private readonly record struct Cell(CellKind Kind, int X, int Y, byte Place = 0);

    private readonly record struct CellRect(int X0, int Y0, int X1, int Y1)
    {
        public bool Contains(int x, int y) => x >= this.X0 && x <= this.X1 && y >= this.Y0 && y <= this.Y1;
    }

    private readonly record struct Wanted(CellRect Sites, CellRect Caves, CellRect Balloons, CellRect Outposts, CellRect PlaceTiles)
    {
        public CellRect Of(CellKind kind) => kind switch
        {
            CellKind.Cave => this.Caves,
            CellKind.Balloon => this.Balloons,
            CellKind.Outpost => this.Outposts,
            CellKind.Site or CellKind.Place or _ => this.Sites,
        };
    }
}
