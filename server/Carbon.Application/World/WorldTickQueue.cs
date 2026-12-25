// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Carbon.Contracts.Common;

namespace Carbon.Application.World;

/// <summary>Changes to more than one world, asked from any thread and run on the tick after the worlds have stepped.</summary>
internal sealed class WorldTickQueue
{
    private readonly ConcurrentQueue<(Func<OpStatus> Change, TaskCompletionSource<OpStatus> Done)> _queue = new();

    /// <summary>Queues a change; the task completes once the tick has run it.</summary>
    public Task<OpStatus> RunAsync(Func<OpStatus> change)
    {
        TaskCompletionSource<OpStatus> done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Enqueue((change, done));
        return done.Task;
    }

    /// <summary>Runs what was queued when it was called. Called by the tick.</summary>
    public void Drain()
    {
        if (_queue.IsEmpty)
        {
            return;
        }

        for (int left = _queue.Count; left > 0 && _queue.TryDequeue(out (Func<OpStatus> Change, TaskCompletionSource<OpStatus> Done) next); left--)
        {
            try
            {
                _ = next.Done.TrySetResult(next.Change());
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A failing change faults only its own caller; the tick carries on.
                _ = next.Done.TrySetException(ex);
            }
        }
    }

    /// <summary>Completes every queued change with <paramref name="status"/> without running it (shutdown, ADR-017 D4).</summary>
    public void FailAll(OpStatus status)
    {
        while (_queue.TryDequeue(out (Func<OpStatus> Change, TaskCompletionSource<OpStatus> Done) next))
        {
            _ = next.Done.TrySetResult(status);
        }
    }
}
