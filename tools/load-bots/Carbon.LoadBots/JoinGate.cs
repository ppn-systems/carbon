// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Carbon.LoadBots;

/// <summary>Holds signed-in bots back until all of them have arrived, so they ask to enter the world at once.</summary>
internal sealed class JoinGate(int bots)
{
    private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _waiting = bots;

    /// <summary>
    /// Counts one bot in and returns the wait for the rest. A bot that failed on the way counts too, or the others
    /// would wait for it.
    /// </summary>
    public Task Arrive()
    {
        if (Interlocked.Decrement(ref _waiting) <= 0)
        {
            _ = _open.TrySetResult();
        }

        return _open.Task;
    }
}
