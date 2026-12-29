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

    // In the order they are queued.
    private static readonly CellKind[] s_kinds = [CellKind.Site, CellKind.Cave, CellKind.Balloon, CellKind.Outpost];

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
        CellRect loaded = new(
            (centerChunkX - reach) * Chunk2D.Size,
            (centerChunkY - reach) * Chunk2D.Size,
            (centerChunkX + reach) * Chunk2D.Size,
            (centerChunkY + reach) * Chunk2D.Size);
        CellRect ahead = loaded.Grown(BalloonAheadTiles);
        Wanted wanted = new(
            new CellRect(SiteOf(loaded.X0), SiteOf(loaded.Y0), SiteOf(loaded.X1 + Chunk2D.Size - 1), SiteOf(loaded.Y1 + Chunk2D.Size - 1)).Grown(1),
            new CellRect(CaveOf(loaded.X0), CaveOf(loaded.Y0), CaveOf(loaded.X1), CaveOf(loaded.Y1)),
            new CellRect(BalloonOf(ahead.X0), BalloonOf(ahead.Y0), BalloonOf(ahead.X1), BalloonOf(ahead.Y1)),
            new CellRect(OutpostOf(ahead.X0), OutpostOf(ahead.Y0), OutpostOf(ahead.X1), OutpostOf(ahead.Y1)),
            ahead);

        lock (_gate)
        {
            if (_stopped)
            {
                return;
            }

            _wanted[stream] = wanted;
            foreach (CellKind kind in s_kinds)
            {
                this.EnqueueMissingLocked(kind, wanted.Of(kind), in loaded);
            }

            this.EnqueuePlacesLocked(in loaded, in ahead);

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

    private void EnqueueMissingLocked(CellKind kind, in CellRect cells, in CellRect loaded)
    {
        for (int y = cells.Y0; y <= cells.Y1; y++)
        {
            for (int x = cells.X0; x <= cells.X1; x++)
            {
                Cell cell = new(kind, x, y);
                if (IsAskedFor(in cell, in loaded) && !this.IsKnown(in cell) && _queued.Add(cell))
                {
                    _queue.Enqueue(cell);
                }
            }
        }
    }

    // The places too are asked for only where one could stand near what loads.
    private void EnqueuePlacesLocked(in CellRect loaded, in CellRect ahead)
    {
        for (int i = 0; i < places.Count; i++)
        {
            PlaceSites sites = places[i];
            (int firstX, int firstY) = sites.CellOfTile(ahead.X0, ahead.Y0);
            (int lastX, int lastY) = sites.CellOfTile(ahead.X1, ahead.Y1);
            for (int y = firstY; y <= lastY; y++)
            {
                for (int x = firstX; x <= lastX; x++)
                {
                    Cell cell = new(CellKind.Place, x, y, (byte)i);
                    if (sites.CouldStandNear(x, y, loaded.X0, loaded.Y0, loaded.X1, loaded.Y1, BalloonAheadTiles) &&
                        !sites.HasCell(x, y) && _queued.Add(cell))
                    {
                        _queue.Enqueue(cell);
                    }
                }
            }
        }
    }

    // Only the cells whose balloon or outpost could stand near what loads, as the chunks ask (ADR-187 D10).
    private static bool IsAskedFor(in Cell cell, in CellRect loaded) => cell.Kind switch
    {
        CellKind.Balloon => WildBalloonResolver.CouldStandNear(cell.X, cell.Y, loaded.X0, loaded.Y0, loaded.X1, loaded.Y1, BalloonAheadTiles),
        CellKind.Outpost => OutpostResolver.CouldStandNear(cell.X, cell.Y, loaded.X0, loaded.Y0, loaded.X1, loaded.Y1, BalloonAheadTiles),
        CellKind.Site or CellKind.Cave or CellKind.Place or _ => true,
    };

    private bool IsKnown(in Cell cell) => cell.Kind switch
    {
        CellKind.Cave => caves.HasCell(cell.X, cell.Y),
        CellKind.Balloon => balloons.HasCell(cell.X, cell.Y),
        CellKind.Outpost => outposts.HasCell(cell.X, cell.Y),
        CellKind.Place => places[cell.Place].HasCell(cell.X, cell.Y),
        CellKind.Site or _ => landmarks.HasSite(cell.X, cell.Y),
    };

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
        public CellRect Grown(int by) => new(this.X0 - by, this.Y0 - by, this.X1 + by, this.Y1 + by);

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
