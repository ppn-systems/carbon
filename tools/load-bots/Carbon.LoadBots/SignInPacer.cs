// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.LoadBots;

/// <summary>
/// Spaces the sign-ins of all bots. The server takes five a second from one address, and every bot has the same one,
/// so without this the reconnects and a slow machine's late joins add up to refusals.
/// </summary>
internal sealed class SignInPacer(TimeSpan spacing, TimeProvider time)
{
    private readonly Lock _gate = new();
    private DateTimeOffset _next;

    /// <summary>Takes the next free turn and returns how long to wait for it.</summary>
    public TimeSpan Reserve()
    {
        lock (_gate)
        {
            DateTimeOffset now = time.GetUtcNow();
            DateTimeOffset turn = _next > now ? _next : now;
            _next = turn + spacing;
            return turn - now;
        }
    }

    /// <summary>Waits for this caller's turn.</summary>
    public Task WaitAsync(CancellationToken ct) => Task.Delay(this.Reserve(), time, ct);
}
