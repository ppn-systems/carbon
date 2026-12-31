// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Application.World.Core.Persistence;

/// <summary>
/// Runs flushes of one kind one after another, in the order they asked: two writing the same rows side by side could
/// leave the older one in the store. Thread-safe.
/// </summary>
internal sealed class FlushTurns
{
    private readonly Lock _gate = new();
    private Task _last = Task.CompletedTask;

    /// <summary>Runs <paramref name="flush"/> once every earlier one has ended.</summary>
    public async Task RunAsync(Func<CancellationToken, Task> flush, CancellationToken ct)
    {
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task previous;
        lock (_gate)
        {
            previous = _last;
            _last = done.Task;
        }

        try
        {
            await previous.WaitAsync(ct).ConfigureAwait(false);
            await flush(ct).ConfigureAwait(false);
        }
        finally
        {
            // A caller that gave up waiting still hands the turn on only when the one before it has ended.
            _ = previous.ContinueWith(
                static (_, state) => ((TaskCompletionSource)state!).SetResult(),
                done,
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }
}
