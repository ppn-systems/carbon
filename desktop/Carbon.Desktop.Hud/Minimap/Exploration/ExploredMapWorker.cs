// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Desktop.Hud.Minimap.Exploration;

/// <summary>
/// Reads and writes explored maps off the frame, one job after another in the order asked, so a map read again holds
/// what was written. The frame asks; only one thread at a time asks.
/// </summary>
internal sealed class ExploredMapWorker
{
    private readonly Lock _gate = new();

    // What one save writes, taken on the frame and read by the worker; reused, so only one save runs at a time.
    private readonly ExploredMapSnapshot _snapshot = new();

    private Task _last = Task.CompletedTask;

    /// <summary>Gets the lock every job runs under (tests hold it to change the map while a save is in flight).</summary>
    internal Lock Gate => _gate;

    /// <summary>Gets the last save of a bound map, if one was started.</summary>
    public Task? PendingSave { get; private set; }

    /// <summary>Gets whether that save has not finished.</summary>
    public bool IsSaving => this.PendingSave is { IsCompleted: false };

    public Task<ExploredMapData> ReadAsync(string path, ulong seed) => this.QueueAsync(() => ExploredMapData.Read(path, seed));

    /// <summary>
    /// Takes the snapshot of <paramref name="map"/> on the calling thread and writes it in turn. Call it only while no
    /// save is running.
    /// </summary>
    public void Save(ExploredMapData map, ulong seed, string path)
    {
        _snapshot.Take(map, seed);
        this.PendingSave = this.QueueAsync(() => _snapshot.Write(path));
    }

    /// <summary>
    /// Writes a map the frame has let go of. When it was left before its saved part arrived (<paramref name="unread"/>),
    /// what was seen meanwhile goes on top of that part.
    /// </summary>
    public void WriteLeft(ExploredMapData left, Task<ExploredMapData>? unread, ulong seed, string path) => _ = this.QueueAsync(() =>
    {
        ExploredMapData whole = left;
        if (unread is not null)
        {
            whole = unread.Result;
            whole.Absorb(left);
        }

        ExploredMapSnapshot snapshot = new();
        snapshot.Take(whole, seed);
        return snapshot.Write(path);
    });

    /// <summary>Returns once every job asked so far is done.</summary>
    public void Drain() => _last.GetAwaiter().GetResult();

    private Task<T> QueueAsync<T>(Func<T> job)
    {
        Task<T> next = _last.ContinueWith(
            _ =>
            {
                lock (_gate)
                {
                    return job();
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);
        _last = next;
        return next;
    }
}
